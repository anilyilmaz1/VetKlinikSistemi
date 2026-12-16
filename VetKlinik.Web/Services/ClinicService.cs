using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Dtos;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.Enums;

namespace VetKlinik.Web.Services;

public interface IClinicService
{
    Task<List<VeterinarianDto>> GetVeterinariansAsync(string? specialization);
    Task<bool> ServiceExistsAsync(int serviceId);
    Task<List<AvailableVeterinarianDto>> GetAvailableVeterinariansAsync(int serviceId, DateTime date);
    Task<List<Pet>> FindPetsAsync(string ownerId, string petName);
    Task<List<VaccinationDto>> GetVaccinationsAsync(int petId);
    Task<List<AppointmentDto>> GetAppointmentsAsync(int petId);
    Task<AppointmentDto?> GetAppointmentAsync(int appointmentId);
}

// Okuma işlemleri: REST API ve MCP araçları aynı sorguları buradan kullanır
public class ClinicService : IClinicService
{
    private readonly ApplicationDbContext _context;
    private readonly IAppointmentService _appointmentService;

    public ClinicService(ApplicationDbContext context, IAppointmentService appointmentService)
    {
        _context = context;
        _appointmentService = appointmentService;
    }

    public async Task<List<VeterinarianDto>> GetVeterinariansAsync(string? specialization)
    {
        var query = _context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.Availabilities)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.VetService)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(specialization))
        {
            var filter = specialization.Trim();
            query = query.Where(v => v.Specialization.Contains(filter));
        }

        var vets = await query.OrderBy(v => v.FullName).ToListAsync();

        return vets.Select(v => new VeterinarianDto(
            v.Id,
            v.FullName,
            v.Specialization,
            v.Clinic?.Name,
            v.Availabilities
                .Where(a => a.IsAvailable)
                .OrderBy(a => a.DayOfWeek)
                .Select(a => $"{DayName(a.DayOfWeek)} {FormatTime(a.StartTime)}-{FormatTime(a.EndTime)}")
                .ToList(),
            v.VeterinarianServices
                .Where(vs => vs.VetService != null)
                .Select(vs => ToDto(vs.VetService!))
                .ToList())).ToList();
    }

    public Task<bool> ServiceExistsAsync(int serviceId) =>
        _context.VetServices.AnyAsync(s => s.Id == serviceId);

    // Hizmeti veren ve o gün en az bir boş saati olan hekimler
    public async Task<List<AvailableVeterinarianDto>> GetAvailableVeterinariansAsync(int serviceId, DateTime date)
    {
        var vets = await _context.Veterinarians
            .AsNoTracking()
            .Where(v => v.VeterinarianServices.Any(vs => vs.VetServiceId == serviceId))
            .OrderBy(v => v.FullName)
            .ToListAsync();

        var result = new List<AvailableVeterinarianDto>();

        foreach (var vet in vets)
        {
            // Boş saat hesabı tek yerde: AppointmentService
            var slots = await _appointmentService.GetAvailableSlotsAsync(vet.Id, serviceId, date);

            if (slots.Count > 0)
            {
                result.Add(new AvailableVeterinarianDto(
                    vet.Id,
                    vet.FullName,
                    slots.Select(s => $"{FormatTime(s.Start)}-{FormatTime(s.End)}").ToList()));
            }
        }

        return result;
    }

    // Yalnızca verilen kullanıcının hayvanlarında arar
    public Task<List<Pet>> FindPetsAsync(string ownerId, string petName)
    {
        var name = petName.Trim();

        return _context.Pets
            .AsNoTracking()
            .Where(p => p.OwnerId == ownerId && p.Name == name)
            .ToListAsync();
    }

    public async Task<List<VaccinationDto>> GetVaccinationsAsync(int petId)
    {
        var records = await _context.VaccinationRecords
            .AsNoTracking()
            .Include(vr => vr.Pet)
            .Include(vr => vr.Veterinarian)
            .Where(vr => vr.PetId == petId)
            .OrderByDescending(vr => vr.AdministeredDate)
            .ToListAsync();

        return records.Select(vr => new VaccinationDto(
            vr.Id,
            vr.Pet!.Name,
            vr.VaccineName,
            DateOnly.FromDateTime(vr.AdministeredDate),
            vr.NextDueDate.HasValue ? DateOnly.FromDateTime(vr.NextDueDate.Value) : null,
            vr.NextDueDate.HasValue && vr.NextDueDate.Value.Date >= DateTime.Today,
            vr.Veterinarian?.FullName,
            vr.Notes)).ToList();
    }

    public async Task<List<AppointmentDto>> GetAppointmentsAsync(int petId)
    {
        var appointments = await AppointmentsWithDetails()
            .Where(a => a.PetId == petId)
            .OrderByDescending(a => a.AppointmentDate)
            .ThenByDescending(a => a.StartTime)
            .ToListAsync();

        return appointments.Select(ToDto).ToList();
    }

    public async Task<AppointmentDto?> GetAppointmentAsync(int appointmentId)
    {
        var appointment = await AppointmentsWithDetails()
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        return appointment == null ? null : ToDto(appointment);
    }

    private IQueryable<Appointment> AppointmentsWithDetails() =>
        _context.Appointments
            .AsNoTracking()
            .Include(a => a.Pet)
            .Include(a => a.Veterinarian)
            .Include(a => a.VetService);

    private static ServiceDto ToDto(VetService s) =>
        new(s.Id, s.Name, s.Description, s.Price, s.DurationMinutes);

    private static AppointmentDto ToDto(Appointment a) => new(
        a.Id,
        a.Pet!.Name,
        DateOnly.FromDateTime(a.AppointmentDate),
        FormatTime(a.StartTime),
        FormatTime(a.EndTime),
        a.VetService!.Name,
        a.Veterinarian!.FullName,
        a.DurationMinutes,
        a.Price,
        StatusName(a.Status),
        a.OwnerNotes,
        a.ExaminationNotes);

    private static string FormatTime(TimeSpan time) => time.ToString(@"hh\:mm");

    private static string StatusName(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "Bekliyor",
        AppointmentStatus.Approved => "Onaylandı",
        AppointmentStatus.Rejected => "Reddedildi",
        AppointmentStatus.Completed => "Tamamlandı",
        AppointmentStatus.Cancelled => "İptal edildi",
        _ => status.ToString()
    };

    private static string DayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Pazartesi",
        DayOfWeek.Tuesday => "Salı",
        DayOfWeek.Wednesday => "Çarşamba",
        DayOfWeek.Thursday => "Perşembe",
        DayOfWeek.Friday => "Cuma",
        DayOfWeek.Saturday => "Cumartesi",
        _ => "Pazar"
    };
}