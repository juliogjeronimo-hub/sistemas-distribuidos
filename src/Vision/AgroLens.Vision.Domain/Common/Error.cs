using System.Diagnostics.CodeAnalysis;

namespace AgroLens.Vision.Domain.Common;

[SuppressMessage("Naming", "CA1716:Identifiers should not match keywords",
    Justification = "Error is the canonical name for this Result-pattern type; renaming would harm readability.")]
public sealed record Error(string Code, string Message)
{
    public static readonly Error None = new(string.Empty, string.Empty);

    public static Error Validation(string field, string message) =>
        new($"Validation.{field}", message);

    public static Error InvalidTransition(string message) =>
        new("Analysis.InvalidTransition", message);

    public override string ToString() => $"{Code}: {Message}";
}
