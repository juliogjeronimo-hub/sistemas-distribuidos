using AgroLens.Catalog.Application.Abstractions.Messaging;
using AgroLens.Catalog.Application.UseCases.DTOs;

namespace AgroLens.Catalog.Application.UseCases.Queries;

public sealed record GetProductByIdQuery(Guid Id) : IQuery<ProductResponse>;
