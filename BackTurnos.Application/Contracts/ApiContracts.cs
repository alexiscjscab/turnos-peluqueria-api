using System.ComponentModel.DataAnnotations;
using BackTurnos.Application.Domain;

namespace BackTurnos.Application.Contracts;

public sealed record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);
public sealed record LoginResponse(string Token, DateTimeOffset ExpiresAtUtc, Guid StaffId, string Name, string Role);
public sealed record CreateProfessionalRequest([Required, StringLength(120, MinimumLength = 1)] string Name, [Required, EmailAddress, StringLength(320)] string Email, [Required, MinLength(12)] string Password);
public sealed record ProfessionalResponse(Guid Id, string Name);
public sealed record ServiceRequest([Required, StringLength(120, MinimumLength = 1)] string Name, string? Description, [Range(0, 100000)] decimal Price, [Range(5, 600)] int DurationMinutes, bool IsActive = true);
public sealed record ServiceResponse(Guid Id, string Name, string? Description, decimal Price, int DurationMinutes);
public sealed record ScheduleRequest(DayOfWeek DayOfWeek, TimeSpan OpensAt, TimeSpan ClosesAt, bool IsWorkingDay = true);
public sealed record TimeBlockRequest(DateTimeOffset StartsAt, DateTimeOffset EndsAt, string? Reason);
public sealed record TimeBlockResponse(Guid Id, Guid ProfessionalId, DateTimeOffset StartsAtUtc, DateTimeOffset EndsAtUtc, string? Reason);
public sealed record CreateAppointmentRequest(Guid ServiceId, Guid? ProfessionalId, DateTime StartsAtLocal, [Required, StringLength(120, MinimumLength = 1)] string CustomerName, [Required, EmailAddress, StringLength(320)] string CustomerEmail, [Phone, StringLength(32)] string? CustomerPhone);
public sealed record RescheduleAppointmentRequest([Required] string Token, Guid? ProfessionalId, DateTime StartsAtLocal);
public sealed record AppointmentTokenRequest([Required] string Token);
public sealed record AppointmentResponse(Guid Id, Guid ProfessionalId, Guid ServiceId, string CustomerName, string CustomerEmail, string? CustomerPhone, DateTimeOffset StartsAtUtc, DateTimeOffset EndsAtUtc, AppointmentStatus Status);
public sealed record AvailableSlotResponse(Guid ProfessionalId, string ProfessionalName, DateTimeOffset StartsAt, DateTimeOffset EndsAt);
public sealed record BookingResponse(AppointmentResponse Appointment, bool ConfirmationEmailSent, string? EmailError);
