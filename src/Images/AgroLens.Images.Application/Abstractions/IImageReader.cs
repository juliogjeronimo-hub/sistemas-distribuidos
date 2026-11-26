using AgroLens.Images.Application.UseCases.DTOs;

namespace AgroLens.Images.Application.Abstractions;

public interface IImageReader
{
    Task<PaginatedResponse<ImageSummaryDto>> ListAsync(int page, int pageSize, CancellationToken ct = default);
}
