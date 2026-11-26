using AgroLens.Catalog.Application.Abstractions.Messaging;
using AgroLens.Catalog.Application.UseCases.DTOs;

namespace AgroLens.Catalog.Application.UseCases.Queries;

public sealed record ListProductsQuery(
    int Page,
    int PageSize,
    bool IncludeInactive = false)
    : IQuery<PaginatedResponse<ProductResponse>>;
