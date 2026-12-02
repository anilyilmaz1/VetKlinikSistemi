using System.ComponentModel;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Enums;

namespace VetKlinik.Web.Mcp;

[McpServerToolType]
public class ClinicMcpTools
{
    private readonly ApplicationDbContext _context;

    public ClinicMcpTools(ApplicationDbContext context)
    {
        _context = context;
    }

    [McpServerTool, Description("Klinikte görev yapan veteriner hekimleri, uzmanlık alanlarını, çalışma saatlerini ve sundukları hizmetlerin fiyatlarını listeler.")]
    public async Task<string> GetVeterinariansAndServices(
        [Description("İsteğe bağlı uzmanlık alanı filtresi (örn: Cerrahi, İç Hastalıkları)")] string? specialization = null)
    {
        var query = _context.Veterinarians
            .Include(v => v.Clinic)
            .Include(v => v.Availabilities)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.VetService)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(specialization))
        {
            var filter = specialization.Trim().ToLower();
            query = query.Where(v => v.Specialization.ToLower().Contains(filter));
        }

        var list = await query
            .OrderBy(v => v.FullName)
            .Select(v => new
            {
                v.Id,
                v.FullName,
                v.Specialization,
                Clinic = v.Clinic != null ? v.Clinic.Name : null,
                WorkingDays = v.Availabilities
                    .Where(a => a.IsAvailable)
                    .OrderBy(a => a.DayOfWeek)
                    .Select(a => $"{a.DayOfWeek}: {a.StartTime:hh\\:mm}-{a.EndTime:hh\\:mm}")
                    .ToList(),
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

        return JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true });
    }

    [McpServerTool, Description("Belirtilen evcil hayvanın aşı karnesini, yapılan aşıları ve yaklaşan sonraki doz tarihlerini getirir.")]
    public async Task<string> GetPetVaccinationSchedule(
        [Description("Evcil hayvanın adı (örn: Pamuk, Karabaş)")] string petName)
    {
        if (string.IsNullOrWhiteSpace(petName))
            return "Lütfen geçerli bir evcil hayvan adı belirtiniz.";

        var filter = petName.Trim().ToLower();

        var records = await _context.VaccinationRecords
            .Include(vr => vr.Pet)
            .Include(vr => vr.Veterinarian)
            .Where(vr => vr.Pet != null && vr.Pet.Name.ToLower().Contains(filter))
            .OrderByDescending(vr => vr.AdministeredDate)
            .Select(vr => new
            {
                PetName = vr.Pet!.Name,
                Species = vr.Pet.Species,
                vr.VaccineName,
                AdministeredDate = vr.AdministeredDate.ToString("yyyy-MM-dd"),
                NextDueDate = vr.NextDueDate.HasValue ? vr.NextDueDate.Value.ToString("yyyy-MM-dd") : "Tekrar gerektirmiyor",
                Veterinarian = vr.Veterinarian != null ? vr.Veterinarian.FullName : null,
                vr.Notes
            })
            .ToListAsync();

        if (!records.Any())
            return $"'{petName}' adlı evcil hayvana ait aşı kaydı bulunamadı.";

        return JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true });
    }

    [McpServerTool, Description("Belirtilen evcil hayvanın geçmiş muayene kayıtlarını, hekim teşhis notlarını ve randevu geçmişini sorgular.")]
    public async Task<string> GetPetExaminationHistory(
        [Description("Evcil hayvanın adı")] string petName)
    {
        if (string.IsNullOrWhiteSpace(petName))
            return "Lütfen geçerli bir evcil hayvan adı belirtiniz.";

        var filter = petName.Trim().ToLower();

        var appointments = await _context.Appointments
            .Include(a => a.Pet)
            .Include(a => a.Veterinarian)
            .Include(a => a.VetService)
            .Where(a => a.Pet != null && a.Pet.Name.ToLower().Contains(filter))
            .OrderByDescending(a => a.AppointmentDate)
            .Select(a => new
            {
                PetName = a.Pet!.Name,
                Date = a.AppointmentDate.ToString("yyyy-MM-dd"),
                Time = $"{a.StartTime:hh\\:mm} - {a.EndTime:hh\\:mm}",
                Service = a.VetService != null ? a.VetService.Name : null,
                Veterinarian = a.Veterinarian != null ? a.Veterinarian.FullName : null,
                Status = a.Status.ToString(),
                OwnerNotes = a.OwnerNotes,
                ExaminationNotes = a.ExaminationNotes
            })
            .ToListAsync();

        if (!appointments.Any())
            return $"'{petName}' adlı evcil hayvana ait randevu veya muayene geçmişi bulunamadı.";

        return JsonSerializer.Serialize(appointments, new JsonSerializerOptions { WriteIndented = true });
    }

    [McpServerTool, Description("Belirli bir tarih (YYYY-AA-GG formatında) için uygun olan veteriner hekimleri ve dolu randevu sayılarını listeler.")]
    public async Task<string> GetAvailableSlotsForDate(
        [Description("Sorgulanacak tarih (YYYY-AA-GG formatında, örn: 2026-12-05)")] string date)
    {
        if (!DateTime.TryParse(date, out var parsedDate))
            return "Geçersiz tarih formatı. Lütfen YYYY-AA-GG formatında bir tarih giriniz.";

        var targetDate = parsedDate.Date;
        var targetDay = targetDate.DayOfWeek;

        var availableVets = await _context.Veterinarians
            .Include(v => v.Availabilities)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.VetService)
            .Where(v => v.Availabilities.Any(a => a.DayOfWeek == targetDay && a.IsAvailable))
            .Select(v => new
            {
                v.Id,
                v.FullName,
                v.Specialization,
                Date = targetDate.ToString("yyyy-MM-dd"),
                WorkingHours = v.Availabilities
                    .Where(a => a.DayOfWeek == targetDay && a.IsAvailable)
                    .Select(a => $"{a.StartTime:hh\\:mm} - {a.EndTime:hh\\:mm}")
                    .FirstOrDefault(),
                ActiveAppointmentsCount = _context.Appointments.Count(a =>
                    a.VeterinarianId == v.Id &&
                    a.AppointmentDate.Date == targetDate &&
                    a.Status != AppointmentStatus.Cancelled &&
                    a.Status != AppointmentStatus.Rejected),
                Services = v.VeterinarianServices
                    .Where(vs => vs.VetService != null)
                    .Select(vs => vs.VetService!.Name)
                    .ToList()
            })
            .ToListAsync();

        if (!availableVets.Any())
            return $"{targetDate:yyyy-MM-dd} ({targetDay}) tarihinde çalışan uygun veteriner hekim bulunmamaktadır.";

        return JsonSerializer.Serialize(availableVets, new JsonSerializerOptions { WriteIndented = true });
    }
}