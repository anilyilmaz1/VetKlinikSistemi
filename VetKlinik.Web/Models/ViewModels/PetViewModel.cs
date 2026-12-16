using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Web.Models.ViewModels;

public class PetViewModel : IValidatableObject
{
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];
    private const long MaxPhotoSize = 2 * 1024 * 1024; // 2 MB

    public int Id { get; set; }

    [Required(ErrorMessage = "Evcil hayvan adı zorunludur.")]
    [StringLength(60)]
    [Display(Name = "Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür bilgisi zorunludur.")]
    [StringLength(40)]
    [Display(Name = "Tür")]
    public string Species { get; set; } = string.Empty;

    [Required(ErrorMessage = "Irk bilgisi zorunludur.")]
    [StringLength(60)]
    [Display(Name = "Irk")]
    public string Breed { get; set; } = string.Empty;

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [DataType(DataType.Date)]
    [Display(Name = "Doğum Tarihi")]
    public DateTime BirthDate { get; set; } = DateTime.Today;

    [Required(ErrorMessage = "Kilo bilgisi zorunludur.")]
    [Range(0.001, 200, ErrorMessage = "Kilo 0.001 ile 200 kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public decimal WeightKg { get; set; }

    public string? ExistingPhotoUrl { get; set; }

    [Display(Name = "Evcil Hayvan Fotoğrafı (İsteğe Bağlı)")]
    public IFormFile? PhotoFile { get; set; }

    // Sunucu tarafı kontrol: hem ekleme hem düzenleme formunda otomatik çalışır
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BirthDate.Date > DateTime.Today)
            yield return new ValidationResult("Doğum tarihi ileri bir tarih olamaz.", [nameof(BirthDate)]);

        if (PhotoFile == null)
            yield break;

        var extension = Path.GetExtension(PhotoFile.FileName).ToLowerInvariant();

        if (!AllowedExtensions.Contains(extension))
            yield return new ValidationResult("Yalnızca .jpg, .png veya .webp yükleyebilirsiniz.", [nameof(PhotoFile)]);

        if (PhotoFile.Length > MaxPhotoSize)
            yield return new ValidationResult("Fotoğraf en fazla 2 MB olabilir.", [nameof(PhotoFile)]);
    }
}