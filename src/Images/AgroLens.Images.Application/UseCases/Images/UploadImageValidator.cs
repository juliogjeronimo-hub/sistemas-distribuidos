using FluentValidation;

namespace AgroLens.Images.Application.UseCases.Images;

public sealed class UploadImageValidator : AbstractValidator<UploadImageCommand>
{
    public const string FileSizeProperty = "FileSize";
    public const string FileTypeProperty = "FileType";

    public UploadImageValidator(ImageUploadSettings settings)
    {
        RuleFor(x => x.Content)
            .NotNull().OverridePropertyName(FileTypeProperty)
            .WithMessage("File is required.")
            .Must(c => c.CanSeek && c.Length > 0).OverridePropertyName(FileTypeProperty)
            .WithMessage("File must be a non-empty seekable stream.")
            .DependentRules(() =>
            {
                RuleFor(x => x.Content)
                    .Must(c => c.Length <= settings.MaxFileSizeBytes)
                    .OverridePropertyName(FileSizeProperty)
                    .WithMessage($"File exceeds the maximum size of {settings.MaxFileSizeBytes} bytes.");

                RuleFor(x => x.Content)
                    .Must(c => ImageSignature.Detect(c) is not null)
                    .OverridePropertyName(FileTypeProperty)
                    .WithMessage("Only JPEG and PNG images are accepted.");
            });

        RuleFor(x => x.UploadedBy).NotEmpty();
    }
}
