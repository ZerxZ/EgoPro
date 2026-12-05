using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// MDPro3 风格无锁 FLIP 卡片平滑位移补间器：
/// 追踪主/额外/副卡组内每张卡的 <c>(Zone, Code, Ordinal)</c> 槽位，在增删、排序（[S]）、洗牌（[R]）与局间换备时
/// 自动驱动 60fps 阻尼滑移，零输入锁、零保存锁，静止后自动休眠零额外重绘开销。
/// </summary>
public sealed class DeckFlipAnimator
{
	private readonly record struct SlotKey(DeckZoneKind Zone, int Code, int Ordinal);

	private sealed class SlotMotion
	{
		public float TargetX;
		public float TargetY;
		public float VisualX;
		public float VisualY;
		public int LastFrameSeen;
	}

	private readonly Dictionary<SlotKey, SlotMotion> _slots = new(128);
	private readonly List<SlotKey> _pruneScratch = new(32);
	private int _frameId;
	private bool _suppressNextSpawnSlide = true;

	public bool HasActiveAnimations { get; private set; }

	public void Reset()
	{
		_slots.Clear();
		HasActiveAnimations = false;
		_suppressNextSpawnSlide = true;
	}

	public void BeginFrame()
	{
		_frameId++;
	}

	public (float X, float Y) ResolvePosition(DeckZoneKind zone, int code, int ordinal, float targetX, float targetY)
	{
		var key = new SlotKey(zone, code, ordinal);
		if (_slots.TryGetValue(key, out SlotMotion? m))
		{
			m.TargetX = targetX;
			m.TargetY = targetY;
			m.LastFrameSeen = _frameId;
			return (m.VisualX, m.VisualY);
		}

		float startY = _suppressNextSpawnSlide ? targetY : MathF.Max(0f, targetY - 14f);
		var created = new SlotMotion
		{
			TargetX = targetX,
			TargetY = targetY,
			VisualX = targetX,
			VisualY = startY,
			LastFrameSeen = _frameId,
		};
		_slots[key] = created;
		if (!_suppressNextSpawnSlide)
			HasActiveAnimations = true;
		return (created.VisualX, created.VisualY);
	}

	public void EndFrameAndTick(float dt)
	{
		_suppressNextSpawnSlide = false;
		if (_slots.Count == 0)
		{
			HasActiveAnimations = false;
			return;
		}

		float alpha = 1f - MathF.Exp(-19f * Math.Clamp(dt, 0.001f, 0.05f));
		bool anyMoving = false;
		_pruneScratch.Clear();

		foreach (KeyValuePair<SlotKey, SlotMotion> kv in _slots)
		{
			SlotMotion m = kv.Value;
			if (_frameId - m.LastFrameSeen > 2)
			{
				_pruneScratch.Add(kv.Key);
				continue;
			}

			float dx = m.TargetX - m.VisualX;
			float dy = m.TargetY - m.VisualY;
			if (MathF.Abs(dx) > 0.35f || MathF.Abs(dy) > 0.35f)
			{
				m.VisualX += dx * alpha;
				m.VisualY += dy * alpha;
				anyMoving = true;
			}
			else
			{
				m.VisualX = m.TargetX;
				m.VisualY = m.TargetY;
			}
		}

		for (int i = 0; i < _pruneScratch.Count; i++)
			_slots.Remove(_pruneScratch[i]);

		HasActiveAnimations = anyMoving;
	}
}
