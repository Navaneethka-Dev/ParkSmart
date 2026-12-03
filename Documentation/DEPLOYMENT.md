# ParkSmart Deployment Guide

## 1. Environment Configuration
In production (`ASPNETCORE_ENVIRONMENT=Production`), `appsettings.Production.json` defaults to `SqlServer` and leaves connection strings and seed credentials empty.

Set the following environment variables in your hosting environment (Azure App Service, Linux container, or IIS):

- `ASPNETCORE_ENVIRONMENT=Production`
- `DatabaseProvider=SqlServer` (or `Sqlite` for single-node embedded deployments)
- `ConnectionStrings__DefaultConnection=<your-production-connection-string>`
- Optional initial admin bootstrap (only if no admin exists yet):
  - `SeedData__AdminEmail=<admin-email>`
  - `SeedData__AdminPassword=<strong-admin-password>`

## 2. Database Migration
Before starting the production server or during deployment CI/CD:
```bash
dotnet ef database update --project src/ParkSmart.Web --startup-project src/ParkSmart.Web
```
`DbSeeder.SeedAsync` also executes `context.Database.MigrateAsync()` safely on startup and ensures the `Admin` and `User` roles exist.

## 3. Publish Release Build
```bash
dotnet publish src/ParkSmart.Web/ParkSmart.Web.csproj -c Release -o ./publish
```

Run the published artifact:
```bash
dotnet ./publish/ParkSmart.Web.dll
```

## 4. Health Monitoring
Configure your load balancer or container orchestrator to probe:
- `GET /health` -> returns `200 OK` (`Healthy`)

