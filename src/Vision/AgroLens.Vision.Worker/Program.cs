using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Infrastructure.Data;
using AgroLens.Vision.Infrastructure.Ocr;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);
var configuration = builder.Configuration;

builder.Services.AddSingleton(TimeProvider.System);

var connectionString = configuration.GetConnectionString("Vision") 
    ?? throw new InvalidOperationException("Connection string 'Vision' not found in configuration.");

builder.Services.AddDbContext<VisionDbContext>(options =>
{
    options.UseNpgsql(connectionString);
});

builder.Services.AddSingleton<ITextRecognizer>(services => new TesseractCliRecognizer(
    new TesseractOptions(
        configuration["Vision:Ocr:ExecutablePath"] ?? "tesseract",
        configuration["Vision:Ocr:Languages"] ?? "por+eng",
        TimeSpan.FromSeconds(configuration.GetValue("Vision:StageTimeoutSeconds", 60))),
    services.GetRequiredService<TimeProvider>()));

builder.Build().Run();
