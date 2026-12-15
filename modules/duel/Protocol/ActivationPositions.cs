using System.Buffers.Binary;
using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>仅追踪出现在连锁中的实体。调用方持有 ActivationLedger 的锁，未知位置不按卡号猜测。</summary>
internal sealed class ActivationPositions
{
    private readonly record struct Place(byte Player, CardLocation Zone, int Slot)
    {
        public static Place Read(ReadOnlySpan<byte> raw) => new(raw[0], (CardLocation)raw[1], raw[2]);
        public bool IsField => Zone is CardLocation.MonsterZone or CardLocation.SpellZone;
        public bool IsPile => Zone is CardLocation.Hand or CardLocation.Grave or CardLocation.Removed or CardLocation.Extra;
        public bool SamePile(Place other) => Player == other.Player && Zone == other.Zone;
    }

    private sealed class Tracked(Place place, int code, long instance)
    {
        public Place Place = place;
        public readonly int Code = code;
        public readonly long Instance = instance;
        public bool Confirmed;
    }

    private readonly List<Tracked> _tracked = [];
    private int _self = -1;
    private long _sequence;
    private int? _extraCount;

    public void Start(int self, ReadOnlySpan<byte> body)
    {
        _self = self;
        _tracked.Clear();
        _extraCount = self >= 0 && body.Length == 18
            ? BinaryPrimitives.ReadUInt16LittleEndian(body[(12 + self * 4)..]) : null;
    }

    public void NewTurn()
    {
        foreach (var card in _tracked) card.Confirmed = false;
    }

    public void Confirm(long instance)
    {
        if (instance == 0) return;
        foreach (var card in _tracked)
            if (card.Instance == instance) card.Confirmed = true;
    }

    public ImmutableArray<CardIdentity> Capture()
    {
        if (_tracked.Count == 0) return [];
        var result = ImmutableArray.CreateBuilder<CardIdentity>();
        foreach (var card in _tracked)
        {
            var (player, zone, slot) = card.Place;
            if (!card.Confirmed || player != _self && zone == CardLocation.Hand) continue;
            result.Add(new(player == _self ? "A" : "B", zone.ToString(), slot, card.Code, card.Instance));
        }
        return result.ToImmutable();
    }

    public long Bind(ReadOnlySpan<byte> raw, int code)
    {
        var at = Place.Read(raw);
        var existing = Take(at);
        // 对手从手牌宣告的卡暂存到支付费用。即便已确认，也不投影对手的手牌位置。
        if (!Visible(at, raw[3]) && at is not { Player: <= 1, Zone: CardLocation.Hand, Slot: < 128 }) return 0;
        var card = existing?.Code == code ? existing : new Tracked(at, code, ++_sequence);
        _tracked.Add(card);
        return card.Instance;
    }

    public void Observe(GameMessage message, ReadOnlySpan<byte> body)
    {
        if (_self < 0) return;
        switch (message)
        {
            case GameMessage.Move when body.Length == 16:
                Move(body);
                break;
            case GameMessage.Swap when body.Length == 16:
                Swap(body);
                break;
            case GameMessage.PosChange when body.Length == 9:
                var place = Place.Read(body[4..]);
                var card = Take(place);
                if (card?.Code == BinaryPrimitives.ReadInt32LittleEndian(body) && Visible(place, body[8]))
                    _tracked.Add(card);
                break;
            case GameMessage.Set when body.Length == 8:
                Take(Place.Read(body[4..]));
                break;
            case GameMessage.ShuffleSetCard when body.Length >= 2 && body.Length == 2 + body[1] * 8:
                for (int i = 2; i < body.Length; i += 4) Take(Place.Read(body[i..]));
                break;
            case GameMessage.ShuffleHand when body is [<= 1, ..]:
                Forget(body[0], CardLocation.Hand);
                break;
            case GameMessage.ShuffleExtra when body is [<= 1, ..]:
                Forget(body[0], CardLocation.Extra);
                break;
            case GameMessage.SwapGraveDeck when body is [<= 1, ..]:
                Forget(body[0], CardLocation.Grave);
                Forget(body[0], CardLocation.Extra);
                if (body[0] == _self) _extraCount = null;
                break;
            // 重载、换席或位置消息损坏后，旧绑定不再可信。已确认的战报仍由账本保留。
            case GameMessage.ReloadField or GameMessage.TagSwap or GameMessage.Move or GameMessage.Swap
                or GameMessage.PosChange or GameMessage.Set or GameMessage.ShuffleSetCard
                or GameMessage.ShuffleHand or GameMessage.ShuffleExtra or GameMessage.SwapGraveDeck:
                _tracked.Clear();
                _extraCount = null;
                break;
        }
    }

