using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using BackTurnos.Application.Contracts;
using BackTurnos.Application.Domain;
using BackTurnos.Application.Services;

namespace BackTurnos.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public sealed class ManagementController(SalonManagementService management, AppointmentService appointments) : ControllerBase
{
    [HttpGet("appointments")]
    public async Task<ActionResult<IReadOnlyList<AppointmentResponse>>> GetAppointments([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, [FromQuery] Guid? professionalId, CancellationToken cancellationToken)
    {
        var callerId = CallerId();
        var role = CallerRole();
        var targetId = professionalId ?? (role == "Owner" ? null : callerId);
        if (targetId.HasValue && !BookingRules.CanAccessProfessional(role, callerId, targetId.Value))
        {
            return Forbid();
        }
        if (from.HasValue && to.HasValue && to <= from)
        {
            return BadRequest(new { error = "El rango de fechas es inválido." });
        }

        return Ok(await management.GetAppointmentsAsync(from, to, targetId, cancellationToken));
    }

    [HttpPatch("appointments/{id:guid}/status")]
    public async Task<ActionResult<AppointmentResponse>> ChangeStatus(Guid id, UpdateAppointmentStatusRequest request, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.Status)) return BadRequest(new { error = "Estado de turno inválido." });
        var existing = await management.FindAppointmentAsync(id, cancellationToken);
        if (existing is null) return NotFound();
        if (!BookingRules.CanAccessProfessional(CallerRole(), CallerId(), existing.ProfessionalId)) return Forbid();
        if (request.Status == AppointmentStatus.Reserved && existing.Status != AppointmentStatus.Reserved)
        {
            return Conflict(new { error = "Para reservar nuevamente, debe validarse la disponibilidad." });
        }
        return Ok(await appointments.UpdateStatusAsync(id, request.Status, cancellationToken));
    }

    [HttpGet("professionals")]
    [Authorize(Roles = "Owner")]
    public async Task<IReadOnlyList<ProfessionalResponse>> GetTeam(CancellationToken cancellationToken) =>
        await management.GetTeamAsync(cancellationToken);

    [HttpPost("professionals")]
    [Authorize(Roles = "Owner")]
    public async Task<ActionResult<ProfessionalResponse>> CreateProfessional(CreateProfessionalRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var professional = await management.CreateProfessionalAsync(request, cancellationToken);
            return Created($"/api/professionals/{professional.Id}", professional);
        }
        catch (ProfessionalEmailInUseException)
        {
            return Conflict(new { error = "El email ya está registrado." });
        }
    }

    [HttpDelete("professionals/{id:guid}")]
    [Authorize(Roles = "Owner")]
    public async Task<IActionResult> DeactivateProfessional(Guid id, CancellationToken cancellationToken)
    {
        if (!await management.DeactivateProfessionalAsync(id, cancellationToken)) return NotFound();
        return NoContent();
    }

    [HttpGet("services")]
    [Authorize(Roles = "Owner")]
    public async Task<IReadOnlyList<ServiceResponse>> GetServices(CancellationToken cancellationToken) =>
        await management.GetServicesAsync(cancellationToken);

    [HttpPost("services")]
    [Authorize(Roles = "Owner")]
    public async Task<ActionResult<ServiceResponse>> CreateService(ServiceRequest request, CancellationToken cancellationToken)
    {
        var service = await management.CreateServiceAsync(request, cancellationToken);
        return Created($"/api/services/{service.Id}", service);
    }

    [HttpPut("services/{id:guid}")]
    [Authorize(Roles = "Owner")]
    public async Task<ActionResult<ServiceResponse>> UpdateService(Guid id, ServiceRequest request, CancellationToken cancellationToken)
    {
        var service = await management.UpdateServiceAsync(id, request, cancellationToken);
        return service is null ? NotFound() : Ok(service);
    }

    [HttpGet("professionals/{id:guid}/schedule")]
    public async Task<ActionResult<IReadOnlyList<ScheduleRequest>>> GetSchedule(Guid id, CancellationToken cancellationToken)
    {
        if (!BookingRules.CanAccessProfessional(CallerRole(), CallerId(), id)) return Forbid();
        return Ok(await management.GetScheduleAsync(id, cancellationToken));
    }

    [HttpPut("professionals/{id:guid}/schedule")]
    public async Task<IActionResult> ReplaceSchedule(Guid id, [FromBody] List<ScheduleRequest> schedule, CancellationToken cancellationToken)
    {
        if (!BookingRules.CanAccessProfessional(CallerRole(), CallerId(), id)) return Forbid();
        try
        {
            if (!await management.ReplaceScheduleAsync(id, schedule, cancellationToken)) return NotFound();
            return NoContent();
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
    }

    [HttpGet("professionals/{id:guid}/blocks")]
    public async Task<ActionResult<IReadOnlyList<TimeBlockResponse>>> GetBlocks(Guid id, CancellationToken cancellationToken)
    {
        if (!BookingRules.CanAccessProfessional(CallerRole(), CallerId(), id)) return Forbid();
        return Ok(await management.GetBlocksAsync(id, cancellationToken));
    }

    [HttpPost("professionals/{id:guid}/blocks")]
    public async Task<ActionResult<Guid>> BlockTime(Guid id, TimeBlockRequest request, CancellationToken cancellationToken)
    {
        if (!BookingRules.CanAccessProfessional(CallerRole(), CallerId(), id)) return Forbid();
        try
        {
            var blockId = await management.CreateBlockAsync(id, request, cancellationToken);
            return blockId is null
                ? NotFound()
                : Created($"/api/professionals/{id}/blocks/{blockId}", blockId);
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

    [HttpDelete("professionals/{id:guid}/blocks/{blockId:guid}")]
    public async Task<IActionResult> DeleteBlock(Guid id, Guid blockId, CancellationToken cancellationToken)
    {
        if (!BookingRules.CanAccessProfessional(CallerRole(), CallerId(), id)) return Forbid();
        if (!await management.DeleteBlockAsync(id, blockId, cancellationToken)) return NotFound();
        return NoContent();
    }

    private Guid CallerId() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string CallerRole() => User.FindFirstValue(ClaimTypes.Role)!;
}

public sealed record UpdateAppointmentStatusRequest(AppointmentStatus Status);
