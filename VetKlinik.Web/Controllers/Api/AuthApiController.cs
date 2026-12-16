using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Controllers.Api;

// REST API ve MCP'nin ortak kullandığı token şemasının adı
public static class ApiAuth
{
    public const string Scheme = "ApiBearer";
}

public class TokenRequest
{
    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta giriniz.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre zorunludur.")]
    public string Password { get; set; } = string.Empty;
}

[ApiController]
[Route("api/auth")]
public class AuthApiController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public AuthApiController(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager)
    {
        _userManager = userManager;
        _signInManager = signInManager;
    }

    // POST: /api/auth/token
    [HttpPost("token")]
    public async Task<IActionResult> CreateToken(TokenRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);

        // Hangi bilginin yanlış olduğu söylenmez (kayıtlı e-postalar tahmin edilemesin)
        if (user == null || !await _userManager.CheckPasswordAsync(user, request.Password))
            return Unauthorized(new { message = "E-posta adresi veya şifre hatalı." });

        // Kullanıcının kimliğini ve rollerini içeren token üretilip JSON olarak döner
        var principal = await _signInManager.CreateUserPrincipalAsync(user);
        return SignIn(principal, ApiAuth.Scheme);
    }
}