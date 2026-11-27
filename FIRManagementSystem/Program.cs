// FIR Management System — Program.cs
// ASP.NET Core MVC (.NET 8) + EF Core + Cookie Auth + Session (OTP flow)
//
// DATABASE: InMemory is the default (Database:UseSqlServer = false).
// Set "Database": { "UseSqlServer": true } in appsettings.json to use
// SQL Server with ConnectionStrings:Default instead — no code change needed.
// The VM has no SQL Server, so InMemory is the only verified path here.
using FIRManagementSystem.Models;
using FIRManagementSystem.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// QuestPDF — free community licence for this project
QuestPDF.Settings.License = LicenseType.Community;

// MVC + Razor views
builder.Services.AddControllersWithViews();

// EF Core — provider switch (InMemory default, SQL Server optional)
builder.Services.AddDbContext<ApplicationDbContext>(opt =>
{
    bool useSqlServer = builder.Configuration.GetValue<bool>("Database:UseSqlServer");
    if (useSqlServer)
    {
        opt.UseSqlServer(builder.Configuration.GetConnectionString("Default"));
    }
    else
    {
        opt.UseInMemoryDatabase("FIRManagementDB");
    }
});

// Cookie authentication (login cookie, remembered for 30 days)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(opt =>
    {
        opt.LoginPath = "/Account/Login";
        opt.AccessDeniedPath = "/Account/Login";
        opt.ExpireTimeSpan = TimeSpan.FromDays(30);
        opt.SlidingExpiration = true;
        opt.Cookie.Name = "FIRAuth";
    });

// Session — OTP pending state (remember the email between register / reset)
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(opt =>
{
    opt.IdleTimeout = TimeSpan.FromMinutes(15);
    opt.Cookie.HttpOnly = true;
    opt.Cookie.IsEssential = true;
});

// App services
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<OtpService>();
builder.Services.AddScoped<FirNumberService>();
builder.Services.AddScoped<ComplaintNumberService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<EvidenceService>();

var app = builder.Build();

// Seed the essential data (admin + 3 Rajkot stations + 10 crime categories)
// into the database. No demo users, no sample FIRs, no sample complaints —
// citizens register themselves, officers are created by the admin, and
// FIRs come only from reviewed complaints.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Database.EnsureCreated();
    if (!db.Users.Any(u => u.Email == "admin@fir.local"))
    {
        db.Users.Add(new User
        {
            Name = "Administrator",
            Email = "admin@fir.local",
            Phone = "9999999999",
            // Admin@123 — PBKDF2-HMAC-SHA256, 100,000 iterations (same hash as the SQL seed)
            PasswordHash = "5a94b419da70d44b4d31c7b3c1b4a27e512e67e62ee0dbb907d0cedb4e0baeac",
            Salt = "796affd58b595d32b984682e95a4e8a2",
            Role = "admin",
            CreatedAt = DateTime.UtcNow
        });
    }
    if (!db.PoliceStations.Any())
    {
        db.PoliceStations.AddRange(
            new PoliceStation { Name = "Central Police Station", Area = "Kalawad Road", City = "Rajkot", Phone = "0281-2000001", CreatedAt = DateTime.UtcNow },
            new PoliceStation { Name = "North Police Station", Area = "University Road", City = "Rajkot", Phone = "0281-2000002", CreatedAt = DateTime.UtcNow },
            new PoliceStation { Name = "South Police Station", Area = "Gondal Road", City = "Rajkot", Phone = "0281-2000003", CreatedAt = DateTime.UtcNow });
    }
    if (!db.CrimeCategories.Any())
    {
        string[] categories =
        {
            "Theft", "Robbery", "Assault", "Fraud", "Cyber Crime",
            "Harassment", "Burglary", "Vehicle Theft", "Missing Person", "Other"
        };
        foreach (var name in categories)
            db.CrimeCategories.Add(new CrimeCategory { Name = name, Description = "", CreatedAt = DateTime.UtcNow });
    }
    db.SaveChanges();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Vercel deploy only: Vercel terminates TLS and proxies with X-Forwarded-*
// headers. Without this, UseHttpsRedirection can redirect in a loop.
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
