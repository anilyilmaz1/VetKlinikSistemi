using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models;

namespace VetKlinik.Web.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _context;

    public HomeController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var clinic = await _context.Clinics
            .Include(c => c.Services)
            .Include(c => c.Veterinarians)
                .ThenInclude(v => v.VeterinarianServices)
                    .ThenInclude(vs => vs.VetService)
            .FirstOrDefaultAsync();

        // Eğer klinik kaydı yoksa yine de hizmet ve hekimleri doğrudan çek
        ViewBag.Services = clinic?.Services.OrderBy(s => s.Price).ToList()
            ?? await _context.VetServices.OrderBy(s => s.Price).ToListAsync();

        ViewBag.Veterinarians = clinic?.Veterinarians.OrderBy(v => v.FullName).ToList()
            ?? await _context.Veterinarians
                .Include(v => v.VeterinarianServices)
                    .ThenInclude(vs => vs.VetService)
                .OrderBy(v => v.FullName)
                .ToListAsync();

        return View(clinic);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}