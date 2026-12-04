# ParkSmart — Smart Parking Slot Booking and Management System
**Project Documentation**  
**Student:** K. A. Navaneethraj (`Navaneethka-Dev`)  
**Department:** Information Technology  
**College:** Sri Krishna College of Technology (SKCT)  
**Domain:** Travel & Transport  
**Technology Stack:** C#, ASP.NET Core MVC (.NET 10), ASP.NET Core Web API, Entity Framework Core, ASP.NET Core Identity, SQLite / SQL Server, Bootstrap 5  

---

## 1. Project Abstract
**ParkSmart** is a full-stack web application designed to modernize urban and institutional parking operations. Drivers face daily congestion and wasted fuel searching for available parking bays, while facility administrators lack real-time visibility into occupancy, maintenance blocks, and revenue. ParkSmart solves this by providing an interactive location and slot discovery portal, time-window availability verification, transactional double-booking prevention, registered vehicle management, and role-based dashboards for both drivers and administrators.

---

## 2. Problem Statement
Conventional parking lots rely on manual entry gates, paper tokens, or static signboards that cannot inform drivers of real-time bay availability prior to arrival. Consequently:
- Drivers spend significant time circling crowded lots looking for an open bay.
- Overlapping or duplicate slot assignments occur in manual booking logs.
- Facility managers lack centralized analytics for utilization, maintenance scheduling, and revenue tracking.

---

## 3. Existing System
In existing manual or semi-automated parking systems:
- **No Advance Reservation:** Drivers must arrive physically at the lot without knowing whether slots are free.
- **No Slot-Level Visibility:** Users cannot see whether EV charging, accessible, or SUV bays are available.
- **Manual Fee Calculation:** Entry/exit attendants compute fees manually, leading to delays and disputes.
- **Limited Auditability:** Paper or spreadsheet records make cancellation tracking and revenue reporting error-prone.

---

## 4. Proposed System
ParkSmart introduces a centralized ASP.NET Core MVC & Web API platform with:
- **Real-Time Slot Layout:** Visual color-coded grid (`Green = Available`, `Red = Occupied/Reserved`, `Yellow = Maintenance`) per zone and floor.
- **Time-Window Overlap Protection:** Server-side transactional validation prevents concurrent or overlapping reservations on the same slot.
- **Automated Pricing Engine:** Transparent 30-minute increment billing with a 1-hour minimum calculation before booking confirmation.
- **Role-Based Access Control:** Separate `User` and `Admin` portals backed by ASP.NET Core Identity.

---

## 5. Functional Requirements
1. **Authentication & Profiles:** Register, login, logout, update profile, change password, and role-based route protection.
2. **Location Discovery:** Browse, search by name/address/facilities, filter by parking type (`MultiLevel`, `Covered`, `OpenAir`, `EVHub`, `Valet`) and max hourly rate.
3. **Slot Visualization & Filtering:** Inspect live slot availability for a chosen start/end UTC window.
4. **Vehicle Garage Management:** Add, edit, and delete registered vehicles with duplicate plate prevention per user.
5. **Booking Workflow:** Select location and slot, pick start/end times, choose or register a vehicle, compute estimated fee, confirm booking, and receive a unique `PK-YYYYMMDD-XXXXXX` reference.
6. **Booking Management & Cancellation:** View booking details and cancel eligible `Confirmed` reservations.
7. **User Dashboard:** View booking counts, upcoming reservations, and recent history.
8. **Admin Dashboard & CRUD:** Manage parking locations, individual slots (including Maintenance/Occupied/Available status), all bookings, user lockouts, and revenue analytics.

---

## 6. Non-Functional Requirements
- **Security:** PBKDF2 password hashing via ASP.NET Core Identity, anti-forgery CSRF tokens on all POST forms, `HttpOnly` cookies, lockout after 5 failed attempts, and ownership checks against IDOR.
- **Reliability & Concurrency:** Transactional booking creation (`Serializable` on SQL Server / serialized lock + transaction on SQLite) to eliminate double-booking races.
- **Responsiveness:** Mobile-first Bootstrap 5 layouts tested across desktop and mobile viewports.
- **Maintainability:** Clean separation across Models, ViewModels, Services (`IBookingService`), Data (`ApplicationDbContext`, `DbSeeder`), Controllers, and Razor Views.
- **Observability:** Health check endpoint (`/health`), structured logging, and OpenAPI/Scalar API documentation in Development (`/scalar`).

---

