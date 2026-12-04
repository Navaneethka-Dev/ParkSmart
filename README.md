# ParkSmart — Smart Parking Slot Booking and Management System

**Domain:** Travel & Transport  
**Student:** K. A. Navaneethraj (`Navaneethka-Dev`)  
**Department:** Information Technology  
**Institution:** Sri Krishna College of Technology (SKCT)  
**Technology Stack:** C#, ASP.NET Core MVC (.NET 10), ASP.NET Core Web API, Entity Framework Core, ASP.NET Core Identity, Bootstrap 5, SQLite / SQL Server  

---

## Project Overview
**ParkSmart** is a full-stack parking slot reservation and management platform built on **.NET 10**. It lets drivers search parking hubs, inspect color-coded slot availability grids for a target time window, manage vehicles, book slots with server-side overlap protection, and manage reservations from a personal dashboard. Administrators get a dedicated role-protected portal to manage locations, individual slot statuses (`Available`, `Occupied`, `Maintenance`), bookings, user accounts, and revenue analytics.

> **Note:** The original `SampleApp/` starter from `github/dotnet-codespaces` is preserved intact alongside the main `ParkSmart.slnx` solution (`src/ParkSmart.Web` and `tests/ParkSmart.Tests`).

---

## Problem Statement & Objectives
- **Eliminate blind parking searches:** Show real-time bay availability grouped by floor/zone before drivers arrive.
- **Prevent double bookings:** Validate time-window overlaps inside database transactions (`Serializable` on SQL Server / serialized lock + transaction on SQLite).
- **Automate transparent pricing:** Calculate fees in 30-minute increments with a 1-hour minimum prior to confirmation.
- **Centralize operations:** Provide administrators with real-time slot maintenance controls, booking lifecycle management, and revenue summaries.

---

## Key Features
- **Home Landing Page:** Hero search bar, live hub/slot KPIs, featured locations, how-it-works walkthrough, features, benefits, and contact section.
- **Authentication & Role-Based Security:** ASP.NET Core Identity (`Admin` & `User` roles), PBKDF2 password hashing, lockout protection, anti-forgery CSRF validation, and profile/password management.
- **Location Discovery & Filtering:** Search by hub name, address, or amenities (`EV Chargers`, `CCTV`, `Covered Roof`, `Valet`), and filter by `ParkingType` or max hourly price.
- **Visual Parking Slot Map:** Interactive color-coded layout (`Green = Available`, `Red = Occupied/Reserved`, `Yellow = Maintenance`) with time-window refresh.
- **Booking Engine:** Step-by-step slot booking, inline or saved vehicle selection, live fee estimator (`/api/bookings/estimate`), unique `PK-YYYYMMDD-XXXXXX` booking references, confirmation receipt, and cancellation.
- **Vehicle Garage:** Add, edit, and delete vehicles with normalized registration numbers.
- **User & Admin Dashboards:** Driver stats & history (`/Dashboard`), plus Admin KPIs, revenue bars, Location/Slot CRUD, Booking status updates, and User lock/unlock (`/Admin`).
- **REST API & Health Checks:** `/api/locations`, `/api/locations/{id}/slots`, `/api/bookings/estimate`, `/health`, and `/scalar` (Development OpenAPI explorer).

---

## Architecture & Database Design
```text
ParkSmart/
├── src/ParkSmart.Web/          # ASP.NET Core MVC & Web API (.NET 10)
│   ├── Controllers/            # Home, Account, Locations, Bookings, Vehicles, Dashboard, Admin, Api
│   ├── Data/                   # ApplicationDbContext, DbSeeder, EF Core Migrations
│   ├── Models/                 # ApplicationUser, ParkingLocation, ParkingSlot, Vehicle, Booking
│   ├── Services/               # IBookingService, BookingService (pricing & transactional booking)
│   ├── ViewModels/             # Strongly typed MVC ViewModels
│   └── Views/                  # Responsive Bootstrap 5 Razor Views
├── tests/ParkSmart.Tests/      # xUnit unit & WebApplicationFactory integration tests
├── Documentation/              # Full academic project documentation, ER/DFD/UseCase diagrams & deployment guide
├── screenshots/                # Application screenshots directory
├── SampleApp/                  # Preserved official GitHub .NET Codespaces starter template
└── ParkSmart.slnx              # ParkSmart solution file
```

