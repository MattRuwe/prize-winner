namespace PickAName.Core.Sessions;

/// <summary>
/// The days of the year a seasonal look is on offer, first and last included (CAP-07-BR-14). A season whose last
/// day comes before its first in the year runs over the new year. Pure: it takes a calendar day and reads no clock.
/// </summary>
public readonly record struct Season(int FirstMonth, int FirstDay, int LastMonth, int LastDay)
{
    public bool Includes(DateOnly day)
    {
        var today = (day.Month, day.Day);
        var fromFirst = today.CompareTo((FirstMonth, FirstDay)) >= 0;
        var toLast = today.CompareTo((LastMonth, LastDay)) <= 0;
        return (FirstMonth, FirstDay).CompareTo((LastMonth, LastDay)) <= 0 ? fromFirst && toLast : fromFirst || toLast;
    }
}

/// <summary>Marks a <see cref="SessionLook"/> as seasonal (CAP-07-BR-14).</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class SeasonAttribute(int firstMonth, int firstDay, int lastMonth, int lastDay) : Attribute
{
    public Season Season { get; } = new(firstMonth, firstDay, lastMonth, lastDay);
}
