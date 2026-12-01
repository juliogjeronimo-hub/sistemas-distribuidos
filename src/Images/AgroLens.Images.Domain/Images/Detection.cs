namespace AgroLens.Images.Domain.Images;

public sealed record Detection(
    string ClassName,
    double Confidence,
    double X,
    double Y,
    double Width,
    double Height);
