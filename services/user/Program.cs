using Microsoft.EntityFrameworkCore;
using User.Service.Contracts;
using User.Service.Data;
using User.Service.Entities;
using User.Service.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
    c.SwaggerDoc("v1", new() { Title = "Vernex Retreat – User Service", Version = "v1" }));

builder.Services.AddDbContext<UserDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("UserDb")));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<UserDbContext>();
    db.Database.EnsureCreated();
}

if (app.Environment.IsDevelopment() ||
    app.Environment.EnvironmentName.Equals("Uat", StringComparison.OrdinalIgnoreCase))
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.RoutePrefix = "swagger");
}

app.UseMiddleware<UserIdMiddleware>();

// ─────────────────────────────────────────────────────────────────────────────
// Internal / service-to-service routes (no X-User-Id required)
// These are called by the Auth Service directly (not via gateway).
// ─────────────────────────────────────────────────────────────────────────────

// GET /users/phone-exists/{phoneNumber}
app.MapGet("/users/phone-exists/{phoneNumber}", async (
    string phoneNumber,
    UserDbContext db,
    CancellationToken ct) =>
{
    var phone = Uri.UnescapeDataString(phoneNumber).Trim();
    var exists = await db.Users.AnyAsync(u => u.Phone == phone, ct);
    return Results.Ok(new PhoneExistsResponse(exists));
});

// POST /users  — create user profile (Auth Service → User Service direct call)
app.MapPost("/users", async (CreateUserRequest request, UserDbContext db, CancellationToken ct) =>
{
    if (!Guid.TryParse(request.UserId, out var userId))
        return Results.BadRequest(new { error = "Invalid UserId." });

    var email = request.Email.Trim().ToLowerInvariant();

    if (await db.Users.AnyAsync(u => u.Id == userId, ct))
        return Results.Conflict(new { error = "User with this ID already exists." });

    if (await db.Users.AnyAsync(u => u.Email == email, ct))
        return Results.Conflict(new { error = "Email already exists." });

    var now = DateTimeOffset.UtcNow;
    var user = new UserProfile
    {
        Id = userId,
        Email = email,
        FullName = request.FullName.Trim(),
        Phone = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
        Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim(),
        Role = "customer",
        Status = "active",
        CreatedAt = now,
        UpdatedAt = now
    };
    db.Users.Add(user);
    await db.SaveChangesAsync(ct);
    return Results.Created($"/users/{user.Id}", ToDto(user));
});

// ─────────────────────────────────────────────────────────────────────────────
// Authenticated user routes — require X-User-Id injected by the gateway
// These are reached by the frontend via: /api/users/... → gateway → /users/...
// ─────────────────────────────────────────────────────────────────────────────

var users = app.MapGroup("/users").WithTags("Users");

// GET /users/me
users.MapGet("/me", async (HttpContext http, UserDbContext db, CancellationToken ct) =>
{
    var userId = http.GetUserId();
    var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, ct);
    return user is null ? Results.NotFound() : Results.Ok(ToDto(user));
});

// GET /users/by-userid/{id} — used by frontend after login
users.MapGet("/by-userid/{id:guid}", async (
    Guid id,
    HttpContext http,
    UserDbContext db,
    CancellationToken ct) =>
{
    _ = http.GetUserId(); // ensures caller is authenticated via gateway
    var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct);
    return user is null ? Results.NotFound() : Results.Ok(ToDto(user));
});

// PATCH /users/me
users.MapPatch("/me", async (UpdateUserRequest request, HttpContext http, UserDbContext db, CancellationToken ct) =>
{
    var userId = http.GetUserId();
    var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct);
    if (user is null) return Results.NotFound();

    if (!string.IsNullOrWhiteSpace(request.FullName)) user.FullName = request.FullName.Trim();
    if (request.Phone is not null)
        user.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
    if (request.Address is not null)
        user.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
    user.UpdatedAt = DateTimeOffset.UtcNow;
    await db.SaveChangesAsync(ct);
    return Results.Ok(ToDto(user));
});

