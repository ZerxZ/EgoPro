using static EgoPro.Simulation.WorldMoment;

namespace EgoPro.Simulation;

public enum Period { Once, Daily, Weekly, Monthly, Yearly }

/// <summary>月内按日期或第几个星期几定位。Week = -1 表示该月最后一个指定星期几。</summary>
public sealed record Recurrence(Period Period, int FirstDay = 1, int Interval = 1,
    int Weekday = 0, int Week = 0, int DayOfMonth = 0, int Month = 0)
{
    internal bool IsValid()
    {
        bool weekday = Weekday is >= 1 and <= 7;
        bool date = DayOfMonth is >= 1 and <= DaysPerMonth && Weekday == 0 && Week == 0;
        bool ordinal = DayOfMonth == 0 && weekday && Week is -1 or >= 1 and <= 5;
        if (FirstDay < 1 || Interval < 1 || (Period == Period.Once && Interval != 1)) return false;
        return Period switch
        {
            Period.Once or Period.Daily => DayOfMonth == 0 && Weekday == 0 && Month == 0 && Week == 0,
            Period.Weekly => weekday && Week == 0 && DayOfMonth == 0 && Month == 0,
            Period.Monthly => Month == 0 && (date || ordinal),
            Period.Yearly => Month is >= 1 and <= MonthsPerYear && (date || ordinal),
            _ => false
        };
    }

    internal bool Matches(int day)
    {
        if (day < FirstDay) return false;
        if (Period == Period.Once) return day == FirstDay;
        if (Period == Period.Daily) return (day - FirstDay) % Interval == 0;
        if (Weekday != 0 && Weekday != new WorldMoment(day, 0).Weekday) return false;
        if (Period == Period.Weekly) return ((day - 1) / 7 - (FirstDay - 1) / 7) % Interval == 0;

        int monthIndex = (day - 1) / DaysPerMonth;
        int firstIndex = (FirstDay - 1) / DaysPerMonth;
        if (Period == Period.Yearly)
        {
            if (monthIndex % MonthsPerYear + 1 != Month) return false;
            monthIndex /= MonthsPerYear;
            firstIndex /= MonthsPerYear;
        }
        if ((monthIndex - firstIndex) % Interval != 0) return false;
        int date = (day - 1) % DaysPerMonth + 1;
        if (DayOfMonth != 0) return date == DayOfMonth;
        return Week == -1 ? date + 7 > DaysPerMonth : (date - 1) / 7 + 1 == Week;
    }
}
