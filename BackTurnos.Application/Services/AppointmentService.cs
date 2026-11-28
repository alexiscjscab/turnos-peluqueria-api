using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using BackTurnos.Application.Contracts;
using BackTurnos.Application.Domain;

namespace BackTurnos.Application.Services;

public sealed class AppointmentService(ISalonDbContext db, AvailabilityService availability, IEmailSender emailSender, TimeProvider timeProvider, ILogger<AppointmentService> logger)
{
    public async Task<BookingResponse> CreateAsync(CreateAppointmentRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var service = await db.Services.SingleOrDefaultAsync(x => x.Id == request.ServiceId && x.IsActive, cancellationToken)
            ?? throw new KeyNotFoundException("El servicio no existe o está inactivo.");
        var candidates = await availability.GetSlotsAsync(DateOnly.FromDateTime(request.StartsAtLocal), request.ServiceId, request.ProfessionalId, cancellationToken);
        var startsAt = availability.ToUtc(request.StartsAtLocal);
        var selected = candidates.FirstOrDefault(x => x.StartsAt == startsAt);
        if (selected is null)
        {
            throw new InvalidOperationException("El horario solicitado ya no está disponible.");
        }

        var rawToken = CreateToken();
        var appointment = new Appointment
        {
            ProfessionalId = selected.ProfessionalId,
            ServiceId = service.Id,
            CustomerName = request.CustomerName.Trim(),
            CustomerEmail = request.CustomerEmail.Trim().ToLowerInvariant(),
            CustomerPhone = string.IsNullOrWhiteSpace(request.CustomerPhone) ? null : request.CustomerPhone.Trim(),
            StartsAtUtc = selected.StartsAt,
            EndsAtUtc = selected.EndsAt,
            ManagementTokenHash = HashToken(rawToken)
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var email = await emailSender.SendBookingConfirmationAsync(appointment.CustomerEmail, appointment.CustomerName, appointment.Id, rawToken, appointment.StartsAtUtc, cancellationToken);
        if (!email.Sent)
        {
            logger.LogWarning("La reserva {AppointmentId} quedó creada, pero el email falló: {Error}", appointment.Id, email.Error);
        }
        return new(ToResponse(appointment), email.Sent, email.Error);
    }

    public async Task<AppointmentResponse> CancelByCustomerAsync(Guid id, string token, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var appointment = await FindManageableAsync(id, token, cancellationToken);
        if (!BookingRules.CustomerCanManage(appointment.StartsAtUtc, timeProvider.GetUtcNow()))
        {
            throw new InvalidOperationException("El cliente solo puede cancelar o reprogramar hasta 2 horas antes del turno.");
        }
        appointment.Status = AppointmentStatus.Cancelled;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToResponse(appointment);
    }

    public async Task<BookingResponse> RescheduleByCustomerAsync(Guid id, RescheduleAppointmentRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var appointment = await FindManageableAsync(id, request.Token, cancellationToken);
        if (!BookingRules.CustomerCanManage(appointment.StartsAtUtc, timeProvider.GetUtcNow()))
        {
            throw new InvalidOperationException("El cliente solo puede cancelar o reprogramar hasta 2 horas antes del turno.");
        }
        var serviceId = appointment.ServiceId;
        var candidates = await availability.GetSlotsAsync(DateOnly.FromDateTime(request.StartsAtLocal), serviceId, request.ProfessionalId, cancellationToken, appointment.Id);
        var startsAt = availability.ToUtc(request.StartsAtLocal);
        var selected = candidates.FirstOrDefault(x => x.StartsAt == startsAt);
        if (selected is null)
        {
            throw new InvalidOperationException("El horario solicitado ya no está disponible.");
        }
        appointment.ProfessionalId = selected.ProfessionalId;
        appointment.StartsAtUtc = selected.StartsAt;
        appointment.EndsAtUtc = selected.EndsAt;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var email = await emailSender.SendBookingConfirmationAsync(appointment.CustomerEmail, appointment.CustomerName, appointment.Id, request.Token, appointment.StartsAtUtc, cancellationToken);
        if (!email.Sent)
        {
            logger.LogWarning("La reprogramación del turno {AppointmentId} se guardó, pero el email falló: {Error}", appointment.Id, email.Error);
        }
        return new(ToResponse(appointment), email.Sent, email.Error);
    }

    public async Task<AppointmentResponse> UpdateStatusAsync(Guid id, AppointmentStatus status, CancellationToken cancellationToken)
    {
        var appointment = await db.Appointments.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new KeyNotFoundException("El turno no existe.");
        appointment.Status = status;
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(appointment);
    }

    public static AppointmentResponse ToResponse(Appointment appointment) => new(
        appointment.Id, appointment.ProfessionalId, appointment.ServiceId, appointment.CustomerName,
        appointment.CustomerEmail, appointment.CustomerPhone, appointment.StartsAtUtc, appointment.EndsAtUtc, appointment.Status);

    public static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private async Task<Appointment> FindManageableAsync(Guid id, string rawToken, CancellationToken cancellationToken)
    {
        var tokenHash = HashToken(rawToken);
        var appointment = await db.Appointments.SingleOrDefaultAsync(x => x.Id == id && x.ManagementTokenHash == tokenHash, cancellationToken)
            ?? throw new KeyNotFoundException("El turno o token de gestión no es válido.");
        if (appointment.Status != AppointmentStatus.Reserved)
        {
            throw new InvalidOperationException("El turno no está reservado.");
        }
        return appointment;
    }

    private static string CreateToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        .TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
