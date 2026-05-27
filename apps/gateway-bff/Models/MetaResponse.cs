namespace Gateway.Bff.Models;

public sealed record MetaResponse(string Environment, string Build, string Commit);
