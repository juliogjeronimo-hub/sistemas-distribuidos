using AgroLens.Monitoring.Domain.Common;
using AgroLens.Monitoring.Domain.Timelines;

namespace AgroLens.Monitoring.Application.Abstractions;

public interface IImagesClient
{
    Task<Result<ImagesSnapshot>> ReadAsync(TimeRange range, CancellationToken ct = default);
}
