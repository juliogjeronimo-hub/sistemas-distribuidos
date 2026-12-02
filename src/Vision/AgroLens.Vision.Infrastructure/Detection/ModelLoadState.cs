namespace AgroLens.Vision.Infrastructure.Detection;

public sealed class ModelLoadState
{
    private volatile string? _error;
    private volatile bool _loaded;

    public bool IsLoaded => _loaded;

    public string? Error => _error;

    internal void MarkLoaded() => _loaded = true;

    internal void MarkFailed(string error) => _error = error;
}
