namespace AgroLens.Monitoring.Application.Abstractions;

public sealed record ImageSummary(Guid Id, DateTimeOffset CapturedAt, string Status, string ContentUrl);

public sealed record ImagesSnapshot(IReadOnlyList<ImageSummary> Images, bool Truncated);
