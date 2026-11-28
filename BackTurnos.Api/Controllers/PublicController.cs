using Microsoft.AspNetCore.Mvc;
using BackTurnos.Application.Contracts;
using BackTurnos.Application.Services;

namespace BackTurnos.Api.Controllers;

[ApiController]
[Route("api/public")]
public sealed class PublicController(SalonManagementService management, AvailabilityService availability, AppointmentService appointments) : ControllerBase
{
    [HttpGet("services")]
    public async Task<IReadOnlyList<ServiceResponse>> Services(CancellationToken cancellationToken) =>
        await management.GetPublicServicesAsync(cancellationToken);

    [HttpGet("professionals")]
    public async Task<IReadOnlyList<ProfessionalResponse>> Professionals(CancellationToken cancellationToken) =>
        await management.GetPublicProfessionalsAsync(cancellationToken);

    [HttpGet("availability")]
    public async Task<ActionResult<IReadOnlyList<AvailableSlotResponse>>> Availability([FromQuery] DateOnly date, [FromQuery] Guid serviceId, [FromQuery] Guid? professionalId, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await availability.GetSlotsAsync(date, serviceId, professionalId, cancellationToken));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new { error = exception.Message });
        }
    }

    [HttpPost("appointments")]
    public async Task<ActionResult<BookingResponse>> CreateAppointment(CreateAppointmentRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await appointments.CreateAsync(request, cancellationToken);
            return Created($"/api/appointments/{response.Appointment.Id}", response);
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new { error = exception.Message });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { error = exception.Message });
        }
    }

    [HttpPost("appointments/{id:guid}/cancel")]
    public async Task<ActionResult<AppointmentResponse>> Cancel(Guid id, AppointmentTokenRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await appointments.CancelByCustomerAsync(id, request.Token, cancellationToken));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { error = exception.Message });
        }
    }

    [HttpPost("appointments/{id:guid}/reschedule")]
    public async Task<ActionResult<BookingResponse>> Reschedule(Guid id, RescheduleAppointmentRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await appointments.RescheduleByCustomerAsync(id, request, cancellationToken));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new { error = exception.Message });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { error = exception.Message });
        }
    }
}
