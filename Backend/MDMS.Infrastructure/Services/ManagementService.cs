using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Identity;
using MDMS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Services;

internal sealed class ManagementService(ApplicationDbContext db, UserManager<ApplicationUser> users) : IManagementService
{
    public async Task<ServiceResult<ZoneResponse>> CreateZoneAsync(ZoneWriteRequest request, string actor, CancellationToken ct)
    {
        var code = request.Code.Trim();
        if (await db.Zones.AnyAsync(x => x.Code == code, ct)) return new(null, "Zone code already exists.", Conflict: true);
        var zone = new Zone { Name = request.Name.Trim(), Code = code, Region = request.Region.Trim(), Latitude = request.Latitude, Longitude = request.Longitude, IsActive = true };
        db.Zones.Add(zone);
        await db.SaveChangesAsync(ct);
        await AddAuditAsync(actor, "Created", "Zone", zone.Id, zone.Name, ct);
        return new(ToZoneResponse(zone, 0));
    }

    public async Task<ServiceResult<ZoneResponse>> UpdateZoneAsync(int id, ZoneWriteRequest request, string actor, CancellationToken ct)
    {
        var zone = await db.Zones.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (zone is null) return new(null, NotFound: true);
        var code = request.Code.Trim();
        if (await db.Zones.AnyAsync(x => x.Id != id && x.Code == code, ct)) return new(null, "Zone code already exists.", Conflict: true);
        zone.Name = request.Name.Trim(); zone.Code = code; zone.Region = request.Region.Trim(); zone.Latitude = request.Latitude; zone.Longitude = request.Longitude;
        await db.SaveChangesAsync(ct);
        await AddAuditAsync(actor, "Updated", "Zone", id, zone.Name, ct);
        return new(ToZoneResponse(zone, await db.Customers.CountAsync(x => x.ZoneId == id, ct)));
    }

    public async Task<ServiceResult<ZoneResponse>> SetZoneActiveAsync(int id, bool isActive, string actor, CancellationToken ct)
    {
        var zone = await db.Zones.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (zone is null) return new(null, NotFound: true);
        if (zone.IsActive == isActive) return new(ToZoneResponse(zone, await db.Customers.CountAsync(x => x.ZoneId == id, ct)));
        zone.IsActive = isActive;
        await db.SaveChangesAsync(ct);
        await AddAuditAsync(actor, isActive ? "Activated" : "Deactivated", "Zone", id, zone.Name, ct);
        return new(ToZoneResponse(zone, await db.Customers.CountAsync(x => x.ZoneId == id, ct)));
    }

    public async Task<ServiceResult<int>> GetZoneDeactivationImpactAsync(int id, CancellationToken ct)
    {
        if (!await db.Zones.AnyAsync(x => x.Id == id, ct)) return new(default, NotFound: true);
        return new(await db.Meters.CountAsync(x => x.ZoneId == id && x.Status == MeterStatus.Active, ct));
    }

    public async Task<ServiceResult<ProvisionedZoneAdmin>> CreateZoneAdminAsync(ZoneAdminWriteRequest request, string actor, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (!await db.Zones.AnyAsync(x => x.Id == request.ZoneId && x.IsActive, ct)) return new(null, "Active zone not found.", NotFound: true);
        if (await users.FindByEmailAsync(email) is not null || await db.ZoneAdmins.AnyAsync(x => x.Email.ToLower() == email, ct))
            return new(null, "Email address is already in use.", Conflict: true);
        if (await db.ZoneAdmins.AnyAsync(x => x.EmployeeNumber == request.EmployeeNumber.Trim(), ct))
            return new(null, "Employee number is already in use.", Conflict: true);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var admin = new ZoneAdmin { ZoneId = request.ZoneId, FullName = request.FullName.Trim(), Email = email, EmployeeNumber = request.EmployeeNumber.Trim() };
        db.ZoneAdmins.Add(admin);
        await db.SaveChangesAsync(ct);
        var user = new ApplicationUser { UserName = email, Email = email, FullName = admin.FullName, ZoneId = admin.ZoneId, IsActive = true, EmailConfirmed = false };
        var created = await users.CreateAsync(user);
        if (!created.Succeeded) return new(null, string.Join(" ", created.Errors.Select(x => x.Description)), Conflict: true);
        var assigned = await users.AddToRoleAsync(user, MdmsRoles.ZoneAdmin);
        if (!assigned.Succeeded) return new(null, "The Zone Admin role has not been initialized.");
        await AddAuditAsync(actor, "Created", "ZoneAdmin", admin.Id, $"Assigned to zone {admin.ZoneId}.", ct);
        await tx.CommitAsync(ct);
        return new(new ProvisionedZoneAdmin(admin.Id, user.Id, admin.FullName, email, admin.EmployeeNumber, admin.ZoneId));
    }

