namespace AgroLens.Vision.Smoke;

internal sealed record SmokeCase(string Name, string FileName, string? ExpectedClass)
{
    public bool ExpectTarget => ExpectedClass is not null;
}
