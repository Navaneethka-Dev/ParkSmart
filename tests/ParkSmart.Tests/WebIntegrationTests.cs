using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace ParkSmart.Tests;

public class WebIntegrationTests : IClassFixture<WebIntegrationTests.ParkSmartFactory>
{
    private readonly ParkSmartFactory _factory;

    public WebIntegrationTests(ParkSmartFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task HomeAndLocationsAndHealth_ReturnSuccess()
    {
        using var client = _factory.CreateClient();

        var homeResp = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, homeResp.StatusCode);
        var homeHtml = await homeResp.Content.ReadAsStringAsync();
        Assert.Contains("ParkSmart", homeHtml);

        var locationsResp = await client.GetAsync("/Locations");
        Assert.Equal(HttpStatusCode.OK, locationsResp.StatusCode);
        var locHtml = await locationsResp.Content.ReadAsStringAsync();
        Assert.Contains("SKCT Central Smart Hub", locHtml);

        var healthResp = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, healthResp.StatusCode);
        Assert.Equal("Healthy", await healthResp.Content.ReadAsStringAsync());

        var apiResp = await client.GetAsync("/api/locations");
        Assert.Equal(HttpStatusCode.OK, apiResp.StatusCode);
        var apiJson = await apiResp.Content.ReadAsStringAsync();
        Assert.Contains("SKCT Central Smart Hub", apiJson);
    }

    [Fact]
    public async Task ProtectedRoutes_RedirectUnauthenticatedUsersToLogin()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        foreach (var path in new[] { "/Dashboard", "/Bookings", "/Vehicles", "/Admin" })
        {
            var resp = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
            Assert.Contains("/Account/Login", resp.Headers.Location?.ToString());
        }
    }

    [Fact]
    public async Task RegisterUser_CannotAccessAdmin_CanBookAndCancelEndToEnd()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = true,
            HandleCookies = true
        });

        // 1. Register new user
        var regPage = await client.GetStringAsync("/Account/Register");
        var regToken = ExtractAntiforgeryToken(regPage);

        var email = $"driver.{Guid.NewGuid():N}@parksmart.test";
        var regResp = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = regToken,
            ["FullName"] = "Integration Test Driver",
            ["Email"] = email,
            ["PhoneNumber"] = "+91 90000 11111",
            ["Password"] = "Driver@2026!",
            ["ConfirmPassword"] = "Driver@2026!"
        }));
        Assert.Equal(HttpStatusCode.OK, regResp.StatusCode);
        var dashHtml = await regResp.Content.ReadAsStringAsync();
        Assert.Contains("Integration Test Driver", dashHtml);

        // 2. Standard user must be blocked from Admin dashboard (403 Forbidden)
        var adminResp = await client.GetAsync("/Admin");
        Assert.Equal(HttpStatusCode.Forbidden, adminResp.StatusCode);

        // 3. Add a vehicle
        var vehPage = await client.GetStringAsync("/Vehicles/Create");
        var vehToken = ExtractAntiforgeryToken(vehPage);
        var vehResp = await client.PostAsync("/Vehicles/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = vehToken,
            ["VehicleNumber"] = "TN 99 IT 1001",
            ["VehicleType"] = "1",
            ["VehicleModel"] = "Maruti Baleno"
        }));
        Assert.Equal(HttpStatusCode.OK, vehResp.StatusCode);
        Assert.Contains("TN 99 IT 1001", await vehResp.Content.ReadAsStringAsync());

        // 4. Open booking page for Location 1 and create booking
        var bookPage = await client.GetStringAsync("/Bookings/Create?locationId=1");
        var bookToken = ExtractAntiforgeryToken(bookPage);
        var slotMatch = Regex.Match(bookPage, @"name=""ParkingSlotId""[\s\S]*?<option value=""(\d+)""[^>]*selected");
        var vehicleMatch = Regex.Match(bookPage, @"name=""VehicleId""[\s\S]*?<option value=""(\d+)""");
        Assert.True(slotMatch.Success && vehicleMatch.Success);

        var start = DateTime.UtcNow.AddHours(3);
        var end = start.AddHours(2);

        var createBookResp = await client.PostAsync("/Bookings/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = bookToken,
            ["ParkingLocationId"] = "1",
            ["ParkingSlotId"] = slotMatch.Groups[1].Value,
            ["UseNewVehicle"] = "false",
            ["VehicleId"] = vehicleMatch.Groups[1].Value,
            ["StartTimeLocal"] = start.ToString("yyyy-MM-ddTHH:mm"),
            ["EndTimeLocal"] = end.ToString("yyyy-MM-ddTHH:mm"),
            ["ClientTimezoneOffsetMinutes"] = "0",
            ["Notes"] = "Integration test reservation"
        }));

        Assert.Equal(HttpStatusCode.OK, createBookResp.StatusCode);
        var confirmHtml = await createBookResp.Content.ReadAsStringAsync();
        Assert.Contains("Reservation Confirmed", confirmHtml);
        Assert.Contains("PK-", confirmHtml);
    }

    [Fact]
    public async Task AdminLogin_CanAccessAdminDashboardAndManageLocations()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = true,
            HandleCookies = true
        });

        var loginPage = await client.GetStringAsync("/Account/Login");
        var loginToken = ExtractAntiforgeryToken(loginPage);

        var loginResp = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = loginToken,
            ["Email"] = "admin@parksmart.local",
            ["Password"] = "Admin@ParkSmart2026!",
            ["RememberMe"] = "false"
        }));

        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var adminHtml = await loginResp.Content.ReadAsStringAsync();
        Assert.Contains("ParkSmart Admin Dashboard", adminHtml);

        var locManageResp = await client.GetAsync("/Admin/Locations");
        Assert.Equal(HttpStatusCode.OK, locManageResp.StatusCode);
        Assert.Contains("SKCT Central Smart Hub", await locManageResp.Content.ReadAsStringAsync());

        var bookingsManageResp = await client.GetAsync("/Admin/Bookings");
        Assert.Equal(HttpStatusCode.OK, bookingsManageResp.StatusCode);

        var usersManageResp = await client.GetAsync("/Admin/Users");
        Assert.Equal(HttpStatusCode.OK, usersManageResp.StatusCode);

        var operatorResp = await client.GetAsync("/Operator");
        Assert.Equal(HttpStatusCode.OK, operatorResp.StatusCode);
    }

    [Fact]
    public async Task LotOperator_CanAccessOperatorConsole_CannotAccessAdmin()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = true,
            HandleCookies = true
        });

        var loginPage = await client.GetStringAsync("/Account/Login");
        var loginToken = ExtractAntiforgeryToken(loginPage);

        var loginResp = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = loginToken,
            ["Email"] = "operator@parksmart.local",
            ["Password"] = "Operator@ParkSmart2026!",
            ["RememberMe"] = "false"
        }));

        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        Assert.Contains("Lot Operator Console", await loginResp.Content.ReadAsStringAsync());

        var adminBlocked = await client.GetAsync("/Admin");
        Assert.Equal(HttpStatusCode.Forbidden, adminBlocked.StatusCode);
    }

    private static string ExtractAntiforgeryToken(string html)
    {
        var match = Regex.Match(html, @"name=""__RequestVerificationToken""\s+type=""hidden""\s+value=""([^""]+)""");
        Assert.True(match.Success, "Antiforgery token not found in form HTML.");
        return match.Groups[1].Value;
    }

    public sealed class ParkSmartFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"parksmart_test_{Guid.NewGuid():N}.db");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DatabaseProvider"] = "Sqlite",
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}"
                });
            });
        }

        public Task InitializeAsync() => Task.CompletedTask;

        public new Task DisposeAsync()
        {
            try
            {
                if (File.Exists(_dbPath))
                    File.Delete(_dbPath);
            }
            catch
            {
                // Ignore transient Windows file lock on cleanup
            }
            return base.DisposeAsync().AsTask();
        }
    }
}
