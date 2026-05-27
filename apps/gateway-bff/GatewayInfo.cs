using System.Reflection;

namespace Gateway.Bff;

internal static class GatewayInfo
{
    public static string Version =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";

    public static string Build =>
        Environment.GetEnvironmentVariable("BUILD_ID")
        ?? "local";

    public static string Commit =>
        Environment.GetEnvironmentVariable("GIT_COMMIT")
        ?? "unknown";
}
