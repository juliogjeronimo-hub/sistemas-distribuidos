namespace AgroLens.Monitoring.Domain.Timelines;

public sealed record TimelineImage(Guid Id, DateTimeOffset CapturedAt, ReadingMatch? NearestReading = null);
