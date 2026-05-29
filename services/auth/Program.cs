using System.Security.Claims;
using System.Text;
using Auth.Service.Contracts;
using Auth.Service.Data;
using Auth.Service.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
    c.SwaggerDoc("v1", new() { Title = "Vernex Retreat – Auth Service", Version = "v1" }));

var jwtSection = builder.Configuration.GetSection("Jwt");
builder.Services.Configure<JwtOptions>(jwtSection);
var jwtOptions = jwtSection.Get<JwtOptions>() ?? new JwtOptions();
builder.Services.AddSingleton(jwtOptions);
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddScoped<AuthService>();

builder.Services.AddDbContext<AuthDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("AuthDb")));

builder.Services.AddHttpClient<UserServiceClient>(client =>
{
    var baseUrl = builder.Configuration["UserService:BaseUrl"] ?? "http://localhost:5002";
    client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Secret))
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
    db.Database.EnsureCreated();
}

if (app.Environment.IsDevelopment() || app.Environment.EnvironmentName.Equals("Uat", StringComparison.OrdinalIgnoreCase))
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.RoutePrefix = "swagger");
}

app.UseAuthentication();
app.UseAuthorization();

var auth = app.MapGroup("/auth").WithTags("Auth");

// POST /auth/register → 201 { id, email, fullName }
auth.MapPost("/register", async (RegisterRequest request, AuthService service, CancellationToken ct) =>
{
    try
    {
        var result = await service.RegisterAsync(request, ct);
        return Results.Created($"/auth/me", result);
    }
    catch (ValidationException ex)
    {
        return Results.BadRequest(new { errors = ex.Errors });
    }
    catch (ConflictException ex)
    {
        return Results.Conflict(new { error = ex.Message });
    }
    catch (UserServiceUnavailableException)
    {
        return Results.StatusCode(503);
    }
});

// POST /auth/login → 200 { token, expiresIn, userId, email }
// 404 when email not found (USER_NOT_FOUND), 401 when password wrong
auth.MapPost("/login", async (LoginRequest request, AuthService service, CancellationToken ct) =>
{
    try
    {
        return Results.Ok(await service.LoginAsync(request, ct));
    }
    catch (UserNotFoundException)
    {
        return Results.NotFound(new { code = "USER_NOT_FOUND", message = "No account found with that email." });
    }
    catch (InvalidCredentialsException)
    {
        return Results.Unauthorized();
    }
});

// GET /auth/me → validates JWT, returns { userId, email, fullName }
auth.MapGet("/me", async (ClaimsPrincipal user, AuthService service, CancellationToken ct) =>
{
    var userIdClaim = user.FindFirstValue(ClaimTypes.NameIdentifier);
    if (userIdClaim is null || !Guid.TryParse(userIdClaim, out var userId))
        return Results.Unauthorized();

    try
    {
        return Results.Ok(await service.GetMeAsync(userId, ct));
    }
    catch (UserNotFoundException)
    {
        return Results.Unauthorized();
    }
}).RequireAuthorization();

// POST /auth/logout
auth.MapPost("/logout", async (LogoutRequest? body, ClaimsPrincipal user, AuthService service, CancellationToken ct) =>
{
    var userIdClaim = user.FindFirstValue(ClaimTypes.NameIdentifier);
    if (userIdClaim is null || !Guid.TryParse(userIdClaim, out var userId))
        return Results.Unauthorized();

    await service.LogoutAsync(userId, body?.RefreshToken, ct);
    return Results.Ok(new MessageResponse("Logged out."));
}).RequireAuthorization();

// POST /auth/refresh
auth.MapPost("/refresh", async (RefreshRequest request, AuthService service, CancellationToken ct) =>
{
    try
    {
        return Results.Ok(await service.RefreshAsync(request.RefreshToken, ct));
    }
    catch (InvalidCredentialsException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

// POST /auth/change-password — logged-in user changes their own password
auth.MapPost("/change-password", async (
    ChangePasswordRequest request,
    ClaimsPrincipal user,
    AuthService service,
    CancellationToken ct) =>
{
    var userIdClaim = user.FindFirstValue(ClaimTypes.NameIdentifier);
    if (userIdClaim is null || !Guid.TryParse(userIdClaim, out var userId))
        return Results.Unauthorized();

    try
    {
        return Results.Ok(await service.ChangePasswordAsync(userId, request, ct));
    }
    catch (ValidationException ex)
    {
        return Results.BadRequest(new { errors = ex.Errors });
    }
    catch (InvalidCredentialsException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
    catch (UserNotFoundException)
    {
        return Results.Unauthorized();
    }
}).RequireAuthorization();

// POST /auth/forgot-password → always 200 generic message
auth.MapPost("/forgot-password", async (ForgotPasswordRequest request, AuthService service, CancellationToken ct) =>
    Results.Ok(await service.ForgotPasswordAsync(request, ct)));

// POST /auth/reset-password
auth.MapPost("/reset-password", async (ResetPasswordRequest request, AuthService service, CancellationToken ct) =>
{
    try
    {
        return Results.Ok(await service.ResetPasswordAsync(request, ct));
    }
    catch (ValidationException ex)
    {
        return Results.BadRequest(new { errors = ex.Errors });
    }
    catch (InvalidCredentialsException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.Run();

public sealed record LogoutRequest(string? RefreshToken);
