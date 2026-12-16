using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Web.Models.Dtos;

// DTO: Veritabanı entity'si yerine dışarıya yalnızca gerekli alanları gönderen sınıflar

public record ServiceDto(int Id, string Name, string? Description, decimal Price, int DurationMinutes);

public record VeterinarianDto(
    int Id,
    string FullName,
    string Specialization,
    string? ClinicName,
    List<string> WorkingHours,
    List<ServiceDto> Services);

public record AvailableVeterinarianDto(int VeterinarianId, string FullName, List<string> AvailableSlots);

public record VaccinationDto(
    int Id,
    string PetName,
    string VaccineName,
    DateOnly AdministeredDate,
    DateOnly? NextDueDate,
    bool IsUpcoming,
    string? VeterinarianName,
    string? Notes);

public record AppointmentDto(
    int Id,
    string PetName,
    DateOnly Date,
    string StartTime,
    string EndTime,
    string ServiceName,
    string VeterinarianName,
    int DurationMinutes,
    decimal Price,
    string Status,
    string? OwnerNotes,
    string? ExaminationNotes);

public record PetDto(int Id, string Name, string Species, string Breed, DateOnly BirthDate, decimal WeightKg);

public record PetHistoryDto(PetDto Pet, List<AppointmentDto> Appointments, List<VaccinationDto> Vaccinations);

public record ServiceReportDto(string ServiceName, int AppointmentCount, decimal Revenue);

public record ClinicStatsDto(
    int TotalVeterinarians,
    int TotalPets,
    int TotalAppointments,
    int CompletedAppointments,
    decimal TotalRevenue,
    List<ServiceReportDto> Services);

// POST /api/clinic/appointments isteğinin gövdesi
public class CreateAppointmentDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Evcil hayvan seçiniz.")]
    public int PetId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Veteriner hekim seçiniz.")]
    public int VeterinarianId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Hizmet seçiniz.")]
    public int ServiceId { get; set; }

    [Required(ErrorMessage = "Tarih zorunludur.")]
    public DateOnly? Date { get; set; }

    [Required(ErrorMessage = "Saat zorunludur.")]
    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Saat SS:DD biçiminde olmalıdır (örn: 10:30).")]
    public string StartTime { get; set; } = string.Empty;

    [StringLength(400, ErrorMessage = "Not en fazla 400 karakter olabilir.")]
    public string? OwnerNotes { get; set; }
}