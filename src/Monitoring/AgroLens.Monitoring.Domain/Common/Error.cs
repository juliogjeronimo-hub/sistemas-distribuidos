using System.Diagnostics.CodeAnalysis;

namespace AgroLens.Monitoring.Domain.Common;

[SuppressMessage("Naming", "CA1716:Identifiers should not match keywords",
    Justification = "Error is the canonical name for this Result-pattern type; renaming would harm readability.")]
public sealed record Error(string Code, string Message)
{
    public static readonly Error None = new(string.Empty, string.Empty);

    public static readonly Error SourceUnavailable =
        new("Monitoring.SourceUnavailable", "Data source unavailable");

    public static readonly Error SourcesUnavailable =
        new("Monitoring.SourcesUnavailable", "All data sources are unavailable");

    public static readonly Error SourceUnauthorized =
        new("Monitoring.SourceUnauthorized", "Data source rejected the caller's token");

    public static readonly Error SourceForbidden =
        new("Monitoring.SourceForbidden", "Data source denied access to the caller");

    public static Error Validation(string field, string message) =>
        new($"Validation.{field}", message);

    public override string ToString() => $"{Code}: {Message}";
}
