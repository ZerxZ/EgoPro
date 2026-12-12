namespace EgoPro.Backend.Duel.Modern;

internal enum CoreStep { End, Awaiting, Continue }

internal interface IModernCore : IDisposable
{
    void Start();
    void Add(uint id, byte owner, uint location, byte duelist);
    CoreStep Process();
    byte[] ReadMessages();
    void Reply(ReadOnlySpan<byte> response);
    int Count(byte team, uint location);
    byte[] Zone(byte team, uint location, uint flags);
    byte[] Single(byte team, uint location, uint sequence, uint flags);
    byte[] Field();
    bool Load(string name, byte[] bytes);
}