    public async Task<ServiceResult<ProvisionedCustomer>> CreateCustomerAsync(CustomerWriteRequest request, string actor, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var number = request.CustomerNumber.Trim();
        if (!await db.Zones.AnyAsync(x => x.Id == request.ZoneId && x.IsActive, ct)) return new(null, "Active zone not found.", NotFound: true);
        if (await users.FindByEmailAsync(email) is not null || await db.Customers.AnyAsync(x => x.Email.ToLower() == email, ct))
            return new(null, "Email address is already in use.", Conflict: true);
        if (await db.Customers.AnyAsync(x => x.CustomerNumber == number, ct)) return new(null, "Customer number is already in use.", Conflict: true);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var customer = new Customer
        {
            ZoneId = request.ZoneId, CustomerNumber = number, FullName = request.FullName.Trim(),
            Email = email, Phone = request.Phone.Trim(), Address = request.Address.Trim(), CreatedAt = DateTimeOffset.UtcNow, IsActive = true
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);
        var user = new ApplicationUser { UserName = email, Email = email, FullName = customer.FullName, CustomerId = customer.Id, IsActive = true, EmailConfirmed = false };
        var created = await users.CreateAsync(user);
        if (!created.Succeeded) return new(null, string.Join(" ", created.Errors.Select(x => x.Description)), Conflict: true);
        var assigned = await users.AddToRoleAsync(user, MdmsRoles.EndUser);
        if (!assigned.Succeeded) return new(null, "The End-user role has not been initialized.");
        await AddAuditAsync(actor, "Created", "Customer", customer.Id, customer.CustomerNumber, ct);
        await tx.CommitAsync(ct);
        return new(new ProvisionedCustomer(ToCustomerResponse(customer), user.Id));
    }

    public async Task<ServiceResult<bool>> ValidateImportedCustomerAsync(CustomerWriteRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var number = request.CustomerNumber.Trim();
        if (!await db.Zones.AnyAsync(x => x.Id == request.ZoneId && x.IsActive, ct)) return new(false, "The assigned zone is inactive or unavailable.", NotFound: true);
        if (await users.FindByEmailAsync(email) is not null || await db.Customers.AnyAsync(x => x.Email.ToLower() == email, ct))
            return new(false, "Email address is already in use.", Conflict: true);
        if (await db.Customers.AnyAsync(x => x.CustomerNumber == number, ct))
            return new(false, "Customer number is already in use.", Conflict: true);
        return new(true);
    }

    public async Task<int> RecordCustomerImportAsync(int zoneId, string actor, string fileName, IReadOnlyList<ImportRowOutcome> rows, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var job = new ImportJob
        {
            ZoneId = zoneId,
            Actor = actor,
            FileName = Path.GetFileName(fileName),
            CreatedAt = DateTimeOffset.UtcNow,
            TotalRows = rows.Count,
            ImportedCount = rows.Count(x => x.Status == ImportRowStatus.Imported),
            FailedCount = rows.Count(x => x.Status != ImportRowStatus.Imported)
        };
        db.ImportJobs.Add(job);
        foreach (var row in rows)
            db.ImportRows.Add(new ImportRow
            {
                ImportJob = job,
                RowNumber = row.RowNumber,
                CustomerId = row.CustomerId,
                MeterId = row.MeterId,
                Status = row.Status,
                ErrorMessage = row.ErrorMessage
            });
        var importAudit = new AuditLog
        {
            Actor = actor,
            Action = "Imported customers",
            EntityType = "CustomerImport",
            EntityId = "pending",
            Details = $"Zone {zoneId}; {job.ImportedCount} imported, {job.FailedCount} failed.",
            OccurredAt = job.CreatedAt
        };
        db.AuditLogs.Add(importAudit);
        await db.SaveChangesAsync(ct);
        importAudit.EntityId = job.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return job.Id;
    }

