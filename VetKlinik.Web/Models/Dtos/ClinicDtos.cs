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