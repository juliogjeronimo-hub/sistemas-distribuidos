using AgroLens.Images.Application.Abstractions.Messaging;

namespace AgroLens.Images.Application.UseCases.Commands;

public sealed record DeactivateProductCommand(Guid Id) : ICommand;
