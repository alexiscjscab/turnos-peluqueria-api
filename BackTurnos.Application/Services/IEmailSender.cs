namespace BackTurnos.Application.Services;

public sealed record EmailSendResult(bool Sent, string? Error);

public interface IEmailSender
{
    Task<EmailSendResult> SendBookingConfirmationAsync(string recipient, string customerName, Guid appointmentId, string managementToken, DateTimeOffset startsAtUtc, CancellationToken cancellationToken);
}
