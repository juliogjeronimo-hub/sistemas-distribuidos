namespace AgroLens.Vision.Smoke;

internal sealed record SmokeCase(
    string Name,
    string FileName,
    IReadOnlyList<string> RequiredAcceptedClasses,
    IReadOnlyList<string> ForbiddenRawClasses,
    bool? ExpectOcr);
