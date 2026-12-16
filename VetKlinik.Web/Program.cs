using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Controllers.Api;
using VetKlinik.Web.Data;
using VetKlinik.Web.Mcp;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// SQL Server & EF Core Bağlantısı
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("DefaultConnection bağlantı dizesi bulunamadı.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// ASP.NET Core Identity ve Rol Yapılandırması
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 3;
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

// REST API ve MCP istemcileri çerez yerine token ile giriş yapar
builder.Services.AddAuthentication()
    .AddBearerToken(ApiAuth.Scheme, options =>
    {
        options.BearerTokenExpiration = TimeSpan.FromHours(8);
    });

builder.Services.AddControllersWithViews();

// Ortak servis katmanı (MVC, REST API ve MCP aynı iş kurallarını kullanır)
builder.Services.AddScoped<IAppointmentService, AppointmentService>();
builder.Services.AddScoped<IClinicService, ClinicService>();

// MCP araçları token'daki kullanıcıyı bununla okur
builder.Services.AddHttpContextAccessor();

// MCP Sunucusu ve Klinik Yapay Zekâ Araçları Kaydı
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithTools<ClinicMcpTools>();

var app = builder.Build();

// Veritabanı Migration ve Başlangıç Verileri (Admin + Örnek Kayıtlar)
await DbInitializer.SeedAsync(app.Services);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

// MCP Uç Noktası (http://localhost:5150/mcp) - geçerli token olmadan erişilemez
app.MapMcp("/mcp")
    .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = ApiAuth.Scheme });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();