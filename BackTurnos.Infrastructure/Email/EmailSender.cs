using System.Net;
using System.Net.Mail;
using BackTurnos.Application.Services;
using Microsoft.Extensions.Options;

namespace BackTurnos.Infrastructure.Email;

public sealed class EmailOptions
{
    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public string? SmtpUsername { get; set; }
    public string? SmtpPassword { get; set; }
    public string? From { get; set; }
    public bool EnableSsl { get; set; } = true;
    public string? PublicBaseUrl { get; set; }
}

public sealed class ConfiguredEmailSender(IOptions<EmailOptions> options, ILogger<ConfiguredEmailSender> logger, TimeZoneInfo salonTimeZone) : IEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public async Task<EmailSendResult> SendBookingConfirmationAsync(string recipient, string customerName, Guid appointmentId, string managementToken, DateTimeOffset startsAtUtc, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.SmtpHost) || string.IsNullOrWhiteSpace(_options.From))
        {
            logger.LogWarning("Email de confirmación no enviado a {Recipient}: SMTP no está configurado. Reserva {AppointmentId}.", recipient, appointmentId);
            return new(false, "El correo no se envió porque SMTP no está configurado.");
        }

        try
        {
            using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort)
            {
                EnableSsl = _options.EnableSsl,
                Credentials = string.IsNullOrWhiteSpace(_options.SmtpUsername)
                    ? CredentialCache.DefaultNetworkCredentials
                    : new NetworkCredential(_options.SmtpUsername, _options.SmtpPassword)
            };
            var startsAtLocal = TimeZoneInfo.ConvertTime(startsAtUtc, salonTimeZone);
            var managementUrl = string.IsNullOrWhiteSpace(_options.PublicBaseUrl)
                ? "la página de gestión de turnos"
                : $"{_options.PublicBaseUrl.TrimEnd('/')}/manage?appointmentId={appointmentId}&token={Uri.EscapeDataString(managementToken)}";
            using var message = new MailMessage(_options.From, recipient)
            {
                Subject = "Confirmación de turno",
                Body = $"Hola {customerName}, tu turno es {startsAtLocal:yyyy-MM-dd HH:mm zzz}. Para administrarlo visita {managementUrl}. Identificador: {appointmentId}. Token: {managementToken}."
            };
            cancellationToken.ThrowIfCancellationRequested();
            await client.SendMailAsync(message, cancellationToken);
            return new(true, null);
        }
        catch (Exception exception) when (exception is SmtpException or InvalidOperationException)
        {
            logger.LogError(exception, "No se pudo enviar el correo de confirmación de la reserva {AppointmentId}.", appointmentId);
            return new(false, "No se pudo enviar el correo de confirmación.");
        }
    }
}
