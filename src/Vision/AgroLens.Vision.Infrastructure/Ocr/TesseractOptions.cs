namespace AgroLens.Vision.Infrastructure.Ocr;

public sealed record TesseractOptions(string ExecutablePath, string Languages, TimeSpan Timeout);
