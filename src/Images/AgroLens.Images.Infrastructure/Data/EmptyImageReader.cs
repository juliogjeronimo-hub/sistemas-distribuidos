using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Application.UseCases.DTOs;

namespace AgroLens.Images.Infrastructure.Data;

// TODO: Replace with the table-backed reader in spec 05.
internal sealed class EmptyImageReader : IImageReader
{
    public Task<PaginatedResponse<ImageSummaryDto>> ListAsync(
        int page,
        int pageSize,
        CancellationToken ct = default) =>
        Task.FromResult(new PaginatedResponse<ImageSummaryDto>([], page, pageSize, 0));
}