## 7. Software Requirements
- **Operating System:** Windows 10/11, Linux (Ubuntu / GitHub Codespaces Dev Container), or macOS
- **Runtime / SDK:** .NET 10.0 SDK (`net10.0`)
- **Framework:** ASP.NET Core MVC & Web API, Entity Framework Core 10, ASP.NET Core Identity 10
- **Database:** SQLite (development/Codespaces fallback) or Microsoft SQL Server (production)
- **Frontend:** HTML5, CSS3, Bootstrap 5, JavaScript
- **Version Control & IDE:** Git, GitHub, Visual Studio Code / GitHub Codespaces / Antigravity

---

## 8. Hardware Requirements
- **Processor:** Dual-core 2.0 GHz or higher (4 vCPUs recommended in Codespaces)
- **Memory (RAM):** Minimum 4 GB RAM (8 GB recommended)
- **Storage:** Minimum 2 GB free disk space for SDK, packages, and local SQLite database
- **Network:** Internet connection for NuGet restore, GitHub sync, and client browser access

---

## 9. System Architecture Diagram
```mermaid
flowchart TB
    Client["Browser / Mobile Client (Bootstrap 5 + JS)"]
    Web["ASP.NET Core MVC & Web API (.NET 10)"]
    Auth["ASP.NET Core Identity + Role Auth"]
    Svc["BookingService (Availability, Pricing, Transactions)"]
    EF["Entity Framework Core (ApplicationDbContext)"]
    DB[("SQLite (Dev) / SQL Server (Prod)")]

    Client -->|HTTPS / Anti-Forgery Forms| Web
    Client -->|REST JSON Fetch /api/*| Web
    Web --> Auth
    Web --> Svc
    Auth --> EF
    Svc --> EF
    EF --> DB
```

---

## 10. Use Case Diagram
```mermaid
flowchart LR
    Driver(["Driver (User Role)"])
    Admin(["Administrator (Admin Role)"])

    UC1["Register / Login / Manage Profile"]
    UC2["Search Parking Locations & Filter Slots"]
    UC3["Manage Registered Vehicles"]
    UC4["Book Parking Slot & View Confirmation"]
    UC5["View & Cancel My Bookings"]
    UC6["Manage Locations & Slot Status"]
    UC7["Manage All Bookings & Users"]
    UC8["View Revenue & Utilization Analytics"]

    Driver --> UC1
    Driver --> UC2
    Driver --> UC3
    Driver --> UC4
    Driver --> UC5

    Admin --> UC1
    Admin --> UC6
    Admin --> UC7
    Admin --> UC8
```

---

## 11. Entity-Relationship (ER) Diagram
```mermaid
erDiagram
    ApplicationUser ||--o{ Vehicle : owns
    ApplicationUser ||--o{ Booking : makes
    ParkingLocation ||--o{ ParkingSlot : contains
    ParkingSlot ||--o{ Booking : receives
    Vehicle ||--o{ Booking : used_in

    ApplicationUser {
        string Id PK
        string FullName
        string Email
        string PhoneNumber
        datetime CreatedAt
    }

    ParkingLocation {
        int Id PK
        string Name
        string Address
        string ParkingType
        string OperatingHours
        int TotalSlots
        decimal PricePerHour
        bool IsActive
    }

    ParkingSlot {
        int Id PK
        int ParkingLocationId FK
        string SlotNumber
        string FloorOrZone
        string SlotType
        string Status
        decimal PricePerHourOverride
    }

    Vehicle {
        int Id PK
        string UserId FK
        string VehicleNumber
        string VehicleType
        string VehicleModel
    }

    Booking {
        int Id PK
        string BookingReference UK
        string UserId FK
        int ParkingSlotId FK
        int VehicleId FK
        datetime StartTime
        datetime EndTime
        decimal TotalHours
        decimal HourlyRate
        decimal EstimatedAmount
        string Status
    }
```

---

## 12. Data Flow Diagram (DFD - Booking Flow)
```mermaid
flowchart LR
    U["Driver"] -->|"1. Search Location & Window"| L["Locations Controller"]
    L -->|"2. Query Available Slots"| BS["BookingService"]
    BS -->|"3. Return Green/Red/Yellow Grid"| U
    U -->|"4. Submit Booking + Vehicle + Times"| BC["Bookings Controller"]
    BC -->|"5. Validate & Lock Transaction"| BS
    BS -->|"6. Check Overlaps & Compute Fee"| DB[("Database")]
    DB -->|"7. Persist Confirmed Booking"| BS
    BS -->|"8. Unique PK Reference"| BC
    BC -->|"9. Confirmation Receipt"| U
```

---

