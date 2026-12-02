using AgroLens.Vision.Application;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Common;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace AgroLens.Vision.Infrastructure.Detection;

public sealed class OnnxYoloDetector : IObjectDetector, IDisposable
{
    private const int InputSize = 640;
    private const double NmsIouThreshold = 0.45;
    private const float PadValue = 114f / 255f;

    private readonly InferenceSession _session;
    private readonly string _inputName;
    private readonly int _classCount;
    private readonly int _anchorCount;
    private readonly double _minConfidence;

    public OnnxYoloDetector(OnnxYoloOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _minConfidence = options.MinConfidence;

        var sessionOptions = new SessionOptions
        {
            IntraOpNumThreads = options.IntraOpNumThreads,
            InterOpNumThreads = 1,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
        };
        _session = new InferenceSession(options.ModelPath, sessionOptions);
        try
        {
            _inputName = _session.InputMetadata.Keys.Single();
            var outputDimensions = _session.OutputMetadata.Values.Single().Dimensions;
            if (outputDimensions.Length != 3 || outputDimensions[1] <= 4 || outputDimensions[2] <= 0)
            {
                throw new InvalidOperationException(
                    $"Unexpected YOLO output shape [{string.Join(", ", outputDimensions)}]; expected [1, 4 + classes, anchors].");
            }

            _classCount = outputDimensions[1] - 4;
            _anchorCount = outputDimensions[2];
            Model = options.Model;
        }
        catch
        {
            _session.Dispose();
            throw;
        }
    }

    public ModelInfo Model { get; }

    public async Task<Result<IReadOnlyList<RawDetection>>> DetectAsync(
        Stream imageContent,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(imageContent);

        try
        {
            var detections = await Task.Run(() => Detect(imageContent, cancellationToken), cancellationToken);
            return Result.Success(detections);
        }
        catch (Exception ex) when (ex is ImageProcessingException or OnnxRuntimeException)
        {
            return AnalysisErrors.DetectionFailed(ex.Message);
        }
    }

    public void Dispose() => _session.Dispose();

    private IReadOnlyList<RawDetection> Detect(Stream imageContent, CancellationToken cancellationToken)
    {
        using var image = Image.Load<Rgb24>(imageContent);
        cancellationToken.ThrowIfCancellationRequested();

        var letterbox = Letterbox.Create(image.Width, image.Height, InputSize);
        var input = BuildInputTensor(image, letterbox);

        using var results = _session.Run([NamedOnnxValue.CreateFromTensor(_inputName, input)]);
        var output = results[0].AsTensor<float>().ToArray();

        return YoloPostProcessor.Decode(
            output,
            _classCount,
            _anchorCount,
            letterbox,
            _minConfidence,
            NmsIouThreshold);
    }

    private static DenseTensor<float> BuildInputTensor(Image<Rgb24> image, Letterbox letterbox)
    {
        using var resized = image.Clone(context => context.Resize(letterbox.ScaledWidth, letterbox.ScaledHeight));
        var tensor = new DenseTensor<float>([1, 3, InputSize, InputSize]);
        var buffer = tensor.Buffer.Span;
        buffer.Fill(PadValue);

        const int planeSize = InputSize * InputSize;
        for (var y = 0; y < letterbox.ScaledHeight; y++)
        {
            var row = (y + letterbox.PadY) * InputSize + letterbox.PadX;
            for (var x = 0; x < letterbox.ScaledWidth; x++)
            {
                var pixel = resized[x, y];
                var offset = row + x;
                buffer[offset] = pixel.R / 255f;
                buffer[planeSize + offset] = pixel.G / 255f;
                buffer[2 * planeSize + offset] = pixel.B / 255f;
            }
        }

        return tensor;
    }
}