    private bool Visible(Place at, byte position)
    {
        if (at.Player > 1 || at.Slot >= 128) return false;
        bool up = (CardPosition)position is CardPosition.FaceUpAttack or CardPosition.FaceUpDefence or CardPosition.FaceUp;
        return at.Zone switch
        {
            CardLocation.MonsterZone => up && at.Slot < 7,
            CardLocation.SpellZone => up && at.Slot < 8,
            CardLocation.Hand => at.Player == _self,
            CardLocation.Extra => at.Player == _self && at.Slot < _extraCount,
            CardLocation.Grave or CardLocation.Removed => up,
            _ => false
        };
    }

    private void Move(ReadOnlySpan<byte> body)
    {
        var from = Place.Read(body[4..]);
        var to = Place.Read(body[8..]);
        var moved = Take(from);
        // 离开有序牌堆时，后续卡片的 sequence 全部前移，包括本次移动卡号被遮蔽的情况。
        if (from.IsPile)
            foreach (var other in _tracked)
                if (other.Place.SamePile(from) && other.Place.Slot > from.Slot)
                    other.Place = other.Place with { Slot = other.Place.Slot - 1 };
        if (from.Player == _self && from.Zone == CardLocation.Extra) _extraCount--;
        if (to.Player == _self && to.Zone == CardLocation.Extra)
        {
            // 原生核心能在表侧灵摆卡前插入，AgentBridge 仅在尾部追加，出现分歧后停用该区绑定。
            if (to.Slot != _extraCount)
            {
                Forget(to.Player, to.Zone);
                _extraCount = null;
            }
            else _extraCount++;
        }
        if (to.IsField) Take(to);
        // 牌堆应在尾部追加。如果目标处还有旧记录，不推测插入或替换的语义。
        else if (to.IsPile && _tracked.RemoveAll(card => card.Place.SamePile(to) && card.Place.Slot >= to.Slot) > 0)
            return;
        if (moved == null || moved.Code != BinaryPrimitives.ReadInt32LittleEndian(body) || !Visible(to, body[11]))
            return;
        moved.Place = to;
        _tracked.Add(moved);
    }

    private void Swap(ReadOnlySpan<byte> body)
    {
        var left = Place.Read(body[4..]);
        var right = Place.Read(body[12..]);
        var first = Take(left);
        var second = Take(right);
        if (left == right || !PublicFieldFaces.IsField(body[4..]) || !PublicFieldFaces.IsField(body[12..])) return;
        // 两张同名卡也只按原格分别迁移。另一张里侧卡的朝向与卡号不影响本张的公开印记。
        if (first?.Code == PublicFieldFaces.Visible(body, body[7]))
        {
            first.Place = right;
            _tracked.Add(first);
        }
        if (second?.Code == PublicFieldFaces.Visible(body[8..], body[15]))
        {
            second.Place = left;
            _tracked.Add(second);
        }
    }

    private Tracked? Take(Place at)
    {
        int index = _tracked.FindIndex(card => card.Place == at);
        if (index < 0) return null;
        var result = _tracked[index];
        _tracked.RemoveAt(index);
        return result;
    }

    private void Forget(byte player, CardLocation zone) =>
        _tracked.RemoveAll(card => card.Place.Player == player && card.Place.Zone == zone);
}
