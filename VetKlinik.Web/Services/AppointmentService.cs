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
    Task<List<TimeSlot>> GetAvailableSlotsAsync(int veterinarianId, int vetServiceId, DateTime date);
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

        // 2. Tarih ve not kontrolleri
        var date = request.AppointmentDate.Date;

        if (date < DateTime.Today)
            return AppointmentResult.Fail(nameof(request.AppointmentDate), "Geçmiş bir tarihe randevu alınamaz.");

        if (date == DateTime.Today && request.StartTime <= DateTime.Now.TimeOfDay)
            return AppointmentResult.Fail(nameof(request.StartTime), "Bugün için geçmiş bir saat seçilemez.");

        if (request.OwnerNotes?.Trim().Length > 400)
            return AppointmentResult.Fail(nameof(request.OwnerNotes), "Not en fazla 400 karakter olabilir.");

        // 3. Hekim bu hizmeti veriyor mu?
        var service = await FindServiceOfVetAsync(request.VeterinarianId, request.VetServiceId);

        if (service == null)
            return AppointmentResult.Fail(nameof(request.VetServiceId), "Seçilen veteriner hekim bu hizmeti vermemektedir.");

        // Bitiş saati hizmet süresinden hesaplanır
        var endTime = request.StartTime.Add(TimeSpan.FromMinutes(service.DurationMinutes));

        // 4. Hekim o gün ve saatte çalışıyor mu?
        var availability = await FindAvailabilityAsync(request.VeterinarianId, date);

        if (availability == null || request.StartTime < availability.StartTime || endTime > availability.EndTime)
            return AppointmentResult.Fail(nameof(request.StartTime), "Seçilen saat dilimi veteriner hekimin çalışma saatleri dışındadır.");

        // 5. Aynı hekimin başka bir aktif randevusuyla çakışıyor mu?
        var booked = await GetBookedSlotsAsync(request.VeterinarianId, date);

        if (HasConflict(booked, request.StartTime, endTime))
            return AppointmentResult.Fail(nameof(request.StartTime), "Seçilen saat dilimi dolu. Lütfen başka bir saat seçiniz.");

        // 6. Tüm kurallar sağlandı: randevu "Bekliyor" durumunda oluşur
        var appointment = new Appointment
        {
            PetId = request.PetId,
            VeterinarianId = request.VeterinarianId,
            VetServiceId = request.VetServiceId,
            AppointmentDate = date,
            StartTime = request.StartTime,
            EndTime = endTime,
            DurationMinutes = service.DurationMinutes,
            Price = service.Price,
            Status = AppointmentStatus.Pending,
            OwnerNotes = request.OwnerNotes?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync();

        return AppointmentResult.Ok(appointment);
    }

    public async Task<List<TimeSlot>> GetAvailableSlotsAsync(int veterinarianId, int vetServiceId, DateTime date)
    {
        var slots = new List<TimeSlot>();

        if (date.Date < DateTime.Today)
            return slots;

        var service = await FindServiceOfVetAsync(veterinarianId, vetServiceId);
        var availability = await FindAvailabilityAsync(veterinarianId, date);

        if (service == null || availability == null)
            return slots;

        var duration = TimeSpan.FromMinutes(service.DurationMinutes);
        var booked = await GetBookedSlotsAsync(veterinarianId, date);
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

    // İptal edilen ve reddedilen randevular saati doldurmaz
    private Task<List<TimeSlot>> GetBookedSlotsAsync(int veterinarianId, DateTime date)
    {
        var day = date.Date;

        return _context.Appointments
            .Where(a =>
                a.VeterinarianId == veterinarianId &&
                a.AppointmentDate == day &&
                a.Status != AppointmentStatus.Cancelled &&
                a.Status != AppointmentStatus.Rejected)
            .Select(a => new TimeSlot(a.StartTime, a.EndTime))
            .ToListAsync();
    }
}