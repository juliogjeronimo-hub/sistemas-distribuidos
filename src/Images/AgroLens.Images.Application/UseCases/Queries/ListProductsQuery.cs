using AgroLens.Images.Application.Abstractions.Messaging;
using AgroLens.Images.Application.UseCases.DTOs;

namespace AgroLens.Images.Application.UseCases.Queries;

public sealed record ListProductsQuery(
    int Page,
    int PageSize,
    bool IncludeInactive = false)
    : IQuery<PaginatedResponse<ProductResponse>>;
