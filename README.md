# MDMS

Meter Data Management System built with ASP.NET Core MVC, ASP.NET Core Web API,
PostgreSQL and Entity Framework Core 10. Phase 2 adds account authentication,
role and resource authorization, operational writes, settings, notifications and
report downloads while retaining the Phase 1 data model and read workflows.

## Requirements

- .NET SDK 10
- PostgreSQL
- SMTP service for account setup and password reset email (optional for local use)

## Configure secrets

The API requires a PostgreSQL connection string and a JWT signing key of at least
32 bytes. Store these in User Secrets or environment variables; do not put them in
`appsettings*.json` or source control.

```powershell
dotnet user-secrets init --project Backend/MDMS.API/MDMS.API.csproj
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=MDMS;Username=postgres;Password=YOUR_PASSWORD" --project Backend/MDMS.API/MDMS.API.csproj
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=MDMS;Username=postgres;Password=YOUR_PASSWORD" --project Backend/MDMS.Worker/MDMS.Worker.csproj
dotnet user-secrets set "Jwt:SigningKey" "REPLACE_WITH_A_RANDOM_SECRET_AT_LEAST_32_BYTES" --project Backend/MDMS.API/MDMS.API.csproj
```

Configure SMTP only when email delivery is available:

```powershell
dotnet user-secrets set "Smtp:Host" "smtp.example.com" --project Backend/MDMS.API/MDMS.API.csproj
dotnet user-secrets set "Smtp:Port" "587" --project Backend/MDMS.API/MDMS.API.csproj
dotnet user-secrets set "Smtp:Mode" "StartTls" --project Backend/MDMS.API/MDMS.API.csproj
dotnet user-secrets set "Smtp:SenderEmail" "mdms@example.com" --project Backend/MDMS.API/MDMS.API.csproj
dotnet user-secrets set "Smtp:Username" "YOUR_SMTP_USERNAME" --project Backend/MDMS.API/MDMS.API.csproj
dotnet user-secrets set "Smtp:Password" "YOUR_SMTP_PASSWORD" --project Backend/MDMS.API/MDMS.API.csproj
```

## Local sign-in accounts

Development accounts are created only from `DevelopmentUsers` entries in User
Secrets. No demo passwords are stored in the repository. The examples below set
up one Enterprise Admin, one Zone Admin assigned to North Zone, and one End-user
linked to the first seeded customer. Change the IDs if your existing database
uses different IDs.

If your database already contains Phase 1 data, verify the IDs in pgAdmin before
seeding the accounts:

```sql
SELECT "Id", "Code", "Name" FROM "Zones" ORDER BY "Id";
SELECT "Id", "CustomerNumber", "FullName", "Email", "ZoneId"
FROM "Customers" WHERE "CustomerNumber" = 'CUS-0001';
```

Use the matching `Zones.Id` for `ZoneId` and `Customers.Id` for `CustomerId`.

Run this from the repository root in PowerShell. Each password prompt is hidden;
choose at least 12 characters with uppercase and lowercase letters, a number,
and a symbol.

```powershell
$project = "Backend/MDMS.API/MDMS.API.csproj"

# Enterprise Admin
dotnet user-secrets set "DevelopmentUsers:0:Email" "mdms.admin@example.com" --project $project
dotnet user-secrets set "DevelopmentUsers:0:FullName" "MDMS Administrator" --project $project
dotnet user-secrets set "DevelopmentUsers:0:Role" "Enterprise Admin" --project $project
$securePassword = Read-Host "Password for mdms.admin@example.com" -AsSecureString
$password = [System.Net.NetworkCredential]::new("", $securePassword).Password
dotnet user-secrets set "DevelopmentUsers:0:Password" $password --project $project
Remove-Variable password, securePassword

# Zone Admin (ZoneId 1 is North Zone in the seeded database)
dotnet user-secrets set "DevelopmentUsers:2:Email" "zoneadmin@example.com" --project $project
dotnet user-secrets set "DevelopmentUsers:2:FullName" "North Zone Administrator" --project $project
dotnet user-secrets set "DevelopmentUsers:2:Role" "Zone Admin" --project $project
dotnet user-secrets set "DevelopmentUsers:2:ZoneId" "1" --project $project
$securePassword = Read-Host "Password for zoneadmin@example.com" -AsSecureString
$password = [System.Net.NetworkCredential]::new("", $securePassword).Password
dotnet user-secrets set "DevelopmentUsers:2:Password" $password --project $project
Remove-Variable password, securePassword

# End-user (CustomerId 1 is CUS-0001 in the seeded database)
dotnet user-secrets set "DevelopmentUsers:1:Email" "customer001@mdms.example" --project $project
dotnet user-secrets set "DevelopmentUsers:1:FullName" "Aarav North" --project $project
dotnet user-secrets set "DevelopmentUsers:1:Role" "End-user" --project $project
dotnet user-secrets set "DevelopmentUsers:1:CustomerId" "1" --project $project
$securePassword = Read-Host "Password for customer001@mdms.example" -AsSecureString
$password = [System.Net.NetworkCredential]::new("", $securePassword).Password
dotnet user-secrets set "DevelopmentUsers:1:Password" $password --project $project
Remove-Variable password, securePassword
```

