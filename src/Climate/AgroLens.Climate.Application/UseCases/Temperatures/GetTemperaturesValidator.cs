using AgroLens.Climate.Domain.Temperatures;
using FluentValidation;

namespace AgroLens.Climate.Application.UseCases.Temperatures;

public sealed class GetTemperaturesValidator : AbstractValidator<GetTemperaturesQuery>
{
    public GetTemperaturesValidator(ClimateSettings settings)
    {
        RuleFor(x => x.From).NotNull().WithMessage("The 'from' parameter is required.");
        RuleFor(x => x.To).NotNull().WithMessage("The 'to' parameter is required.");

        RuleFor(x => x)
            .Must(q => TimeRange.Create(q.From, q.To, settings.MaxRangeDays).IsSuccess)
            .When(q => q.From is not null && q.To is not null)
            .OverridePropertyName("range")
            .WithMessage($"'from' must be earlier than 'to' and the range must not exceed {settings.MaxRangeDays} days.");
    }
}
