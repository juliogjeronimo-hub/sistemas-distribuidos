using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Application.Abstractions.Messaging;
using AgroLens.Images.Application.UseCases.Commands;
using AgroLens.Images.Domain.Common;

namespace AgroLens.Images.Application.UseCases.Handlers;

internal sealed class DeactivateProductHandler(
    IProductRepository products,
    IUnitOfWork unitOfWork)
    : ICommandHandler<DeactivateProductCommand>
{
    public async Task<Result> HandleAsync(DeactivateProductCommand command, CancellationToken ct = default)
    {
        var product = await products.GetByIdAsync(command.Id, ct);
        if (product is null)
            return Result.Failure(Error.NotFound(nameof(product), command.Id.ToString()));

        product.Deactivate();

        await products.UpdateAsync(product, ct);
        await unitOfWork.CommitAsync(ct);

        return Result.Success();
    }
}
