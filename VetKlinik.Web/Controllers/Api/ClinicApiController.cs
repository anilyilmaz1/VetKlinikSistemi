using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models.Dtos;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers.Api;

[ApiController]
[Route("api/clinic")]
public class ClinicApiController : ControllerBase
{
    private readonly IClinicService _clinicService;
    private readonly IAppointmentService _appointmentService;

    public ClinicApiController(IClinicService clinicService, IAppointmentService appointmentService)
    {
        _clinicService = clinicService;
        _appointmentService = appointmentService;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private string? OwnerFilter => User.IsInRole("Admin") ? null : CurrentUserId;

    [HttpGet("veterinarians")]
    public async Task<ActionResult<List<VeterinarianDto>>> GetVeterinarians([FromQuery] string? specialization)
    {
        return Ok(await _clinicService.GetVeterinariansAsync(specialization));
    }

    [HttpGet("services")]
    public async Task<ActionResult<List<ServiceDto>>> GetServices([FromQuery] decimal? maxPrice)
    {
        if (maxPrice < 0)
            return BadRequest(new { message = "maxPrice negatif olamaz." });

        return Ok(await _clinicService.GetServicesAsync(maxPrice));
    }

    [HttpGet("available-veterinarians")]
    public async Task<ActionResult<List<AvailableVeterinarianDto>>> GetAvailableVeterinarians(
        [FromQuery] int? serviceId,
        [FromQuery] DateOnly? date)
    {
        if (serviceId == null || date == null)
            return BadRequest(new { message = "serviceId ve date zorunludur." });

        if (date < DateOnly.FromDateTime(DateTime.Today))
            return BadRequest(new { message = "Geçmiş bir tarih sorgulanamaz." });

        if (!await _clinicService.ServiceExistsAsync(serviceId.Value))
            return BadRequest(new { message = "Geçersiz hizmet." });

        var day = date.Value.ToDateTime(TimeOnly.MinValue);
        return Ok(await _clinicService.GetAvailableVeterinariansAsync(serviceId.Value, day));
    }

    [Authorize(AuthenticationSchemes = ApiAuth.Scheme)]
    [HttpGet("pets/{petId:int}/history")]
    public async Task<ActionResult<PetHistoryDto>> GetPetHistory(int petId)
    {
        var history = await _clinicService.GetPetHistoryAsync(petId, OwnerFilter);

        if (history == null)
            return NotFound(new { message = "Evcil hayvan bulunamadı." });

        return Ok(history);
    }

    [Authorize(AuthenticationSchemes = ApiAuth.Scheme)]
    [HttpGet("appointments/{id:int}")]
    public async Task<ActionResult<AppointmentDto>> GetAppointment(int id)
    {
        var appointment = await _clinicService.GetAppointmentAsync(id, OwnerFilter);

        if (appointment == null)
            return NotFound(new { message = "Randevu bulunamadı." });

        return Ok(appointment);
    }

    [Authorize(AuthenticationSchemes = ApiAuth.Scheme)]
    [HttpPost("appointments")]
    public async Task<ActionResult<AppointmentDto>> CreateAppointment(CreateAppointmentDto dto)
    {
        var startTime = TimeSpan.ParseExact(dto.StartTime, @"hh\:mm", CultureInfo.InvariantCulture);

        var result = await _appointmentService.CreateAsync(CurrentUserId, new CreateAppointmentRequest(
            dto.PetId,
            dto.VeterinarianId,
            dto.ServiceId,
            dto.Date!.Value.ToDateTime(TimeOnly.MinValue),
            startTime,
            dto.OwnerNotes));

        if (!result.Success)
            return BadRequest(new { message = result.Error });

        var id = result.Appointment!.Id;
        return CreatedAtAction(nameof(GetAppointment), new { id }, await _clinicService.GetAppointmentAsync(id));
    }

    [Authorize(AuthenticationSchemes = ApiAuth.Scheme, Roles = "Admin")]
    [HttpGet("stats")]
    public async Task<ActionResult<ClinicStatsDto>> GetStats()
    {
        return Ok(await _clinicService.GetStatsAsync());
    }
}