namespace Gateway.Bff.Models;

public sealed record HealthResponse(string Status, string Version, DateTimeOffset Time);
