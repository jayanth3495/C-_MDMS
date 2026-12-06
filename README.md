# MDMS - Phase 1

Meter Data Management System prototype using ASP.NET Core MVC, ASP.NET Core Web API,
PostgreSQL and Entity Framework Core.

## Required tools

- .NET SDK 10
- PostgreSQL 5432
- EF Core CLI: `dotnet tool install --global dotnet-ef`
- Git

## Database

Create a PostgreSQL database named `MDMS`.

Configure the Backend connection using User Secrets:

```powershell
dotnet user-secrets init --project Backend/MDMS.API/MDMS.API.csproj
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=MDMS;Username=postgres;Password=YOUR_PASSWORD" --project Backend/MDMS.API/MDMS.API.csproj
```

Do not commit real passwords.

## Run

```powershell
dotnet restore
dotnet build MDMS.slnx

dotnet ef migrations add InitialCreate --project Backend/MDMS.Infrastructure/MDMS.Infrastructure.csproj --startup-project Backend/MDMS.API/MDMS.API.csproj
dotnet ef database update --project Backend/MDMS.Infrastructure/MDMS.Infrastructure.csproj --startup-project Backend/MDMS.API/MDMS.API.csproj

# Terminal 1
dotnet run --project Backend/MDMS.API/MDMS.API.csproj

# Terminal 2
dotnet run --project Frontend/MDMS.Web/MDMS.Web.csproj
```

Frontend: `http://localhost:5248`
Backend: `http://localhost:5231`
OpenAPI: `http://localhost:5231/openapi/v1.json`

The Frontend API URL is configurable through `ApiSettings:BaseUrl`.

## Architecture

- `Frontend/MDMS.Web`: MVC Controllers, Razor Views, ViewModels and typed HttpClient services
- `Backend/MDMS.API`: REST controllers and composition
- `Backend/MDMS.Application`: read use cases, interfaces and DTO contracts
- `Backend/MDMS.Domain`: entities and domain rules
- `Backend/MDMS.Infrastructure`: EF Core, PostgreSQL, repositories and seed data
- `Tests/`: test projects

The Frontend never connects to PostgreSQL and never references Infrastructure.

## Phase 1 boundaries

Included: all role pages, shared UI, PostgreSQL seed data, GET APIs and read-only navigation.

Excluded: authentication, access enforcement, writes, email, payments, live readings,
tariff calculation, automatic alerts, maps, CSV, Docker, RabbitMQ and SignalR.
