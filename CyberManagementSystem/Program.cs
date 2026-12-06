using System.Diagnostics;
using System.Globalization;
using CyberManagementSystem.Data;
using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using CyberManagementSystem.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---------- Data layer ----------
// SQLite file "cyber.db" next to the app (see README for why not LocalDB).
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=cyber.db",
        // Several Include() calls: load them as separate small queries (faster, no warnings).
        sql => sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));

// ---------- Services layer ----------
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IAuditService>(_ => new FileAuditService(Path.Combine(builder.Environment.ContentRootPath, "logs")));
builder.Services.AddSingleton<BillingService>();
builder.Services.AddSingleton<ExportService>();
builder.Services.AddSingleton<RequestQueueService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<DeviceService>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<PosService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<PricingService>();
builder.Services.AddScoped<ReportService>();

// ---------- Security: cookie login + role policies (FR-01, FR-02) ----------
builder.Services.AddAuthentication("Cookies").AddCookie("Cookies", o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/AccessDenied";
    o.ExpireTimeSpan = TimeSpan.FromHours(12);
    o.Cookie.HttpOnly = true;
    o.Cookie.Name = "cyber.auth";
});
builder.Services.AddAuthorization(o =>
{
    // The role -> area rule lives in AccessControl so it can be unit-tested.
    o.AddPolicy(AccessControl.AdminPolicy, p => p.RequireAssertion(c => HasAccess(c.User, Area.Admin)));
    o.AddPolicy(AccessControl.StaffPolicy, p => p.RequireAssertion(c => HasAccess(c.User, Area.Staff)));
    o.AddPolicy(AccessControl.CustomerPolicy, p => p.RequireAssertion(c => HasAccess(c.User, Area.Customer)));
    o.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
});

builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

var app = builder.Build();

// Use "." as decimal separator everywhere (prices, minutes) whatever the PC language is.
var culture = new CultureInfo("en-US");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

// ---------- Create / update the database and seed it ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();      // same as "dotnet ef database update"
    DbSeeder.Seed(db);
}

if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Account/Error");
app.UseStaticFiles();

// NFR Performance: log every request slower than 1 second.
app.Use(async (ctx, next) =>
{
    var sw = Stopwatch.StartNew();
    await next();
    if (sw.ElapsedMilliseconds > 1000)
        app.Logger.LogWarning("SLOW request {Path} took {Ms} ms", ctx.Request.Path, sw.ElapsedMilliseconds);
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Account}/{action=Index}/{id?}");
app.Run();

static bool HasAccess(System.Security.Claims.ClaimsPrincipal user, Area area) =>
    Enum.TryParse<UserRole>(user.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value, out var role)
    && AccessControl.IsAllowed(role, area);

public partial class Program { }