// GET /users/me/addresses
users.MapGet("/me/addresses", async (HttpContext http, UserDbContext db, CancellationToken ct) =>
{
    var userId = http.GetUserId();
    var list = await db.Addresses.AsNoTracking()
        .Where(a => a.UserId == userId)
        .OrderByDescending(a => a.IsDefault)
        .ToListAsync(ct);
    return Results.Ok(list.Select(ToAddressDto));
});

// POST /users/me/addresses
users.MapPost("/me/addresses", async (
    CreateAddressRequest request,
    HttpContext http,
    UserDbContext db,
    CancellationToken ct) =>
{
    var userId = http.GetUserId();
    if (request.IsDefault)
    {
        var existing = await db.Addresses.Where(a => a.UserId == userId && a.IsDefault).ToListAsync(ct);
        foreach (var a in existing) a.IsDefault = false;
    }

    var address = new UserAddress
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        Line1 = request.Line1.Trim(),
        Line2 = request.Line2?.Trim(),
        City = request.City.Trim(),
        State = request.State.Trim(),
        Country = request.Country.Trim(),
        Zip = request.Zip.Trim(),
        IsDefault = request.IsDefault
    };
    db.Addresses.Add(address);
    await db.SaveChangesAsync(ct);
    return Results.Created($"/users/me/addresses/{address.Id}", ToAddressDto(address));
});

// PATCH /users/me/addresses/{id}
users.MapPatch("/me/addresses/{id:guid}", async (
    Guid id,
    UpdateAddressRequest request,
    HttpContext http,
    UserDbContext db,
    CancellationToken ct) =>
{
    var userId = http.GetUserId();
    var address = await db.Addresses.SingleOrDefaultAsync(a => a.Id == id && a.UserId == userId, ct);
    if (address is null) return Results.NotFound();

    if (request.IsDefault == true)
    {
        var others = await db.Addresses.Where(a => a.UserId == userId && a.Id != id).ToListAsync(ct);
        foreach (var a in others) a.IsDefault = false;
        address.IsDefault = true;
    }

    if (!string.IsNullOrWhiteSpace(request.Line1)) address.Line1 = request.Line1.Trim();
    if (request.Line2 is not null)
        address.Line2 = string.IsNullOrWhiteSpace(request.Line2) ? null : request.Line2.Trim();
    if (!string.IsNullOrWhiteSpace(request.City)) address.City = request.City.Trim();
    if (!string.IsNullOrWhiteSpace(request.State)) address.State = request.State.Trim();
    if (!string.IsNullOrWhiteSpace(request.Country)) address.Country = request.Country.Trim();
    if (!string.IsNullOrWhiteSpace(request.Zip)) address.Zip = request.Zip.Trim();
    if (request.IsDefault.HasValue && !request.IsDefault.Value) address.IsDefault = false;

    await db.SaveChangesAsync(ct);
    return Results.Ok(ToAddressDto(address));
});

// DELETE /users/me/addresses/{id}
users.MapDelete("/me/addresses/{id:guid}", async (
    Guid id,
    HttpContext http,
    UserDbContext db,
    CancellationToken ct) =>
{
    var userId = http.GetUserId();
    var address = await db.Addresses.SingleOrDefaultAsync(a => a.Id == id && a.UserId == userId, ct);
    if (address is null) return Results.NotFound();
    db.Addresses.Remove(address);
    await db.SaveChangesAsync(ct);
    return Results.NoContent();
});

app.Run();

static UserDto ToDto(UserProfile user) =>
    new(user.Id, user.Email, user.FullName, user.Phone, user.Address, user.Role, user.Status);

static AddressDto ToAddressDto(UserAddress address) =>
    new(address.Id, address.Line1, address.Line2, address.City, address.State, address.Country, address.Zip, address.IsDefault);