The login IDs are `mdms.admin@example.com` (Enterprise Admin),
`zoneadmin@example.com` (Zone Admin), and `customer001@mdms.example` (End-user).
Use the password entered for that account above. In VS Code, start the API and
the frontend in separate terminals, then sign in at `http://localhost:5248/login`:

```powershell
dotnet run --project Backend/MDMS.API/MDMS.API.csproj
dotnet run --project Frontend/MDMS.Web/MDMS.Web.csproj
```

Restart the API after changing User Secrets so new development accounts are
seeded. User Secrets only provide credentials for creating a user; changing a
password secret does not reset an account that already exists in the database.
For an existing account, use the in-app password change/reset flow. Email-based
password reset requires SMTP configuration. The development seeder skips an
invalid test account and logs its validation errors without preventing the API
from starting.

## Database and run

Development startup applies pending EF migrations and seeds Phase 1 reference data
and configured Identity roles/users when `Database:SeedOnStartup` is enabled. For
manual migration management:

```powershell
dotnet tool restore
dotnet tool run dotnet-ef database update --project Backend/MDMS.Infrastructure/MDMS.Infrastructure.csproj --startup-project Backend/MDMS.API/MDMS.API.csproj
```

Billing uses the fixed `Billing:TariffPerKwh` application setting (default `8.25`
INR/kWh). The API validates that the tariff is positive and fits the bill's
configured decimal precision. Authorized Enterprise Admins and Zone Admins can
generate a bill with `POST /api/billing/generate`; End Users cannot generate bills.

Run the API and MVC application in separate terminals:

```powershell
dotnet run --project Backend/MDMS.API/MDMS.API.csproj
dotnet run --project Frontend/MDMS.Web/MDMS.Web.csproj
```

The frontend defaults to `http://localhost:5248` and the API to `http://localhost:5231`.
Override `ApiSettings:BaseUrl` in frontend configuration when the API uses another URL.

## Phase 2 capabilities

- ASP.NET Core Identity password hashing, lockout, email confirmation, short-lived
  signed JWTs, protected MVC authentication cookies and server-side token storage.
- Enterprise Admin and Zone Admin access, selectable zone data for Zone Admin,
  customer-scoped End-user access, inactive account checks, and audit entries for
  management writes.
- Customer, zone, meter and user management APIs; account setup, password reset and
  password change; profile and notification preference updates.
- Persisted notification read state and configurable zone/enterprise settings.
- Paginated and filtered read APIs, responsive tables, dashboards and charts.
- Zone-scoped customer and meter CSV imports (up to 1,000 rows) with validation
  preview, explicit confirmation, per-row results and persistent import audit records.
  Each preview token is bound to its creating user and zone, expires after 15 minutes,
  and can be committed once. Staged rows are held in API memory, so multi-instance
  deployments need sticky routing or a shared staging store before enabling imports.
- Day, week, month and year consumption aggregates, report and bill PDFs, filtered CSV
  downloads, audit log exports, and an Enterprise map with live per-zone metrics.
- Bulk user activation/deactivation (up to 100 IDs), scoped CSV downloads for customers,
  meters and bills. Zone coordinates are stored and shown on the location plot when configured.
- Safe additive migrations preserve existing Phase 1 tables and backfill meter zone
  ownership from the existing customer-zone relationship.

## Phase 3

Start the complete Phase 3 stack with Docker Compose:

```powershell
docker compose up --build
```

Services: Web at `http://localhost:8080`, API at `http://localhost:8081`,
RabbitMQ management at `http://localhost:15672`, and PostgreSQL on port `5432`.
The Phase 3 migration is applied automatically by API startup when
`Database:SeedOnStartup=true`.
For a local non-Compose run, configure the Worker database connection in its
own User Secrets store (the API and Worker do not share project secrets) and run
`dotnet run --project Backend/MDMS.Worker/MDMS.Worker.csproj` in a separate terminal.

Zone Admin pages:

- `/zone/dashboard`
- `/zone/meters`
- `/zone/billing`
- `/zone/alerts`
- `/zone/commands`

The API publishes each bulk meter command to RabbitMQ; `MDMS.Worker` consumes
it, updates the persisted command status/result in PostgreSQL, and acknowledges
the message only after the database update succeeds.

## Tests

```powershell
dotnet test Tests/MDMS.Tests/MDMS.Tests.csproj
```

The web frontend never connects directly to PostgreSQL. The API owns persistence,
authentication, authorization and business rules.
