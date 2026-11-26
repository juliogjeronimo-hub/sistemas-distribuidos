using AgroLens.Images.Application.Abstractions.Messaging;
using AgroLens.Images.Application.UseCases.DTOs;

namespace AgroLens.Images.Application.UseCases.Queries;

public sealed record GetProductByIdQuery(Guid Id) : IQuery<ProductResponse>;
