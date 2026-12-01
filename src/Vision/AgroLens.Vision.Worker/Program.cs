using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Infrastructure.Ocr;

var builder = Host.CreateApplicationBuilder(args);
var configuration = builder.Configuration;

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ITextRecognizer>(services => new TesseractCliRecognizer(
    new TesseractOptions(
        configuration["Vision:Ocr:ExecutablePath"] ?? "tesseract",
        configuration["Vision:Ocr:Languages"] ?? "por+eng",
        TimeSpan.FromSeconds(configuration.GetValue("Vision:StageTimeoutSeconds", 60))),
    services.GetRequiredService<TimeProvider>()));

builder.Build().Run();
