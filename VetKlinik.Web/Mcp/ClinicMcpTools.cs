using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using ModelContextProtocol.Server;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Mcp;

// Araçlar veritabanına doğrudan erişmez; MVC ve REST API ile aynı servisleri çağırır
[McpServerToolType]
public class ClinicMcpTools
{
    // Türkçe karakterler \u0131 gibi kodlara dönüşmesin
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly IClinicService _clinicService;
    private readonly IAppointmentService _appointmentService;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public ClinicMcpTools(
        IClinicService clinicService,
        IAppointmentService appointmentService,
        IHttpContextAccessor httpContextAccessor)
    {
        _clinicService = clinicService;
        _appointmentService = appointmentService;
        _httpContextAccessor = httpContextAccessor;
    }

    // Kullanıcı parametreden değil token'dan okunur; istemci başkası adına işlem yapamaz
    private string CurrentUserId =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("Giriş yapmış kullanıcı bulunamadı.");

    [McpServerTool(Name = "hekimleri_listele", ReadOnly = true)]
    [Description("Veteriner hekimleri; uzmanlık, çalışma saatleri ve verdikleri hizmetlerle (id, süre, ücret) listeler.")]
    public async Task<string> ListVeterinarians(
        [Description("İsteğe bağlı uzmanlık filtresi (örn: Cerrahi)")] string? uzmanlik = null)
    {
        var vets = await _clinicService.GetVeterinariansAsync(uzmanlik);
        return vets.Count == 0 ? "Bu ölçüte uyan hekim bulunamadı." : ToJson(vets);
    }

    [McpServerTool(Name = "uygun_saatler", ReadOnly = true)]
    [Description("Seçilen hizmet için verilen tarihte boş olan hekimleri ve saatleri listeler.")]
    public async Task<string> GetAvailableSlots(
        [Description("Hizmet id'si (hekimleri_listele aracından alınır)")] int hizmetId,
        [Description("Tarih, YYYY-AA-GG biçiminde (örn: 2026-12-21)")] string tarih)
    {
        if (!TryParseDate(tarih, out var date))
            return "Geçersiz tarih. YYYY-AA-GG biçiminde yazınız.";

        if (!await _clinicService.ServiceExistsAsync(hizmetId))
            return $"{hizmetId} numaralı hizmet bulunamadı.";

        var vets = await _clinicService.GetAvailableVeterinariansAsync(hizmetId, date);
        return vets.Count == 0 ? $"{tarih} tarihinde bu hizmet için boş saat yok." : ToJson(vets);
    }

    [McpServerTool(Name = "asi_takvimi", ReadOnly = true)]
    [Description("Giriş yapan kullanıcının evcil hayvanının geçmiş ve yaklaşan aşılarını getirir.")]
    public async Task<string> GetVaccinationSchedule(
        [Description("Evcil hayvanın adı (örn: Boncuk)")] string hayvanAdi)
    {
        var (pet, error) = await FindPetAsync(hayvanAdi);
        if (pet == null)
            return error;

        var records = await _clinicService.GetVaccinationsAsync(pet.Id);
        return records.Count == 0 ? $"{pet.Name} için aşı kaydı yok." : ToJson(records);
    }

    [McpServerTool(Name = "muayene_gecmisi", ReadOnly = true)]
    [Description("Giriş yapan kullanıcının evcil hayvanının randevularını ve hekim muayene notlarını getirir.")]
    public async Task<string> GetExaminationHistory(
        [Description("Evcil hayvanın adı")] string hayvanAdi)
    {
        var (pet, error) = await FindPetAsync(hayvanAdi);
        if (pet == null)
            return error;

        var appointments = await _clinicService.GetAppointmentsAsync(pet.Id);
        return appointments.Count == 0 ? $"{pet.Name} için randevu kaydı yok." : ToJson(appointments);
    }

    [McpServerTool(Name = "randevu_olustur", ReadOnly = false, Destructive = false)]
    [Description("Giriş yapan kullanıcının hayvanı için 'Bekliyor' durumunda randevu oluşturur. Saat uygun değilse nedenini açıklar.")]
    public async Task<string> CreateAppointment(
        [Description("Evcil hayvanın adı")] string hayvanAdi,
        [Description("Hekim id'si")] int hekimId,
        [Description("Hizmet id'si")] int hizmetId,
        [Description("Tarih, YYYY-AA-GG biçiminde")] string tarih,
        [Description("Başlangıç saati, SS:DD biçiminde (örn: 10:30)")] string saat,
        [Description("Hekime iletilecek isteğe bağlı not")] string? aciklama = null)
    {
        if (!TryParseDate(tarih, out var date))
            return "Geçersiz tarih. YYYY-AA-GG biçiminde yazınız.";

        if (!TimeSpan.TryParseExact(saat, @"hh\:mm", CultureInfo.InvariantCulture, out var time))
            return "Geçersiz saat. SS:DD biçiminde yazınız (örn: 10:30).";

        var (pet, error) = await FindPetAsync(hayvanAdi);
        if (pet == null)
            return error;

        // Site üzerinden alınan randevuyla aynı metot, aynı kurallar
        var result = await _appointmentService.CreateAsync(
            CurrentUserId,
            new CreateAppointmentRequest(pet.Id, hekimId, hizmetId, date, time, aciklama));

        if (!result.Success)
            return $"Randevu oluşturulamadı: {result.Error}";

        var appointment = await _clinicService.GetAppointmentAsync(result.Appointment!.Id);
        return "Randevu oluşturuldu, onay bekliyor.\n" + ToJson(appointment);
    }

    private async Task<(Pet? Pet, string Error)> FindPetAsync(string petName)
    {
        if (string.IsNullOrWhiteSpace(petName))
            return (null, "Evcil hayvanın adını yazınız.");

        var pets = await _clinicService.FindPetsAsync(CurrentUserId, petName);

        return pets.Count switch
        {
            0 => (null, $"Size kayıtlı '{petName}' adlı bir evcil hayvan bulunamadı."),
            1 => (pets[0], string.Empty),
            _ => (null, $"'{petName}' adında birden fazla evcil hayvanınız var. Lütfen siteden işlem yapınız.")
        };
    }

    private static bool TryParseDate(string value, out DateTime date) =>
        DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static string ToJson(object? value) => JsonSerializer.Serialize(value, JsonOptions);
}