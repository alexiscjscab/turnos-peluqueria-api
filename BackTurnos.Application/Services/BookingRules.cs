using BackTurnos.Application.Domain;

namespace BackTurnos.Application.Services;

public static class BookingRules
{
    public static bool Overlaps(DateTimeOffset start, DateTimeOffset end, DateTimeOffset otherStart, DateTimeOffset otherEnd) =>
        start < otherEnd && otherStart < end;

    public static bool IsInsideSchedule(TimeSpan start, TimeSpan end, WeeklySchedule schedule) =>
        schedule.IsWorkingDay && start >= schedule.OpensAt && end <= schedule.ClosesAt && start < end;

    public static bool CustomerCanManage(DateTimeOffset appointmentStart, DateTimeOffset now) =>
        appointmentStart - now >= TimeSpan.FromHours(2);

    public static bool CanAccessProfessional(string callerRole, Guid callerId, Guid targetProfessionalId) =>
        string.Equals(callerRole, "Owner", StringComparison.Ordinal) || callerId == targetProfessionalId;

    public static bool IsBlocking(AppointmentStatus status) => status == AppointmentStatus.Reserved;
}
