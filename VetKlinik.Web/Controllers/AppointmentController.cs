using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.Enums;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

[Authorize]
public class AppointmentController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAppointmentService _appointmentService;

    public AppointmentController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IAppointmentService appointmentService)
    {
        _context = context;
        _userManager = userManager;
        _appointmentService = appointmentService;
    }

    // GET: /Appointment
    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId))
            return Challenge();

        var hasPets = await _context.Pets.AnyAsync(p => p.OwnerId == userId);
        ViewBag.HasPets = hasPets;

        var appointments = await _context.Appointments
            .Include(a => a.Pet)
            .Include(a => a.Veterinarian)
                .ThenInclude(v => v!.Clinic)
            .Include(a => a.VetService)
            .Where(a => a.Pet != null && a.Pet.OwnerId == userId)
            .OrderByDescending(a => a.AppointmentDate)
            .ThenByDescending(a => a.StartTime)
            .ToListAsync();

        return View(appointments);
    }

    // GET: /Appointment/Details/5
    public async Task<IActionResult> Details(int id)
    {
        var userId = _userManager.GetUserId(User);

        var appointment = await _context.Appointments
            .Include(a => a.Pet)
            .Include(a => a.Veterinarian)
                .ThenInclude(v => v!.Clinic)
            .Include(a => a.VetService)
            .FirstOrDefaultAsync(a => a.Id == id && a.Pet != null && a.Pet.OwnerId == userId);

        if (appointment == null)
            return NotFound();

        return View(appointment);
    }

    // GET: /Appointment/Create
    public async Task<IActionResult> Create(int? petId)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId))
            return Challenge();

        var userPets = await _context.Pets
            .Where(p => p.OwnerId == userId)
            .OrderBy(p => p.Name)
            .ToListAsync();

        if (!userPets.Any())
        {
            TempData["WarningMessage"] = "Randevu oluşturabilmek için önce en az bir evcil hayvan eklemelisiniz.";
            return RedirectToAction("Create", "Pet");
        }

        var model = new AppointmentCreateViewModel
        {
            PetId = petId ?? userPets.First().Id,
            AppointmentDate = DateTime.Today.AddDays(1)
        };

        await PopulateDropdownsAsync(model, userId);
        return View(model);
    }

    // POST: /Appointment/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AppointmentCreateViewModel model)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId))
            return Challenge();

        if (ModelState.IsValid)
        {
            // Tüm iş kuralları (sahiplik, çalışma saati, çakışma) servis katmanında
            var result = await _appointmentService.CreateAsync(userId, new CreateAppointmentRequest(
                model.PetId,
                model.VeterinarianId,
                model.VetServiceId,
                model.AppointmentDate,
                model.StartTime,
                model.OwnerNotes));

            if (result.Success)
            {
                TempData["SuccessMessage"] = "Randevu talebiniz başarıyla oluşturuldu. Hekim onayı bekleniyor.";
                return RedirectToAction(nameof(Index));
            }

            ModelState.AddModelError(result.Field!, result.Error!);
        }

        await PopulateDropdownsAsync(model, userId);
        return View(model);
    }

    // GET: /Appointment/Edit/5
    public async Task<IActionResult> Edit(int id)
    {
        var appointment = await FindOwnAppointmentAsync(id);
        if (appointment == null)
            return NotFound();

        if (appointment.Status != AppointmentStatus.Pending && appointment.Status != AppointmentStatus.Approved)
        {
            TempData["ErrorMessage"] = "Yalnızca bekleyen veya onaylanmış randevular değiştirilebilir.";
            return RedirectToAction(nameof(Index));
        }

        var model = new AppointmentEditViewModel
        {
            Id = appointment.Id,
            AppointmentDate = appointment.AppointmentDate,
            StartTime = appointment.StartTime,
            OwnerNotes = appointment.OwnerNotes
        };

        FillEditDetails(model, appointment);
        return View(model);
    }

    // POST: /Appointment/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AppointmentEditViewModel model)
    {
        if (id != model.Id)
            return BadRequest();

        var appointment = await FindOwnAppointmentAsync(id);
        if (appointment == null)
            return NotFound();

        if (ModelState.IsValid)
        {
            var result = await _appointmentService.RescheduleAsync(
                _userManager.GetUserId(User)!, id, model.AppointmentDate, model.StartTime, model.OwnerNotes);

            if (result.Success)
            {
                TempData["SuccessMessage"] = "Randevunuz güncellendi. Hekim onayı bekleniyor.";
                return RedirectToAction(nameof(Index));
            }

            ModelState.AddModelError(result.Field!, result.Error!);
        }

        FillEditDetails(model, appointment);
        return View(model);
    }

    // POST: /Appointment/Delete/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = _userManager.GetUserId(User);

        var appointment = await _context.Appointments
            .FirstOrDefaultAsync(a => a.Id == id && a.Pet!.OwnerId == userId);

        if (appointment == null)
            return NotFound();

        // Aktif randevu önce iptal edilmeli, tamamlanan ise muayene geçmişi olduğu için silinmez
        if (appointment.Status != AppointmentStatus.Cancelled && appointment.Status != AppointmentStatus.Rejected)
        {
            TempData["ErrorMessage"] = "Yalnızca iptal edilmiş veya reddedilmiş randevular silinebilir.";
            return RedirectToAction(nameof(Index));
        }

        _context.Appointments.Remove(appointment);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Randevu kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /Appointment/Cancel/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var userId = _userManager.GetUserId(User);

        var appointment = await _context.Appointments
            .Include(a => a.Pet)
            .FirstOrDefaultAsync(a => a.Id == id && a.Pet != null && a.Pet.OwnerId == userId);

        if (appointment == null)
            return NotFound();

        if (appointment.Status != AppointmentStatus.Pending && appointment.Status != AppointmentStatus.Approved)
        {
            TempData["ErrorMessage"] = "Yalnızca bekleyen veya onaylanmış randevular iptal edilebilir.";
            return RedirectToAction(nameof(Index));
        }

        appointment.Status = AppointmentStatus.Cancelled;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Randevunuz iptal edildi.";
        return RedirectToAction(nameof(Index));
    }

    // AJAX: Seçilen veterinerin verdiği hizmetleri döner
    [HttpGet]
    public async Task<IActionResult> GetServicesByVeterinarian(int veterinarianId)
    {
        var services = await _context.VeterinarianServices
            .Where(vs => vs.VeterinarianId == veterinarianId && vs.VetService != null)
            .Select(vs => new
            {
                id = vs.VetService!.Id,
                name = vs.VetService.Name,
                durationMinutes = vs.VetService.DurationMinutes,
                price = vs.VetService.Price
            })
            .OrderBy(s => s.name)
            .ToListAsync();

        return Json(services);
    }

    // AJAX: Seçilen veteriner, hizmet ve tarih için müsait saat dilimlerini döner
    [HttpGet]
    public async Task<IActionResult> GetAvailableSlots(int veterinarianId, int vetServiceId, DateTime date, int? excludeId = null)
    {
        var slots = await _appointmentService.GetAvailableSlotsAsync(veterinarianId, vetServiceId, date, excludeId);

        return Json(slots.Select(slot => new
        {
            value = slot.Start.ToString(@"hh\:mm\:ss"),
            text = $"{slot.Start:hh\\:mm} - {slot.End:hh\\:mm}"
        }));
    }

    private async Task<Appointment?> FindOwnAppointmentAsync(int id)
    {
        var userId = _userManager.GetUserId(User);

        return await _context.Appointments
            .AsNoTracking()
            .Include(a => a.Pet)
            .Include(a => a.Veterinarian)
            .Include(a => a.VetService)
            .FirstOrDefaultAsync(a => a.Id == id && a.Pet!.OwnerId == userId);
    }

    private static void FillEditDetails(AppointmentEditViewModel model, Appointment appointment)
    {
        model.VeterinarianId = appointment.VeterinarianId;
        model.VetServiceId = appointment.VetServiceId;
        model.PetName = appointment.Pet?.Name;
        model.VeterinarianName = appointment.Veterinarian?.FullName;
        model.ServiceName = appointment.VetService?.Name;
    }

    private async Task PopulateDropdownsAsync(AppointmentCreateViewModel model, string userId)
    {
        model.Pets = await _context.Pets
            .Where(p => p.OwnerId == userId)
            .OrderBy(p => p.Name)
            .Select(p => new SelectListItem
            {
                Value = p.Id.ToString(),
                Text = $"{p.Name} ({p.Species} - {p.Breed})"
            })
            .ToListAsync();

        model.Veterinarians = await _context.Veterinarians
            .Include(v => v.Clinic)
            .OrderBy(v => v.FullName)
            .Select(v => new SelectListItem
            {
                Value = v.Id.ToString(),
                Text = $"{v.FullName} — {v.Specialization} ({v.Clinic!.Name})"
            })
            .ToListAsync();
    }
}