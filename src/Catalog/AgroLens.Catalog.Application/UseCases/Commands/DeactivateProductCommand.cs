using AgroLens.Catalog.Application.Abstractions.Messaging;

namespace AgroLens.Catalog.Application.UseCases.Commands;

public sealed record DeactivateProductCommand(Guid Id) : ICommand;