    public async Task<ServiceResult<int>> ValidateImportedMeterAsync(int zoneId, string customerNumber, MeterWriteRequest request, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.ZoneId == zoneId && x.CustomerNumber == customerNumber.Trim() && x.IsActive, ct);
        if (customer is null) return new(0, "Customer number is not an active customer in your zone.", NotFound: true);
        if (!await db.Zones.AnyAsync(x => x.Id == zoneId && x.IsActive, ct)) return new(0, "The assigned zone is inactive or unavailable.", NotFound: true);
        if (await db.Meters.AnyAsync(x => x.SerialNumber == request.SerialNumber.Trim(), ct)) return new(0, "Meter serial number is already in use.", Conflict: true);
        return new(customer.Id);
    }

    public async Task<int> RecordMeterImportAsync(int zoneId, string actor, string fileName, IReadOnlyList<ImportRowOutcome> rows, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var job = new ImportJob
        {
            ZoneId = zoneId, Actor = actor, FileName = Path.GetFileName(fileName), CreatedAt = DateTimeOffset.UtcNow,
            TotalRows = rows.Count, ImportedCount = rows.Count(x => x.Status == ImportRowStatus.Imported),
            FailedCount = rows.Count(x => x.Status != ImportRowStatus.Imported)
        };
        db.ImportJobs.Add(job);
        foreach (var row in rows)
            db.ImportRows.Add(new ImportRow { ImportJob = job, RowNumber = row.RowNumber, MeterId = row.MeterId, Status = row.Status, ErrorMessage = row.ErrorMessage });
        var importAudit = new AuditLog
        {
            Actor = actor, Action = "Imported meters", EntityType = "MeterImport", EntityId = "pending",
            Details = $"Zone {zoneId}; {job.ImportedCount} imported, {job.FailedCount} failed.", OccurredAt = job.CreatedAt
        };
        db.AuditLogs.Add(importAudit);
        await db.SaveChangesAsync(ct);
        importAudit.EntityId = job.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return job.Id;
    }

    public async Task<ServiceResult<CustomerResponse>> UpdateCustomerAsync(int id, CustomerWriteRequest request, string actor, CancellationToken ct)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (customer is null) return new(null, NotFound: true);
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Customers.AnyAsync(x => x.Id != id && (x.Email.ToLower() == email || x.CustomerNumber == request.CustomerNumber.Trim()), ct))
            return new(null, "Email address or customer number is already in use.", Conflict: true);
        var account = await db.Users.SingleOrDefaultAsync(x => x.CustomerId == id, ct);
        if (account is not null && await users.FindByEmailAsync(email) is { } existing && existing.Id != account.Id)
            return new(null, "Email address is already in use.", Conflict: true);
        if (!await db.Zones.AnyAsync(x => x.Id == request.ZoneId && x.IsActive, ct)) return new(null, "Active zone not found.", NotFound: true);

        customer.CustomerNumber = request.CustomerNumber.Trim(); customer.FullName = request.FullName.Trim(); customer.Email = email;
        customer.Phone = request.Phone.Trim(); customer.Address = request.Address.Trim(); customer.ZoneId = request.ZoneId;
        if (account is not null)
        {
            account.Email = email; account.UserName = email; account.NormalizedEmail = users.NormalizeEmail(email); account.NormalizedUserName = users.NormalizeName(email); account.FullName = customer.FullName;
        }
        foreach (var meter in await db.Meters.Where(x => x.CustomerId == id).ToListAsync(ct)) meter.ZoneId = request.ZoneId;
        await db.SaveChangesAsync(ct);
        await AddAuditAsync(actor, "Updated", "Customer", id, customer.CustomerNumber, ct);
        return new(ToCustomerResponse(customer));
    }

    public async Task<ServiceResult<CustomerResponse>> SetCustomerActiveAsync(int id, bool isActive, string actor, CancellationToken ct)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (customer is null) return new(null, NotFound: true);
        customer.IsActive = isActive;
        var account = await db.Users.SingleOrDefaultAsync(x => x.CustomerId == id, ct);
        if (account is not null) account.IsActive = isActive;
        await db.SaveChangesAsync(ct);
        await AddAuditAsync(actor, isActive ? "Activated" : "Deactivated", "Customer", id, customer.CustomerNumber, ct);
        return new(ToCustomerResponse(customer));
    }

    public async Task<ServiceResult<MeterResponse>> CreateMeterAsync(MeterWriteRequest request, string actor, CancellationToken ct)
    {
        var serial = request.SerialNumber.Trim();
        if (await db.Meters.AnyAsync(x => x.SerialNumber == serial, ct)) return new(null, "Meter serial number already exists.", Conflict: true);
        var customer = await db.Customers.Include(x => x.Zone).SingleOrDefaultAsync(x => x.Id == request.CustomerId, ct);
        if (customer is null || !customer.IsActive || customer.Zone is null || !customer.Zone.IsActive) return new(null, "Active customer or zone not found.", NotFound: true);
        var meter = new Meter { CustomerId = customer.Id, ZoneId = customer.ZoneId, SerialNumber = serial, MeterType = request.MeterType.Trim(), Status = request.Status, InstalledAt = request.InstalledAt.ToUniversalTime() };
        db.Meters.Add(meter);
        await db.SaveChangesAsync(ct);
        await AddAuditAsync(actor, "Created", "Meter", meter.Id, meter.SerialNumber, ct);
        return new(new MeterResponse(meter.Id, customer.Id, customer.FullName, customer.ZoneId, customer.Zone.Name, meter.SerialNumber, meter.MeterType, meter.Status, meter.InstalledAt));
    }

    public async Task<ServiceResult<MeterResponse>> UpdateMeterAsync(int id, MeterWriteRequest request, string actor, CancellationToken ct)
    {
        var meter = await db.Meters.Include(x => x.Customer)!.ThenInclude(x => x!.Zone).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (meter is null) return new(null, NotFound: true);
        var serial = request.SerialNumber.Trim();
        if (await db.Meters.AnyAsync(x => x.Id != id && x.SerialNumber == serial, ct)) return new(null, "Meter serial number already exists.", Conflict: true);
        var customer = await db.Customers.Include(x => x.Zone).SingleOrDefaultAsync(x => x.Id == request.CustomerId, ct);
        if (customer is null || !customer.IsActive || customer.Zone is null || !customer.Zone.IsActive) return new(null, "Active customer or zone not found.", NotFound: true);
        meter.CustomerId = customer.Id; meter.ZoneId = customer.ZoneId; meter.SerialNumber = serial;
        meter.MeterType = request.MeterType.Trim(); meter.Status = request.Status; meter.InstalledAt = request.InstalledAt.ToUniversalTime();
        await db.SaveChangesAsync(ct);
        await AddAuditAsync(actor, "Updated", "Meter", id, meter.SerialNumber, ct);
        return new(new MeterResponse(meter.Id, customer.Id, customer.FullName, customer.ZoneId, customer.Zone.Name, meter.SerialNumber, meter.MeterType, meter.Status, meter.InstalledAt));
    }

    public async Task<ServiceResult<MeterResponse>> SetMeterStatusAsync(int id, MeterStatus status, string actor, CancellationToken ct)
    {
        var meter = await db.Meters.Include(x => x.Customer)!.ThenInclude(x => x!.Zone).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (meter is null) return new(null, NotFound: true);
        meter.Status = status;
        await db.SaveChangesAsync(ct);
        await AddAuditAsync(actor, status == MeterStatus.Inactive ? "Deactivated" : "Updated status", "Meter", id, meter.SerialNumber, ct);
        return new(new MeterResponse(meter.Id, meter.CustomerId, meter.Customer!.FullName, meter.ZoneId, meter.Zone!.Name, meter.SerialNumber, meter.MeterType, meter.Status, meter.InstalledAt));
    }

    public async Task<ServiceResult<bool>> SetNotificationReadAsync(int id, bool isRead, int? customerId, int? zoneId, CancellationToken ct)
    {
        var notification = await db.Notifications.Include(x => x.Customer).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (notification is null) return new(false, NotFound: true);
        if ((customerId.HasValue && notification.CustomerId != customerId.Value) || (zoneId.HasValue && notification.Customer!.ZoneId != zoneId.Value)) return new(false, "Notification is outside the permitted scope.");
        notification.IsRead = isRead;
        await db.SaveChangesAsync(ct);
        return new(true);
    }

    public async Task<int> SetAllNotificationsReadAsync(int? customerId, int? zoneId, CancellationToken ct)
    {
        var query = db.Notifications.AsQueryable();
        if (customerId.HasValue) query = query.Where(x => x.CustomerId == customerId.Value);
        if (zoneId.HasValue) query = query.Where(x => x.Customer!.ZoneId == zoneId.Value);
        return await query.Where(x => !x.IsRead).ExecuteUpdateAsync(setters => setters.SetProperty(x => x.IsRead, true), ct);
    }

    public async Task<PageResponse<UserResponse>> GetUsersAsync(int page, int pageSize, string? search, string? role, bool? isActive, int? zoneId, CancellationToken ct, string? sortBy = null, bool sortDescending = false)
    {
        var query = from user in db.Users.AsNoTracking()
                    join userRole in db.UserRoles.AsNoTracking() on user.Id equals userRole.UserId
                    join roleEntity in db.Roles.AsNoTracking() on userRole.RoleId equals roleEntity.Id
                    select new
                    {
                        user.Id,
                        user.FullName,
                        Email = user.Email ?? string.Empty,
                        Role = roleEntity.Name ?? string.Empty,
                        user.ZoneId,
                        user.CustomerId,
                        user.IsActive
                    };
        if (zoneId.HasValue) query = query.Where(x => x.ZoneId == zoneId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.FullName.Contains(term) || x.Email.Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(role)) query = query.Where(x => x.Role == role);
        if (isActive.HasValue) query = query.Where(x => x.IsActive == isActive.Value);
        var total = await query.CountAsync(ct);
        var ordered = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("email", true) => query.OrderByDescending(x => x.Email), ("email", false) => query.OrderBy(x => x.Email),
            ("zone", true) => query.OrderByDescending(x => x.ZoneId), ("zone", false) => query.OrderBy(x => x.ZoneId),
            ("active", true) => query.OrderByDescending(x => x.IsActive), ("active", false) => query.OrderBy(x => x.IsActive),
            ("id", true) => query.OrderByDescending(x => x.Id), ("id", false) => query.OrderBy(x => x.Id),
            (_, true) => query.OrderByDescending(x => x.FullName), _ => query.OrderBy(x => x.FullName)
        };
        var items = await ordered.ThenBy(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new UserResponse(x.Id, x.FullName, x.Email, x.Role, x.ZoneId, x.CustomerId, x.IsActive))
            .ToListAsync(ct);
        return new PageResponse<UserResponse>(items, page, pageSize, total);
    }

    public async Task<ServiceResult<UserResponse>> GetUserAsync(int id, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (user is null) return new(null, NotFound: true);
        return new(await ToUserResponseAsync(user));
    }

    public async Task<ServiceResult<UserResponse>> UpdateUserAsync(int id, UserUpdateRequest request, string actor, int? zoneScopeId, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (user is null) return new(null, NotFound: true);
        var roles = await users.GetRolesAsync(user);
        if (zoneScopeId.HasValue && (user.ZoneId != zoneScopeId || !roles.Contains(MdmsRoles.EndUser)))
            return new(null, "User is outside the permitted zone.", Forbidden: true);
        user.FullName = request.FullName.Trim();
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded) return new(null, string.Join(" ", updated.Errors.Select(x => x.Description)));
        var customer = user.CustomerId.HasValue ? await db.Customers.FindAsync([user.CustomerId.Value], ct) : null;
        if (customer is not null) customer.FullName = user.FullName;
        var zoneAdmin = user.ZoneId.HasValue ? await db.ZoneAdmins.SingleOrDefaultAsync(x => x.ZoneId == user.ZoneId.Value && x.Email == user.Email, ct) : null;
        if (zoneAdmin is not null) zoneAdmin.FullName = user.FullName;
        await db.SaveChangesAsync(ct);
        await AddAuditAsync(actor, "Updated", "User", id, "Updated profile name.", ct);
        return new(await ToUserResponseAsync(user));
    }

    public async Task<ServiceResult<UserResponse>> SetUserActiveAsync(int id, bool isActive, string actor, int? zoneScopeId, bool enterpriseAdmin, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (user is null) return new(null, NotFound: true);
        var roles = await users.GetRolesAsync(user);
        if (!enterpriseAdmin && (zoneScopeId is null || user.ZoneId != zoneScopeId || !roles.Contains(MdmsRoles.EndUser)))
            return new(null, "User is outside the permitted zone.", Forbidden: true);
        user.IsActive = isActive;
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded) return new(null, string.Join(" ", updated.Errors.Select(x => x.Description)));
        if (user.CustomerId.HasValue)
        {
            var customer = await db.Customers.FindAsync([user.CustomerId.Value], ct);
            if (customer is not null) customer.IsActive = isActive;
        }
        await db.SaveChangesAsync(ct);
        await AddAuditAsync(actor, isActive ? "Activated" : "Deactivated", "User", id, "Updated account status.", ct);
        return new(await ToUserResponseAsync(user));
    }

    private async Task<UserResponse> ToUserResponseAsync(ApplicationUser user)
    {
        var role = (await users.GetRolesAsync(user)).SingleOrDefault() ?? string.Empty;
        return new UserResponse(user.Id, user.FullName, user.Email ?? string.Empty, role, user.ZoneId, user.CustomerId, user.IsActive);
    }

    public async Task<ServiceResult<ProfileResponse>> GetProfileAsync(int id, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (user is null) return new(null, NotFound: true);
        var customer = user.CustomerId.HasValue ? await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == user.CustomerId.Value, ct) : null;
        return new(new ProfileResponse(await ToUserResponseAsync(user), customer?.Phone, customer?.Address,
            user.EmailNotificationsEnabled, user.SmsNotificationsEnabled));
    }

    public async Task<ServiceResult<ProfileResponse>> UpdateProfileAsync(int id, ProfileWriteRequest request, string actor, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (user is null) return new(null, NotFound: true);

        string? phone = null;
        string? address = null;
        if (user.CustomerId.HasValue)
        {
            // End User (customer-linked) accounts: full name, email and phone number are read-only on the
            // profile page and are maintained by administrators. Only the address can be changed here.
            var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == user.CustomerId.Value, ct);
            if (customer is null) return new(null, NotFound: true);
            var nameChanged = !string.Equals(request.FullName.Trim(), user.FullName.Trim(), StringComparison.Ordinal);
            var phoneChanged = request.Phone is not null &&
                !string.Equals(request.Phone.Trim(), customer.Phone.Trim(), StringComparison.Ordinal);
            if (nameChanged || phoneChanged)
                return new(null, "Full name and phone number cannot be changed from the profile page.", Forbidden: true);

            if (request.Address is not null) customer.Address = request.Address.Trim();
            phone = customer.Phone;
            address = customer.Address;
        }
        else
        {
            user.FullName = request.FullName.Trim();
            var updated = await users.UpdateAsync(user);
            if (!updated.Succeeded) return new(null, string.Join(" ", updated.Errors.Select(x => x.Description)));

            if (user.ZoneId is int zoneId)
            {
                var admin = await db.ZoneAdmins.SingleOrDefaultAsync(x => x.ZoneId == zoneId && x.Email == user.Email, ct);
                if (admin is not null) admin.FullName = user.FullName;
            }
        }
        await db.SaveChangesAsync(ct);
        await AddAuditAsync(actor, "Updated profile", "User", id, "Updated own profile.", ct);
        return new(new ProfileResponse(await ToUserResponseAsync(user), phone, address, user.EmailNotificationsEnabled, user.SmsNotificationsEnabled));
    }

    public async Task<ServiceResult<ProfileResponse>> UpdateNotificationPreferencesAsync(int id, NotificationPreferencesWriteRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (user is null) return new(null, NotFound: true);
        user.EmailNotificationsEnabled = request.EmailNotificationsEnabled;
        user.SmsNotificationsEnabled = request.SmsNotificationsEnabled;
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded) return new(null, string.Join(" ", updated.Errors.Select(x => x.Description)));
        return await GetProfileAsync(id, ct);
    }

    public async Task<ServiceResult<ZoneSettingResponse>> UpdateZoneSettingsAsync(int zoneId, ZoneSettingsWriteRequest request, string actor, CancellationToken ct)
    {
        var zone = await db.Zones.SingleOrDefaultAsync(x => x.Id == zoneId && x.IsActive, ct);
        if (zone is null) return new(null, NotFound: true);
        if (request.LowConsumptionThreshold >= request.HighConsumptionThreshold)
            return new(null, "The low threshold must be below the high threshold.");
        var settings = await db.ZoneSettings.SingleOrDefaultAsync(x => x.ZoneId == zoneId, ct);
        if (settings is null)
        {
            settings = new ZoneSetting { ZoneId = zoneId };
            db.ZoneSettings.Add(settings);
        }
        settings.HighConsumptionThreshold = request.HighConsumptionThreshold;
        settings.LowConsumptionThreshold = request.LowConsumptionThreshold;
        settings.AbnormalReadingFrequencyDays = request.AbnormalReadingFrequencyDays;
        settings.InactiveMeterDurationDays = request.InactiveMeterDurationDays;
        settings.EmailNotificationsEnabled = request.EmailNotificationsEnabled;
        settings.SmsNotificationsEnabled = request.SmsNotificationsEnabled;
        await db.SaveChangesAsync(ct);
        await AddAuditAsync(actor, "Updated settings", "Zone", zoneId, "Updated zone policies.", ct);
        return new(new ZoneSettingResponse(zoneId, settings.HighConsumptionThreshold, settings.LowConsumptionThreshold,
            settings.AbnormalReadingFrequencyDays, settings.InactiveMeterDurationDays, settings.EmailNotificationsEnabled, settings.SmsNotificationsEnabled));
    }

    public async Task<ServiceResult<EnterpriseSettingResponse>> UpdateEnterpriseSettingsAsync(EnterpriseSettingsWriteRequest request, string actor, CancellationToken ct)
    {
        var settings = await db.EnterpriseSettings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new EnterpriseSetting
            {
                TimeZone = request.TimeZone.Trim(),
                DefaultLanguage = request.DefaultLanguage.Trim(),
                Currency = request.Currency.Trim().ToUpperInvariant()
            };
            db.EnterpriseSettings.Add(settings);
        }
        settings.DataRetentionDays = request.DataRetentionDays;
        settings.AutoLogoutMinutes = request.AutoLogoutMinutes;
        settings.AuditLogRetentionDays = request.AuditLogRetentionDays;
        settings.TimeZone = request.TimeZone.Trim();
        settings.DefaultLanguage = request.DefaultLanguage.Trim();
        settings.Currency = request.Currency.Trim().ToUpperInvariant();
        settings.EmailNotificationsEnabled = request.EmailNotificationsEnabled;
        settings.SmsNotificationsEnabled = request.SmsNotificationsEnabled;
        await db.SaveChangesAsync(ct);
        await AddAuditAsync(actor, "Updated settings", "Enterprise", settings.Id, "Updated organisation policies.", ct);
        return new(new EnterpriseSettingResponse(settings.DataRetentionDays, settings.AutoLogoutMinutes, settings.AuditLogRetentionDays,
            settings.TimeZone, settings.DefaultLanguage, settings.Currency, settings.EmailNotificationsEnabled, settings.SmsNotificationsEnabled));
    }

    private static ZoneResponse ToZoneResponse(Zone zone, int customerCount) =>
        new(zone.Id, zone.Name, zone.Code, zone.Region, customerCount, zone.Latitude, zone.Longitude, zone.IsActive);

    private static CustomerResponse ToCustomerResponse(Customer customer) =>
        new(customer.Id, customer.ZoneId, customer.Zone?.Name ?? string.Empty, customer.CustomerNumber,
            customer.FullName, customer.Email, customer.Phone, customer.Address, customer.CreatedAt, customer.IsActive);

    private async Task AddAuditAsync(string actor, string action, string entity, int entityId, string details, CancellationToken ct)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Actor = string.IsNullOrWhiteSpace(actor) ? "system" : actor,
            Action = action,
            EntityType = entity,
            EntityId = entityId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Details = details,
            OccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }
}
