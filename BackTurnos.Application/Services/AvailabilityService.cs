using BackTurnos.Application.Contracts;
using BackTurnos.Application.Domain;
using Microsoft.EntityFrameworkCore;

namespace BackTurnos.Application.Services;

public sealed class AvailabilityService(ISalonDbContext db, TimeZoneInfo salonTimeZone, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<AvailableSlotResponse>> GetSlotsAsync(DateOnly date, Guid serviceId, Guid? professionalId, CancellationToken cancellationToken, Guid? excludingAppointmentId = null)
    {
        var service = await db.Services.AsNoTracking().SingleOrDefaultAsync(x => x.Id == serviceId && x.IsActive, cancellationToken);
        if (service is null)
        {
            throw new KeyNotFoundException("El servicio no existe o está inactivo.");
        }

        var professionals = await db.Staff.AsNoTracking()
            .Where(x => x.IsActive && (x.Role == "Owner" || x.Role == "Professional") && (professionalId == null || x.Id == professionalId))
            .OrderBy(x => x.Name)
            .Select(x => new { x.Id, x.Name })
            .ToListAsync(cancellationToken);

        var localDayStart = date.ToDateTime(TimeOnly.MinValue);
        var localDayEnd = date.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var rangeStart = ToUtc(localDayStart);
        var rangeEnd = ToUtc(localDayEnd);
        var reserved = await db.Appointments.AsNoTracking()
            .Where(x => x.Status == AppointmentStatus.Reserved && x.StartsAtUtc < rangeEnd && x.EndsAtUtc > rangeStart &&
                        (excludingAppointmentId == null || x.Id != excludingAppointmentId))
            .Select(x => new { x.ProfessionalId, x.StartsAtUtc, x.EndsAtUtc })
            .ToListAsync(cancellationToken);
        var blocks = await db.TimeBlocks.AsNoTracking()
            .Where(x => x.StartsAtUtc < rangeEnd && x.EndsAtUtc > rangeStart)
            .Select(x => new { x.ProfessionalId, x.StartsAtUtc, x.EndsAtUtc })
            .ToListAsync(cancellationToken);
        var schedules = await db.Schedules.AsNoTracking()
            .Where(x => x.DayOfWeek == date.DayOfWeek)
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        var slots = new List<AvailableSlotResponse>();
        foreach (var professional in professionals)
        {
            var schedule = schedules.SingleOrDefault(x => x.ProfessionalId == professional.Id);
            if (schedule is null || !schedule.IsWorkingDay || schedule.OpensAt >= schedule.ClosesAt)
            {
                continue;
            }

            for (var localStart = localDayStart.Add(schedule.OpensAt); localStart.AddMinutes(service.DurationMinutes).TimeOfDay <= schedule.ClosesAt; localStart = localStart.AddMinutes(15))
            {
                var localEnd = localStart.AddMinutes(service.DurationMinutes);
                var start = ToUtc(localStart);
                var end = ToUtc(localEnd);
                if (!BookingRules.IsInsideSchedule(localStart.TimeOfDay, localEnd.TimeOfDay, schedule) || start <= now ||
                    reserved.Any(x => x.ProfessionalId == professional.Id && BookingRules.Overlaps(start, end, x.StartsAtUtc, x.EndsAtUtc)) ||
                    blocks.Any(x => x.ProfessionalId == professional.Id && BookingRules.Overlaps(start, end, x.StartsAtUtc, x.EndsAtUtc)))
                {
                    continue;
                }

                slots.Add(new(professional.Id, professional.Name, start, end));
            }
        }

        return slots;
    }

    public DateTimeOffset ToUtc(DateTime localDateTime)
    {
        if (localDateTime.Kind != DateTimeKind.Unspecified)
        {
            throw new ArgumentException("La hora solicitada debe ser local y no incluir un desplazamiento UTC.");
        }
        var local = localDateTime;
        if (salonTimeZone.IsInvalidTime(local) || salonTimeZone.IsAmbiguousTime(local))
        {
            throw new ArgumentException("La hora local no existe o es ambigua por el cambio horario.");
        }

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, salonTimeZone), TimeSpan.Zero);
    }
}
