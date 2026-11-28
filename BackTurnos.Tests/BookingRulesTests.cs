using Xunit;
using BackTurnos.Application.Domain;
using BackTurnos.Application.Services;

namespace BackTurnos.Tests;

public sealed class BookingRulesTests
{
    [Fact]
    public void Overlaps_DetectsIntersectingIntervalsButAllowsAdjacentAppointments()
    {
        var start = new DateTimeOffset(2026, 1, 5, 9, 0, 0, TimeSpan.Zero);
        Assert.True(BookingRules.Overlaps(start, start.AddMinutes(30), start.AddMinutes(15), start.AddMinutes(45)));
        Assert.False(BookingRules.Overlaps(start, start.AddMinutes(30), start.AddMinutes(30), start.AddMinutes(60)));
    }

    [Fact]
    public void IsInsideSchedule_RequiresEntireAppointmentWithinWorkingHours()
    {
        var schedule = new WeeklySchedule { IsWorkingDay = true, OpensAt = TimeSpan.FromHours(9), ClosesAt = TimeSpan.FromHours(17) };
        Assert.True(BookingRules.IsInsideSchedule(TimeSpan.FromHours(9), TimeSpan.FromHours(9.5), schedule));
        Assert.False(BookingRules.IsInsideSchedule(TimeSpan.FromHours(16.5), TimeSpan.FromHours(17.5), schedule));
        schedule.IsWorkingDay = false;
        Assert.False(BookingRules.IsInsideSchedule(TimeSpan.FromHours(10), TimeSpan.FromHours(11), schedule));
    }

    [Fact]
    public void CanAccessProfessional_AllowsOwnerAndOnlyOwnAgendaForEmployee()
    {
        var employee = Guid.NewGuid();
        Assert.True(BookingRules.CanAccessProfessional("Owner", Guid.NewGuid(), employee));
        Assert.True(BookingRules.CanAccessProfessional("Professional", employee, employee));
        Assert.False(BookingRules.CanAccessProfessional("Professional", employee, Guid.NewGuid()));
    }

    [Fact]
    public void CustomerCanManage_EnforcesTwoHourCutoffIncludingExactBoundary()
    {
        var now = new DateTimeOffset(2026, 1, 5, 9, 0, 0, TimeSpan.Zero);
        Assert.True(BookingRules.CustomerCanManage(now.AddHours(2), now));
        Assert.False(BookingRules.CustomerCanManage(now.AddHours(1).AddMinutes(59), now));
    }
}
