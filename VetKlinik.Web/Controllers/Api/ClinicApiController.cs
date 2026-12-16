using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Enums;

namespace VetKlinik.Web.Controllers.Api;

[ApiController]
[Route("api/clinic")]
public class ClinicApiController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public ClinicApiController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET: /api/clinic/veterinarians?specialization=Cerrahi
    [HttpGet("veterinarians")]
    public async Task<IActionResult> GetVeterinarians([FromQuery] string? specialization)
    {
        var query = _context.Veterinarians
            .Include(v => v.Clinic)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.VetService)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(specialization))
        {
            var filter = specialization.Trim().ToLower();
            query = query.Where(v => v.Specialization.ToLower().Contains(filter));
        }

        var result = await query
            .OrderBy(v => v.FullName)
            .Select(v => new
            {
                v.Id,
                v.FullName,
                v.Specialization,
                v.Bio,
                ClinicName = v.Clinic != null ? v.Clinic.Name : null,
                Services = v.VeterinarianServices
                    .Where(vs => vs.VetService != null)
                    .Select(vs => new
                    {
                        vs.VetService!.Id,
                        vs.VetService.Name,
                        vs.VetService.Price,
                        vs.VetService.DurationMinutes
                    })
                    .ToList()
            })
            .ToListAsync();

        return Ok(result);
    }

    // GET: /api/clinic/available-veterinarians?date=2026-12-05&serviceId=1
    [HttpGet("available-veterinarians")]
    public async Task<IActionResult> GetAvailableVeterinarians([FromQuery] DateTime? date, [FromQuery] int? serviceId)
    {
        var targetDate = (date ?? DateTime.Today.AddDays(1)).Date;
        var targetDay = targetDate.DayOfWeek;

        var query = _context.Veterinarians
            .Include(v => v.Availabilities)
            .Include(v => v.VeterinarianServices)
            .Where(v => v.Availabilities.Any(a => a.DayOfWeek == targetDay && a.IsAvailable));

        if (serviceId.HasValue)
        {
            query = query.Where(v => v.VeterinarianServices.Any(vs => vs.VetServiceId == serviceId.Value));
        }

        var veterinarians = await query
            .OrderBy(v => v.FullName)
            .Select(v => new
            {
                v.Id,
                v.FullName,
                v.Specialization,
                Date = targetDate.ToString("yyyy-MM-dd"),
                DayOfWeek = targetDay.ToString(),
                WorkingHours = v.Availabilities
                    .Where(a => a.DayOfWeek == targetDay && a.IsAvailable)
                    .Select(a => new
                    {
                        Start = a.StartTime.ToString(@"hh\:mm"),
                        End = a.EndTime.ToString(@"hh\:mm")
                    })
                    .FirstOrDefault(),
                BookedAppointmentsCount = _context.Appointments.Count(app =>
                    app.VeterinarianId == v.Id &&
                    app.AppointmentDate.Date == targetDate &&
                    app.Status != AppointmentStatus.Cancelled &&
                    app.Status != AppointmentStatus.Rejected)
            })
            .ToListAsync();

        return Ok(veterinarians);
    }

    // GET: /api/clinic/services?maxPrice=1000
    [HttpGet("services")]
    public async Task<IActionResult> GetServices([FromQuery] decimal? maxPrice)
    {
        var query = _context.VetServices.AsQueryable();

        if (maxPrice.HasValue)
        {
            query = query.Where(s => s.Price <= maxPrice.Value);
        }

        var services = await query
            .OrderBy(s => s.Price)
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.Description,
                s.Price,
                s.DurationMinutes,
                VeterinarianCount = s.VeterinarianServices.Count
            })
            .ToListAsync();

        return Ok(services);
    }

    // GET: /api/clinic/pets/1/history
    // Yalnızca hayvanın sahibi veya Admin görebilir
    [Authorize(AuthenticationSchemes = ApiAuth.Scheme)]
    [HttpGet("pets/{petId:int}/history")]
    public async Task<IActionResult> GetPetHistory(int petId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var isAdmin = User.IsInRole("Admin");

        // Başkasının hayvanı için de 404 döner, böylece kaydın varlığı belli olmaz
        var pet = await _context.Pets
            .Where(p => p.Id == petId && (isAdmin || p.OwnerId == userId))
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.Species,
                p.Breed,
                BirthDate = p.BirthDate.ToString("yyyy-MM-dd"),
                p.WeightKg
            })
            .FirstOrDefaultAsync();

        if (pet == null)
            return NotFound(new { message = "Evcil hayvan bulunamadı." });

        var appointments = await _context.Appointments
            .Where(a => a.PetId == petId)
            .OrderByDescending(a => a.AppointmentDate)
            .Select(a => new
            {
                a.Id,
                Date = a.AppointmentDate.ToString("yyyy-MM-dd"),
                Time = $"{a.StartTime:hh\\:mm} - {a.EndTime:hh\\:mm}",
                ServiceName = a.VetService != null ? a.VetService.Name : null,
                VeterinarianName = a.Veterinarian != null ? a.Veterinarian.FullName : null,
                Status = a.Status.ToString(),
                a.ExaminationNotes
            })
            .ToListAsync();

        var vaccinations = await _context.VaccinationRecords
            .Where(vr => vr.PetId == petId)
            .OrderByDescending(vr => vr.AdministeredDate)
            .Select(vr => new
            {
                vr.Id,
                vr.VaccineName,
                AdministeredDate = vr.AdministeredDate.ToString("yyyy-MM-dd"),
                NextDueDate = vr.NextDueDate.HasValue ? vr.NextDueDate.Value.ToString("yyyy-MM-dd") : null,
                VeterinarianName = vr.Veterinarian != null ? vr.Veterinarian.FullName : null,
                vr.Notes
            })
            .ToListAsync();

        return Ok(new
        {
            Pet = pet,
            Appointments = appointments,
            Vaccinations = vaccinations
        });
    }

    // GET: /api/clinic/stats
    [Authorize(AuthenticationSchemes = ApiAuth.Scheme, Roles = "Admin")]
    [HttpGet("stats")]
    public async Task<IActionResult> GetClinicStats()
    {
        var totalAppointments = await _context.Appointments.CountAsync();
        var completedAppointments = await _context.Appointments.CountAsync(a => a.Status == AppointmentStatus.Completed);
        var totalRevenue = await _context.Appointments
            .Where(a => a.Status == AppointmentStatus.Completed)
            .SumAsync(a => (decimal?)a.Price) ?? 0m;

        var topServices = await _context.Appointments
            .Where(a => a.VetService != null)
            .GroupBy(a => a.VetService!.Name)
            .Select(g => new
            {
                ServiceName = g.Key,
                AppointmentCount = g.Count(),
                TotalRevenue = g.Where(x => x.Status == AppointmentStatus.Completed).Sum(x => x.Price)
            })
            .OrderByDescending(x => x.AppointmentCount)
            .ToListAsync();

        return Ok(new
        {
            TotalVeterinarians = await _context.Veterinarians.CountAsync(),
            TotalPets = await _context.Pets.CountAsync(),
            TotalAppointments = totalAppointments,
            CompletedAppointments = completedAppointments,
            CompletedRevenue = totalRevenue,
            ServiceBreakdown = topServices
        });
    }
}