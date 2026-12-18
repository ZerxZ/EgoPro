namespace EgoPro.Domain;

public enum PracticeState { Booked, Attended, Missed, Declined }

/// <summary>一次相约只记录是否碰面。对局结果和首胜另由真实终场写入。</summary>
public sealed record PracticeBooking(string RivalId, int Minute, string Place, PracticeState State)
{
    public bool Reserves(string id, int minute) =>
        RivalId == id && Minute == minute && State is PracticeState.Booked or PracticeState.Attended;

    public PracticeBooking Close() => State == PracticeState.Booked ? this with { State = PracticeState.Missed } : this;
}
