using AgroLens.Monitoring.Domain.Common;

namespace AgroLens.Monitoring.Domain.Timelines;

public sealed record TimeRange
{
    private TimeRange(DateTimeOffset from, DateTimeOffset to)
    {
        From = from;
        To = to;
    }

    public DateTimeOffset From { get; }
    public DateTimeOffset To { get; }

    public static Result<TimeRange> Create(DateTimeOffset? from, DateTimeOffset? to, int maxDays)
    {
        if (from is null)
        {
            return Error.Validation("from", "The 'from' parameter is required.");
        }

        if (to is null)
        {
            return Error.Validation("to", "The 'to' parameter is required.");
        }

        var fromUtc = from.Value.ToUniversalTime();
        var toUtc = to.Value.ToUniversalTime();

        if (fromUtc >= toUtc)
        {
            return Error.Validation("range", "The 'from' value must be earlier than 'to'.");
        }

        if (toUtc - fromUtc > TimeSpan.FromDays(maxDays))
        {
            return Error.Validation("range", $"The range must not exceed {maxDays} days.");
        }

        return new TimeRange(fromUtc, toUtc);
    }
}