## 13. Module Descriptions
1. **Home Module (`HomeController`):** Branded hero landing page, instant parking search, live hub metrics, how-it-works walkthrough, features, benefits, contact info, and branded error/status pages.
2. **Authentication Module (`AccountController`):** Identity registration, login with lockout, logout, profile editing, password change, and access-denied handling.
3. **Parking Location Module (`LocationsController`):** Search and filter active hubs, view facility tags, and inspect zone-grouped slot availability grids.
4. **Parking Slot Management (`AdminController` + `LocationsController`):** Color-coded visual slot layout and admin CRUD for adding, editing, deleting, and toggling slot status (`Available`, `Occupied`, `Maintenance`).
5. **Vehicle Management (`VehiclesController`):** User-scoped CRUD for vehicles with normalized uppercase plate validation and active-booking delete protection.
6. **Booking Engine (`BookingsController` + `BookingService`):** Time-window availability validation, half-hour fee calculation, inline vehicle creation, transactional overlap checks, booking confirmation, and cancellation.
7. **User Dashboard (`DashboardController`):** Personal booking KPIs, upcoming reservations, and recent booking history.
8. **Admin Dashboard (`AdminController`):** System-wide KPIs, location revenue analytics, user lock/unlock management, and booking lifecycle status updates.
9. **REST API (`ParkingApiController`):** JSON endpoints (`/api/locations`, `/api/locations/{id}/slots`, `/api/bookings/estimate`) plus OpenAPI & Scalar explorer in Development.

---

## 14. Test Cases (Implemented in `tests/ParkSmart.Tests`)
| Test ID | Scenario | Expected Result |
|---|---|---|
| TC-01 | Fee calculation for 20 min, 60 min, 90 min, 150 min | Enforces 1.0 hr minimum and rounds to 0.5 hr increments |
| TC-02 | Valid booking creation | Saves `Confirmed` booking with `PK-YYYYMMDD-XXXXXX` reference |
| TC-03 | Overlapping booking on same slot | Rejected with reservation conflict error; adjacent slot window succeeds |
| TC-04 | Past start time or `Maintenance` slot booking | Rejected server-side with validation message |
| TC-05 | Unauthorized vs owner booking cancellation | Non-owner blocked; owner cancels and frees slot for rebooking |
| TC-06 | Home, Locations, `/health`, and `/api/locations` | All return `200 OK` with expected domain data |
| TC-07 | Unauthenticated access to protected routes | Redirects (`302`) to `/Account/Login` |
| TC-08 | Standard user accessing `/Admin` | Blocked with `403 Forbidden` |
| TC-09 | End-to-end HTTP Register → Add Vehicle → Book Slot | Creates account, adds vehicle, and renders Booking Confirmation |

---

## 15. Conclusion
ParkSmart delivers a complete, production-structured ASP.NET Core MVC & Web API parking reservation solution. By combining visual slot selection, strict server-side concurrency and validation checks, role-based administration, and automated test coverage, the application resolves both driver convenience and operator control requirements.

---

## 16. Future Scope
- **QR Code Gate Passes:** Scannable QR entry/exit passes integrated with boom barriers and ANPR cameras.
- **Online Payment Gateway:** Razorpay / Stripe checkout and automated GST invoice PDFs.
- **Real-Time SignalR Updates:** Live slot grid push updates without page refresh.
- **Overstay & Extension Alerts:** Automated reminders before booking expiry with one-click extension.


---

## 17. Advanced Capabilities (M1–M4 Implementation)
- **Roles:** `Admin`, `LotOperator` (`operator@parksmart.local` in Development), and `User` (Driver).
- **Entities:** Added normalized `Level` (`ParkingLocation` → `Level` → `ParkingSlot`), `EntryExitLog` (gate check-in/out), and `Payment` (duration-based invoice).
- **M1 Entry/Exit & Stored Procedure Billing:** `OperatorController` + `EntryExitService` log gate entry and exit; on SQL Server, `BillingService` invokes `dbo.sp_CalculateAndCreateBill` (created in `AddM1ToM4Features` migration), with an identical C# calculation fallback on SQLite.
- **M2 Services, Domain Events & Redis Caching:** Split into `ILotService`, `IBookingService`, `IBillingService`, and `IEntryExitService`. Vehicle check-out publishes `VehicleExitedEvent` via `IVehicleEventPublisher`, which triggers `BillingService` to create the `Payment` invoice. `LotService` caches per-lot free-slot counts in `IDistributedCache` (`StackExchange.Redis` when `Redis:ConnectionString` is set, with in-memory fallback).
- **M3 Feature Flag & Azure Key Vault:** `Microsoft.FeatureManagement` (`FeatureManagement:MonthlyPasses`) controls Monthly Pass eligibility (`₹0` / `Waived` billing). `Program.cs` loads `Azure.Extensions.AspNetCore.Configuration.Secrets` via `DefaultAzureCredential` when `KeyVault:VaultUri` is configured.
- **M4 Smart Destination Booking Agent:** `AgentController` (`/Agent`) and `POST /api/agent/book` accept a destination, time window, and vehicle, score active lots by destination match and Haversine distance, verify availability, and auto-book the optimal slot.
