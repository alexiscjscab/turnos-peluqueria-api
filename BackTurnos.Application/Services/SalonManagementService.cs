using System.Data;
using BackTurnos.Application.Contracts;
using BackTurnos.Application.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BackTurnos.Application.Services;

public sealed class SalonManagementService(ISalonDbContext db, IPasswordHasher<StaffMember> passwordHasher)
{
    public async Task<IReadOnlyList<ServiceResponse>> GetPublicServicesAsync(CancellationToken cancellationToken) =>
        await db.Services.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
            .Select(x => new ServiceResponse(x.Id, x.Name, x.Description, x.Price, x.DurationMinutes)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ProfessionalResponse>> GetPublicProfessionalsAsync(CancellationToken cancellationToken) =>
        await db.Staff.AsNoTracking().Where(x => x.IsActive && (x.Role == "Owner" || x.Role == "Professional"))
            .OrderBy(x => x.Name).Select(x => new ProfessionalResponse(x.Id, x.Name)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AppointmentResponse>> GetAppointmentsAsync(DateTimeOffset? from, DateTimeOffset? to, Guid? professionalId, CancellationToken cancellationToken)
    {
        var query = db.Appointments.AsNoTracking().AsQueryable();
        if (professionalId.HasValue) query = query.Where(x => x.ProfessionalId == professionalId.Value);
        if (from.HasValue) query = query.Where(x => x.StartsAtUtc >= from.Value);
        if (to.HasValue) query = query.Where(x => x.StartsAtUtc < to.Value);
        var appointments = await query.OrderBy(x => x.StartsAtUtc).ToListAsync(cancellationToken);
        return appointments.Select(AppointmentService.ToResponse).ToList();
    }

    public Task<Appointment?> FindAppointmentAsync(Guid id, CancellationToken cancellationToken) =>
        db.Appointments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ProfessionalResponse>> GetTeamAsync(CancellationToken cancellationToken) =>
        await db.Staff.AsNoTracking().Where(x => x.Role == "Professional" && x.IsActive).OrderBy(x => x.Name)
            .Select(x => new ProfessionalResponse(x.Id, x.Name)).ToListAsync(cancellationToken);

    public async Task<ProfessionalResponse> CreateProfessionalAsync(CreateProfessionalRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Staff.AnyAsync(x => x.Email == email, cancellationToken))
        {
            throw new ProfessionalEmailInUseException();
        }

        var staff = new StaffMember { Name = request.Name.Trim(), Email = email, Role = "Professional" };
        staff.PasswordHash = passwordHasher.HashPassword(staff, request.Password);
        db.Staff.Add(staff);
        await db.SaveChangesAsync(cancellationToken);
        return new(staff.Id, staff.Name);
    }

    public async Task<bool> DeactivateProfessionalAsync(Guid id, CancellationToken cancellationToken)
    {
        var staff = await db.Staff.SingleOrDefaultAsync(x => x.Id == id && x.Role == "Professional", cancellationToken);
        if (staff is null) return false;
        staff.IsActive = false;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<ServiceResponse>> GetServicesAsync(CancellationToken cancellationToken) =>
        await db.Services.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new ServiceResponse(x.Id, x.Name, x.Description, x.Price, x.DurationMinutes)).ToListAsync(cancellationToken);

    public async Task<ServiceResponse> CreateServiceAsync(ServiceRequest request, CancellationToken cancellationToken)
    {
        var service = new SalonService
        {
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            Price = request.Price,
            DurationMinutes = request.DurationMinutes,
            IsActive = request.IsActive
        };
        db.Services.Add(service);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(service);
    }

    public async Task<ServiceResponse?> UpdateServiceAsync(Guid id, ServiceRequest request, CancellationToken cancellationToken)
    {
        var service = await db.Services.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (service is null) return null;
        service.Name = request.Name.Trim();
        service.Description = request.Description?.Trim();
        service.Price = request.Price;
        service.DurationMinutes = request.DurationMinutes;
        service.IsActive = request.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(service);
    }

    public async Task<IReadOnlyList<ScheduleRequest>> GetScheduleAsync(Guid professionalId, CancellationToken cancellationToken) =>
        await db.Schedules.AsNoTracking().Where(x => x.ProfessionalId == professionalId).OrderBy(x => x.DayOfWeek)
            .Select(x => new ScheduleRequest(x.DayOfWeek, x.OpensAt, x.ClosesAt, x.IsWorkingDay)).ToListAsync(cancellationToken);

    public async Task<bool> ReplaceScheduleAsync(Guid professionalId, IReadOnlyList<ScheduleRequest> schedule, CancellationToken cancellationToken)
    {
        if (schedule.Count != 7 || schedule.Select(x => x.DayOfWeek).Distinct().Count() != 7 ||
            schedule.Any(x => !Enum.IsDefined(x.DayOfWeek) ||
                              (x.IsWorkingDay && (x.OpensAt < TimeSpan.Zero || x.ClosesAt > TimeSpan.FromDays(1) || x.OpensAt >= x.ClosesAt))))
        {
            throw new ArgumentException("Debe especificarse un horario válido para cada día de la semana.");
        }
        if (!await db.Staff.AnyAsync(x => x.Id == professionalId && x.IsActive, cancellationToken)) return false;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Schedules.RemoveRange(db.Schedules.Where(x => x.ProfessionalId == professionalId));
        db.Schedules.AddRange(schedule.Select(x => new WeeklySchedule
        {
            ProfessionalId = professionalId,
            DayOfWeek = x.DayOfWeek,
            OpensAt = x.OpensAt,
            ClosesAt = x.ClosesAt,
            IsWorkingDay = x.IsWorkingDay
        }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<TimeBlockResponse>> GetBlocksAsync(Guid professionalId, CancellationToken cancellationToken) =>
        await db.TimeBlocks.AsNoTracking().Where(x => x.ProfessionalId == professionalId).OrderBy(x => x.StartsAtUtc)
            .Select(x => new TimeBlockResponse(x.Id, x.ProfessionalId, x.StartsAtUtc, x.EndsAtUtc, x.Reason)).ToListAsync(cancellationToken);

    public async Task<Guid?> CreateBlockAsync(Guid professionalId, TimeBlockRequest request, CancellationToken cancellationToken)
    {
        if (request.StartsAt >= request.EndsAt)
        {
            throw new ArgumentException("El rango del bloqueo debe ser válido.");
        }
        if (!await db.Staff.AnyAsync(x => x.Id == professionalId && x.IsActive, cancellationToken)) return null;

        var startsAt = request.StartsAt.ToUniversalTime();
        var endsAt = request.EndsAt.ToUniversalTime();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var overlapsBooking = await db.Appointments.AnyAsync(x => x.ProfessionalId == professionalId &&
            x.Status == AppointmentStatus.Reserved && x.StartsAtUtc < endsAt && x.EndsAtUtc > startsAt, cancellationToken);
        if (overlapsBooking)
        {
            throw new InvalidOperationException("El bloqueo coincide con un turno reservado.");
        }

        var block = new TimeBlock
        {
            ProfessionalId = professionalId,
            StartsAtUtc = startsAt,
            EndsAtUtc = endsAt,
            Reason = request.Reason?.Trim()
        };
        db.TimeBlocks.Add(block);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return block.Id;
    }

    public async Task<bool> DeleteBlockAsync(Guid professionalId, Guid blockId, CancellationToken cancellationToken)
    {
        var block = await db.TimeBlocks.SingleOrDefaultAsync(x => x.Id == blockId && x.ProfessionalId == professionalId, cancellationToken);
        if (block is null) return false;
        db.TimeBlocks.Remove(block);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static ServiceResponse ToResponse(SalonService service) =>
        new(service.Id, service.Name, service.Description, service.Price, service.DurationMinutes);
}

public sealed class ProfessionalEmailInUseException : Exception
{
}
