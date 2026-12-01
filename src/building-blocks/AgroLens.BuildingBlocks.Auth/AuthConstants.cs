namespace AgroLens.BuildingBlocks.Auth;

/// <summary>
/// Authorization policy names for AgroLens APIs.
/// </summary>
public static class Policies
{
    public const string ImagesRead = "ImagesRead";
    public const string ImagesWrite = "ImagesWrite";
    public const string ClimateRead = "ClimateRead";
    public const string MonitoringRead = "MonitoringRead";
    public const string AdminOnly = "AdminOnly";
}

/// <summary>
/// Claim type names used by AgroLens authentication.
/// </summary>
public static class Claims
{
    public const string Roles = "roles";
    public const string Scope = "scope";
}