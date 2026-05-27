using Gateway.Bff;
using Gateway.Bff.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var corsOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
    ?? ["http://localhost:5173"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(corsOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();

app.UseCors("Frontend");

if (app.Environment.IsDevelopment() || app.Environment.EnvironmentName.Equals("Uat", StringComparison.OrdinalIgnoreCase))
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "SereniTrip Gateway BFF");
        options.RoutePrefix = "api/docs";
    });
}

app.MapGet("/api/health", () =>
{
    return Results.Ok(new HealthResponse(
        Status: "ok",
        Version: GatewayInfo.Version,
        Time: DateTimeOffset.UtcNow));
})
.WithName("GetHealth")
.WithTags("System");

app.MapGet("/api/meta", (IHostEnvironment env) =>
{
    return Results.Ok(new MetaResponse(
        Environment: env.EnvironmentName.ToLowerInvariant(),
        Build: GatewayInfo.Build,
        Commit: GatewayInfo.Commit));
})
.WithName("GetMeta")
.WithTags("System");

app.Run();
