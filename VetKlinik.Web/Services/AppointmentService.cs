using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.Enums;

namespace VetKlinik.Web.Services;

// Randevu oluşturmak için gereken bilgiler (MVC, API ve MCP aynı modeli kullanır)
public record CreateAppointmentRequest(
    int PetId,
    int VeterinarianId,
    int VetServiceId,
    DateTime AppointmentDate,
    TimeSpan StartTime,
    string? OwnerNotes);

// İşlem sonucu: başarılıysa Appointment dolu, değilse hata mesajı ve hatalı alan dolu
public record AppointmentResult(Appointment? Appointment, string? Error, string? Field)
{
    public bool Success => Appointment != null;

    public static AppointmentResult Ok(Appointment appointment) => new(appointment, null, null);
    public static AppointmentResult Fail(string field, string error) => new(null, error, field);
}

public record TimeSlot(TimeSpan Start, TimeSpan End);

public interface IAppointmentService
{
    Task<AppointmentResult> CreateAsync(string ownerId, CreateAppointmentRequest request);
    Task<AppointmentResult> RescheduleAsync(string ownerId, int appointmentId, DateTime date, TimeSpan startTime, string? ownerNotes);
    Task<List<TimeSlot>> GetAvailableSlotsAsync(int veterinarianId, int vetServiceId, DateTime date, int? excludeAppointmentId = null);
}

public class AppointmentService : IAppointmentService
{
    private static readonly TimeSpan SlotStep = TimeSpan.FromMinutes(30);

    private readonly ApplicationDbContext _context;