See [Documentation/ParkSmart-Documentation.md](Documentation/ParkSmart-Documentation.md) for the complete **ER diagram, System Architecture diagram, Use Case diagram, Data Flow diagram, and Test Cases**.

---

## Installation & Running Locally (or in GitHub Codespaces)

### Prerequisites
- [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (pre-installed in the GitHub Codespace Dev Container)
- Git

### Setup & Run
1. **Clone the repository:**
   ```bash
   git clone https://github.com/Navaneethka-Dev/ParkSmart.git
   cd ParkSmart
   ```
2. **Restore & Build:**
   ```bash
   dotnet restore ParkSmart.slnx
   dotnet build ParkSmart.slnx --no-restore
   ```
3. **Run Automated Tests:**
   ```bash
   dotnet test ParkSmart.slnx --no-build
   ```
4. **Apply Database Migrations (optional — startup also runs `MigrateAsync` & development seeding automatically):**
   ```bash
   dotnet ef database update --project src/ParkSmart.Web --startup-project src/ParkSmart.Web
   ```
5. **Run the Application:**
   ```bash
   dotnet run --project src/ParkSmart.Web/ParkSmart.Web.csproj
   ```
   Open the printed URL (e.g. `http://localhost:5000` or the forwarded Codespaces port) in your browser.
   - Health endpoint: `/health`
   - OpenAPI / Scalar UI (Development): `/scalar`

---

## Configuration & Database Providers
- **Development (default):** Uses SQLite (`Data Source=parksmart_dev.db` in `appsettings.Development.json`).
- **SQL Server / Production:** Set `DatabaseProvider=SqlServer` and `ConnectionStrings__DefaultConnection` via environment variables. See [Documentation/DEPLOYMENT.md](Documentation/DEPLOYMENT.md).

---

## Demo Credentials (Development Only)
Seeded automatically only when `ASPNETCORE_ENVIRONMENT=Development` via `appsettings.Development.json`:
- **Administrator:** `admin@parksmart.local` / `Admin@ParkSmart2026!`
- **Standard Driver:** `navaneeth@parksmart.local` / `User@ParkSmart2026!`

*(Production deployments do not seed demo credentials unless explicitly supplied via environment variables.)*

---

## Future Enhancements
- Scannable QR entry/exit passes and ANPR barrier integration
- Online payment gateway checkout & PDF tax receipts
- SignalR live slot occupancy push updates

---

## M1–M4 Architecture Extensions
- **Roles (`DbSeeder`):** `Admin` (`admin@parksmart.local`), `LotOperator` (`operator@parksmart.local`), `User` (`navaneeth@parksmart.local`).
- **Gate Operations (`/Operator`):** Check-in confirmed bookings, log gate exit (`VehicleExitedEvent`), generate `Payment` invoices (`dbo.sp_CalculateAndCreateBill` on SQL Server or C# fallback on SQLite), and settle bills.
- **Redis Free-Slot Caching:** Set `Redis__ConnectionString` to enable `StackExchangeRedis` caching (`LotService.GetFreeSlotCountAsync`); falls back to `AddDistributedMemoryCache` automatically when unset.
- **Monthly Pass Feature Flag & Key Vault:** Controlled via `FeatureManagement__MonthlyPasses` (`true`/`false`) and `KeyVault__VaultUri`.
- **AI Slot Agent (`/Agent`, `POST /api/agent/book`):** Finds and reserves the nearest available slot for a destination and time window.
