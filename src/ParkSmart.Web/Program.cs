using Azure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement;
using ParkSmart.Web.Data;
using ParkSmart.Web.Events;
using ParkSmart.Web.Models;
using ParkSmart.Web.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// M3: Load secrets/keys from Azure Key Vault when KeyVault:VaultUri is configured.
var keyVaultUri = builder.Configuration["KeyVault:VaultUri"];
if (!string.IsNullOrWhiteSpace(keyVaultUri) && Uri.TryCreate(keyVaultUri, UriKind.Absolute, out var parsedVaultUri))
{
    builder.Configuration.AddAzureKeyVault(parsedVaultUri, new DefaultAzureCredential());
}

var dbProvider = builder.Configuration["DatabaseProvider"] ?? "Sqlite";
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=parksmart_dev.db";

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    if (string.Equals(dbProvider, "SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure());
    }
    else
    {
        options.UseSqlite(connectionString);
    }
});

// M2: Redis distributed cache for free-slot counts with in-memory fallback when Redis is unconfigured.
var redisConnection = builder.Configuration["Redis:ConnectionString"];
if (!string.IsNullOrWhiteSpace(redisConnection))
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = redisConnection;
        options.InstanceName = builder.Configuration["Redis:InstanceName"] ?? "ParkSmart_";
    });
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

// M3: Feature flags (e.g., MonthlyPasses).
builder.Services.AddFeatureManagement();

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequiredLength = 8;
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedAccount = false;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ILotService, LotService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IBillingService, BillingService>();
builder.Services.AddScoped<IVehicleEventHandler>(sp => sp.GetRequiredService<IBillingService>());
builder.Services.AddScoped<IVehicleEventPublisher, VehicleEventPublisher>();
builder.Services.AddScoped<IEntryExitService, EntryExitService>();
builder.Services.AddScoped<IAgentBookingService, AgentBookingService>();

builder.Services.AddControllersWithViews();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

var app = builder.Build();

if (!builder.Configuration.GetValue<bool>("SkipDbSeed"))
{
    await DbSeeder.SeedAsync(app.Services, app.Configuration, app.Environment);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}");
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapHealthChecks("/health");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

public partial class Program { }
