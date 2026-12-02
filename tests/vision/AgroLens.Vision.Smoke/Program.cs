using AgroLens.Vision.Application;
using AgroLens.Vision.Application.DependencyInjection;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Infrastructure.Detection;
using AgroLens.Vision.Infrastructure.Imaging;
using AgroLens.Vision.Infrastructure.Ocr;
using AgroLens.Vision.Infrastructure.Storage;
using AgroLens.Vision.Smoke;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

const string ModelPath = "/app/models/yolov8n.onnx";

var environmentOk = await EnvironmentChecks.RunAsync(ModelPath);
if (!environmentOk)
{
    Console.WriteLine("SMOKE RESULT: FAIL (environment checks)");
    return 1;
}

var visionOptions = new VisionOptions();
var observations = new SmokeObservations();
using var detector = new OnnxYoloDetector(new OnnxYoloOptions(ModelPath, 1, visionOptions.MinConfidence));
var tesseractOptions = new TesseractOptions("tesseract", "por+eng", TimeSpan.FromSeconds(visionOptions.StageTimeoutSeconds));

var services = new ServiceCollection();
services.AddLogging(logging => logging.AddSimpleConsole(options => options.SingleLine = true));
services.AddVisionApplication(visionOptions);
services.AddSingleton<IAnalysisMetrics, ConsoleAnalysisMetrics>();
services.AddSingleton(new ImageStorageOptions(Path.Combine(AppContext.BaseDirectory, "fixtures")));
services.AddSingleton<IImageFileReader, LocalImageFileReader>();
services.AddSingleton<IImageDecodeVerifier, ImageSharpDecodeVerifier>();
services.AddSingleton<IObjectDetector>(new ObservingObjectDetector(detector, observations));
services.AddSingleton<ITextRecognizer>(new ObservingTextRecognizer(
    new TesseractCliRecognizer(tesseractOptions, TimeProvider.System),
    observations));

await using var provider = services.BuildServiceProvider();
var policy = DetectionPolicy.Create(visionOptions.Classes, visionOptions.MinConfidence).Value;

var cases = new[]
{
    new SmokeCase(
        "cup-with-target",
        "cup-with-target.jpg",
        ["cup"],
        [],
        ExpectOcr: true),
    new SmokeCase(
        "glass-with-target",
        "glass-with-target.jpg",
        [],
        [],
        ExpectOcr: null),
    new SmokeCase(
        "plant-no-pot-no-target",
        "plant-no-pot-no-target.jpg",
        [],
        [],
        ExpectOcr: false),
    new SmokeCase(
        "dog-no-target",
        "dog-no-target.png",
        [],
        [],
        ExpectOcr: false),
    new SmokeCase(
        "potted-plant-with-target",
        "potted-plant-with-target.jpg",
        ["potted plant"],
        [],
        ExpectOcr: true),
};

var allPassed = true;
foreach (var smokeCase in cases)
{
    allPassed &= await SmokeRunner.RunCaseAsync(provider, observations, policy, smokeCase);
}

Console.WriteLine(allPassed ? "SMOKE RESULT: PASS" : "SMOKE RESULT: FAIL");
return allPassed ? 0 : 1;
