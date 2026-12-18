using System.Collections.Immutable;

namespace EgoPro.Domain;

public enum ShiftStatus { Pending, Worked, Unfunded }

/// <summary>排班时保存单班工资，交班时记录该班实际代售。未出勤不发薪。</summary>
public sealed record StaffShift(int Minute, string Worker, int Wage, ShiftStatus Status = ShiftStatus.Pending,
    int Sold = 0, long Revenue = 0)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public int Paid => Status == ShiftStatus.Worked ? Wage : 0;
}

public sealed record ShopStaff(ImmutableArray<string> Hired, ImmutableArray<StaffShift> Today,
    ImmutableArray<StaffShift> Yesterday)
{
    public static ShopStaff Empty { get; } = new([], [], []);
}