    public AppointmentService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<AppointmentResult> CreateAsync(string ownerId, CreateAppointmentRequest request)
    {
        // 1. Hayvan gerçekten bu kullanıcıya mı ait?
        var ownsPet = await _context.Pets
            .AnyAsync(p => p.Id == request.PetId && p.OwnerId == ownerId);

        if (!ownsPet)
            return AppointmentResult.Fail(nameof(request.PetId), "Geçersiz evcil hayvan seçimi.");

        if (request.OwnerNotes?.Trim().Length > 400)
            return AppointmentResult.Fail(nameof(request.OwnerNotes), "Not en fazla 400 karakter olabilir.");

        // 2. Tarih, hizmet, çalışma saati ve çakışma kontrolleri
        var check = await CheckSlotAsync(
            request.VeterinarianId, request.VetServiceId, request.AppointmentDate.Date, request.StartTime);

        if (check.Service == null)
            return AppointmentResult.Fail(check.Field, check.Error);

        // 3. Tüm kurallar sağlandı: randevu "Bekliyor" durumunda oluşur
        var appointment = new Appointment
        {
            PetId = request.PetId,
            VeterinarianId = request.VeterinarianId,
            VetServiceId = request.VetServiceId,
            AppointmentDate = request.AppointmentDate.Date,
            StartTime = request.StartTime,
            EndTime = EndTimeOf(request.StartTime, check.Service),
            DurationMinutes = check.Service.DurationMinutes,
            Price = check.Service.Price,
            Status = AppointmentStatus.Pending,
            OwnerNotes = request.OwnerNotes?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync();

        return AppointmentResult.Ok(appointment);
    }

    public async Task<AppointmentResult> RescheduleAsync(
        string ownerId, int appointmentId, DateTime date, TimeSpan startTime, string? ownerNotes)
    {
        var appointment = await _context.Appointments
            .FirstOrDefaultAsync(a => a.Id == appointmentId && a.Pet!.OwnerId == ownerId);

        if (appointment == null)
            return AppointmentResult.Fail(string.Empty, "Randevu bulunamadı.");

        if (appointment.Status != AppointmentStatus.Pending && appointment.Status != AppointmentStatus.Approved)
            return AppointmentResult.Fail(string.Empty, "Yalnızca bekleyen veya onaylanmış randevular değiştirilebilir.");

        if (ownerNotes?.Trim().Length > 400)
            return AppointmentResult.Fail(nameof(Appointment.OwnerNotes), "Not en fazla 400 karakter olabilir.");

        var check = await CheckSlotAsync(
            appointment.VeterinarianId, appointment.VetServiceId, date.Date, startTime, appointment.Id);

        if (check.Service == null)
            return AppointmentResult.Fail(check.Field, check.Error);

        appointment.AppointmentDate = date.Date;
        appointment.StartTime = startTime;
        appointment.EndTime = EndTimeOf(startTime, check.Service);
        appointment.DurationMinutes = check.Service.DurationMinutes;
        appointment.OwnerNotes = ownerNotes?.Trim();

        // Hekim yeni saati görmediği için randevu yeniden onaya düşer
        appointment.Status = AppointmentStatus.Pending;

        await _context.SaveChangesAsync();
        return AppointmentResult.Ok(appointment);
    }

    public async Task<List<TimeSlot>> GetAvailableSlotsAsync(int veterinarianId, int vetServiceId, DateTime date, int? excludeAppointmentId = null)
    {
        var slots = new List<TimeSlot>();

        if (date.Date < DateTime.Today)
            return slots;

        var service = await FindServiceOfVetAsync(veterinarianId, vetServiceId);
        var availability = await FindAvailabilityAsync(veterinarianId, date);

        if (service == null || availability == null)
            return slots;

        var duration = TimeSpan.FromMinutes(service.DurationMinutes);
        var booked = await GetBookedSlotsAsync(veterinarianId, date, excludeAppointmentId);
        var now = DateTime.Now;

        for (var start = availability.StartTime; start + duration <= availability.EndTime; start += SlotStep)
        {
            var end = start + duration;
            var isPast = date.Date == now.Date && start <= now.TimeOfDay;

            if (!isPast && !HasConflict(booked, start, end))
                slots.Add(new TimeSlot(start, end));
        }

        return slots;
    }

    // Oluşturma ve saat değiştirmenin ortak kuralları. Saat uygunsa Service dolu, değilse Error dolu döner.
    private async Task<(VetService? Service, string Field, string Error)> CheckSlotAsync(
        int veterinarianId, int vetServiceId, DateTime date, TimeSpan startTime, int? excludeAppointmentId = null)
    {
        if (date < DateTime.Today)
            return (null, nameof(Appointment.AppointmentDate), "Geçmiş bir tarihe randevu alınamaz.");

        if (date == DateTime.Today && startTime <= DateTime.Now.TimeOfDay)
            return (null, nameof(Appointment.StartTime), "Bugün için geçmiş bir saat seçilemez.");

        // Hekim bu hizmeti veriyor mu?
        var service = await FindServiceOfVetAsync(veterinarianId, vetServiceId);

        if (service == null)
            return (null, nameof(Appointment.VetServiceId), "Seçilen veteriner hekim bu hizmeti vermemektedir.");

        // Hekim o gün ve saatte çalışıyor mu?
        var endTime = EndTimeOf(startTime, service);
        var availability = await FindAvailabilityAsync(veterinarianId, date);

        if (availability == null || startTime < availability.StartTime || endTime > availability.EndTime)
            return (null, nameof(Appointment.StartTime), "Seçilen saat dilimi veteriner hekimin çalışma saatleri dışındadır.");

        // Hekimin başka bir aktif randevusuyla çakışıyor mu?
        var booked = await GetBookedSlotsAsync(veterinarianId, date, excludeAppointmentId);

        if (HasConflict(booked, startTime, endTime))
            return (null, nameof(Appointment.StartTime), "Seçilen saat dilimi dolu. Lütfen başka bir saat seçiniz.");

        return (service, string.Empty, string.Empty);
    }

    // Bitiş saati hizmet süresinden hesaplanır
    private static TimeSpan EndTimeOf(TimeSpan startTime, VetService service) =>
        startTime.Add(TimeSpan.FromMinutes(service.DurationMinutes));

    // İki aralık, biri diğeri bitmeden başlıyorsa çakışır
    private static bool HasConflict(List<TimeSlot> booked, TimeSpan start, TimeSpan end) =>
        booked.Any(b => start < b.End && end > b.Start);

    private Task<VetService?> FindServiceOfVetAsync(int veterinarianId, int vetServiceId) =>
        _context.VeterinarianServices
            .Where(vs => vs.VeterinarianId == veterinarianId && vs.VetServiceId == vetServiceId)
            .Select(vs => vs.VetService)
            .FirstOrDefaultAsync();

    private Task<VeterinarianAvailability?> FindAvailabilityAsync(int veterinarianId, DateTime date)
    {
        var day = date.DayOfWeek;

        return _context.VeterinarianAvailabilities
            .FirstOrDefaultAsync(va => va.VeterinarianId == veterinarianId && va.DayOfWeek == day && va.IsAvailable);
    }

    // İptal edilen ve reddedilen randevular saati doldurmaz.
    // Saat değiştirirken randevunun kendisi (excludeAppointmentId) çakışma sayılmaz.
    private Task<List<TimeSlot>> GetBookedSlotsAsync(int veterinarianId, DateTime date, int? excludeAppointmentId)
    {
        var day = date.Date;

        return _context.Appointments
            .Where(a =>
                a.VeterinarianId == veterinarianId &&
                a.AppointmentDate == day &&
                (excludeAppointmentId == null || a.Id != excludeAppointmentId) &&
                a.Status != AppointmentStatus.Cancelled &&
                a.Status != AppointmentStatus.Rejected)
            .Select(a => new TimeSlot(a.StartTime, a.EndTime))
            .ToListAsync();
    }
}