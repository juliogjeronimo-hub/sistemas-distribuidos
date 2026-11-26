using AgroLens.Catalog.Application.Abstractions.Messaging;

namespace AgroLens.Catalog.Application.UseCases.Commands;

public sealed record CreateProductCommand(
    string Sku,
    string Name,
    string Description,
    decimal Price)
    : ICommand<Guid>;
