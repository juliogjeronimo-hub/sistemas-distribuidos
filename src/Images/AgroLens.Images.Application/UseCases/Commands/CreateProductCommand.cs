using AgroLens.Images.Application.Abstractions.Messaging;

namespace AgroLens.Images.Application.UseCases.Commands;

public sealed record CreateProductCommand(
    string Sku,
    string Name,
    string Description,
    decimal Price)
    : ICommand<Guid>;
