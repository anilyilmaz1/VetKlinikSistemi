using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Web.Models.ViewModels;

public class AppointmentEditViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Randevu tarihi zorunludur.")]
    [DataType(DataType.Date)]
    [Display(Name = "Yeni Tarih")]
    public DateTime AppointmentDate { get; set; }

    [Required(ErrorMessage = "Lütfen müsait bir saat dilimi seçiniz.")]
    [Display(Name = "Yeni Saat")]
    public TimeSpan StartTime { get; set; }

    [StringLength(400, ErrorMessage = "Not en fazla 400 karakter olabilir.")]
    [Display(Name = "Hekime Not (Opsiyonel)")]
    public string? OwnerNotes { get; set; }

    // Yalnızca ekranda gösterilir, formdan alınmaz
    public int VeterinarianId { get; set; }
    public int VetServiceId { get; set; }
    public string? PetName { get; set; }
    public string? VeterinarianName { get; set; }
    public string? ServiceName { get; set; }
}