using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Infrastructure.Detection;
using DomainDetection = AgroLens.Vision.Domain.Analyses.Detection;
using Xunit;

namespace AgroLens.Vision.Infrastructure.UnitTests;

public sealed class YoloPostProcessorTests
{
    private const int ClassCount = 80;
    private const int CupIndex = 41;
    private const int PottedPlantIndex = 58;
    private static readonly string[] ExpectedAcceptedCup = ["cup"];

    [Fact]
    public void Letterbox_WideImage_ScalesToWidthAndPadsVertically()
    {
        var letterbox = Letterbox.Create(1280, 720, 640);

        Assert.Equal(0.5, letterbox.Scale);
        Assert.Equal(640, letterbox.ScaledWidth);
        Assert.Equal(360, letterbox.ScaledHeight);
        Assert.Equal(0, letterbox.PadX);
        Assert.Equal(140, letterbox.PadY);
    }

    [Fact]
    public void Letterbox_TallImage_ScalesToHeightAndPadsHorizontally()
    {
        var letterbox = Letterbox.Create(480, 960, 640);

        Assert.Equal(640.0 / 960.0, letterbox.Scale, 9);
        Assert.Equal(320, letterbox.ScaledWidth);
        Assert.Equal(640, letterbox.ScaledHeight);
        Assert.Equal(160, letterbox.PadX);
        Assert.Equal(0, letterbox.PadY);
    }

    [Fact]
    public void Decode_LetterboxedBox_MapsBackToOriginalPixels()
    {
        var letterbox = Letterbox.Create(1280, 720, 640);
        var output = NewOutput(anchorCount: 1);
        SetBox(output, anchorCount: 1, anchor: 0, cx: 320, cy: 320, width: 100, height: 50);
        SetScore(output, anchorCount: 1, anchor: 0, classIndex: CupIndex, score: 0.9f);

        var detections = YoloPostProcessor.Decode(output, ClassCount, 1, letterbox, 0.25, 0.45);

        var detection = Assert.Single(detections);
        Assert.Equal("cup", detection.ClassName);
        Assert.Equal(0.9, detection.Confidence, 3);
        Assert.Equal(540, detection.X, 3);
        Assert.Equal(310, detection.Y, 3);
        Assert.Equal(200, detection.Width, 3);
        Assert.Equal(100, detection.Height, 3);
    }

    [Fact]
    public void Decode_BoxCrossingPadding_ClipsToOriginalImageBounds()
    {
        var letterbox = Letterbox.Create(1280, 720, 640);
        var output = NewOutput(anchorCount: 1);
        SetBox(output, anchorCount: 1, anchor: 0, cx: 10, cy: 320, width: 80, height: 40);
        SetScore(output, anchorCount: 1, anchor: 0, classIndex: CupIndex, score: 0.8f);

        var detection = Assert.Single(YoloPostProcessor.Decode(output, ClassCount, 1, letterbox, 0.25, 0.45));

        Assert.Equal(0, detection.X, 3);
        Assert.Equal(100, detection.Width, 3);
    }

    [Fact]
    public void Decode_BoxInsidePadding_DropsDetection()
    {
        var letterbox = Letterbox.Create(1280, 720, 640);
        var output = NewOutput(anchorCount: 1);
        SetBox(output, anchorCount: 1, anchor: 0, cx: 320, cy: 20, width: 40, height: 20);
        SetScore(output, anchorCount: 1, anchor: 0, classIndex: CupIndex, score: 0.9f);

        Assert.Empty(YoloPostProcessor.Decode(output, ClassCount, 1, letterbox, 0.25, 0.45));
    }

    [Fact]
    public void Decode_ScoreBelowMinConfidence_DropsDetection()
    {
        var letterbox = Letterbox.Create(640, 640, 640);
        var output = NewOutput(anchorCount: 1);
        SetBox(output, anchorCount: 1, anchor: 0, cx: 100, cy: 100, width: 40, height: 40);
        SetScore(output, anchorCount: 1, anchor: 0, classIndex: CupIndex, score: 0.1f);

        Assert.Empty(YoloPostProcessor.Decode(output, ClassCount, 1, letterbox, 0.25, 0.45));
    }

    [Fact]
    public void Decode_ScoreEqualToMinConfidence_KeepsDetection()
    {
        var letterbox = Letterbox.Create(640, 640, 640);
        var output = NewOutput(anchorCount: 1);
        SetBox(output, anchorCount: 1, anchor: 0, cx: 100, cy: 100, width: 40, height: 40);
        SetScore(output, anchorCount: 1, anchor: 0, classIndex: CupIndex, score: 0.25f);

        Assert.Single(YoloPostProcessor.Decode(output, ClassCount, 1, letterbox, 0.25, 0.45));
    }

    [Fact]
    public void Decode_ClassCountAboveCocoTable_ThrowsArgumentOutOfRange()
    {
        var letterbox = Letterbox.Create(640, 640, 640);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            YoloPostProcessor.Decode(ReadOnlySpan<float>.Empty, CocoClassNames.Names.Count + 1, 1, letterbox, 0.25, 0.45));
    }

    [Fact]
    public void Decode_OverlappingBoxesOfSameClass_KeepsHighestScore()
    {
        var letterbox = Letterbox.Create(640, 640, 640);
        var output = NewOutput(anchorCount: 2);
        SetBox(output, anchorCount: 2, anchor: 0, cx: 200, cy: 200, width: 100, height: 100);
        SetScore(output, anchorCount: 2, anchor: 0, classIndex: CupIndex, score: 0.9f);
        SetBox(output, anchorCount: 2, anchor: 1, cx: 205, cy: 205, width: 100, height: 100);
        SetScore(output, anchorCount: 2, anchor: 1, classIndex: CupIndex, score: 0.8f);

        var detection = Assert.Single(YoloPostProcessor.Decode(output, ClassCount, 2, letterbox, 0.25, 0.45));

        Assert.Equal(0.9, detection.Confidence, 3);
    }

    [Fact]
    public void Decode_OverlapBelowIouThreshold_KeepsBothBoxesOfSameClass()
    {
        var letterbox = Letterbox.Create(640, 640, 640);
        var output = NewOutput(anchorCount: 2);
        SetBox(output, anchorCount: 2, anchor: 0, cx: 200, cy: 200, width: 100, height: 100);
        SetScore(output, anchorCount: 2, anchor: 0, classIndex: CupIndex, score: 0.9f);
        SetBox(output, anchorCount: 2, anchor: 1, cx: 260, cy: 200, width: 100, height: 100);
        SetScore(output, anchorCount: 2, anchor: 1, classIndex: CupIndex, score: 0.8f);

        var detections = YoloPostProcessor.Decode(output, ClassCount, 2, letterbox, 0.25, 0.45);

        Assert.Equal(2, detections.Count);
    }

    [Fact]
    public void Decode_OverlappingBoxesOfDifferentClasses_KeepsBoth()
    {
        var letterbox = Letterbox.Create(640, 640, 640);
        var output = NewOutput(anchorCount: 2);
        SetBox(output, anchorCount: 2, anchor: 0, cx: 200, cy: 200, width: 100, height: 100);
        SetScore(output, anchorCount: 2, anchor: 0, classIndex: CupIndex, score: 0.9f);
        SetBox(output, anchorCount: 2, anchor: 1, cx: 200, cy: 200, width: 100, height: 100);
        SetScore(output, anchorCount: 2, anchor: 1, classIndex: PottedPlantIndex, score: 0.7f);

        var detections = YoloPostProcessor.Decode(output, ClassCount, 2, letterbox, 0.25, 0.45);

        Assert.Equal(2, detections.Count);
        Assert.Equal("cup", detections[0].ClassName);
        Assert.Equal("potted plant", detections[1].ClassName);
    }

    [Fact]
    public void Decode_CupVaseAndPottedPlant_PolicyKeepsOnlyConfiguredClassesAboveThreshold()
    {
        var letterbox = Letterbox.Create(640, 640, 640);
        var vaseIndex = CocoClassNames.Names.ToList().IndexOf("vase");
        var output = NewOutput(anchorCount: 3);
        SetBox(output, anchorCount: 3, anchor: 0, cx: 100, cy: 100, width: 40, height: 40);
        SetScore(output, anchorCount: 3, anchor: 0, classIndex: CupIndex, score: 0.30f);
        SetBox(output, anchorCount: 3, anchor: 1, cx: 300, cy: 100, width: 40, height: 40);
        SetScore(output, anchorCount: 3, anchor: 1, classIndex: vaseIndex, score: 0.95f);
        SetBox(output, anchorCount: 3, anchor: 2, cx: 500, cy: 500, width: 40, height: 40);
        SetScore(output, anchorCount: 3, anchor: 2, classIndex: PottedPlantIndex, score: 0.15f);

        var raw = YoloPostProcessor.Decode(output, ClassCount, 3, letterbox, 0.1, 0.45);
        var policy = DetectionPolicy.Create(["potted plant", "cup"], 0.25).Value;
        var accepted = raw
            .Select(item => DomainDetection.Create(item.ClassName, item.Confidence, item.X, item.Y, item.Width, item.Height).Value)
            .Where(policy.Accepts)
            .Select(detection => detection.ClassName)
            .ToList();

        Assert.Equal(3, raw.Count);
        Assert.Equal(ExpectedAcceptedCup, accepted);
    }

    [Fact]
    public void IntersectionOverUnion_IdenticalAndDisjointBoxes_ReturnsOneAndZero()
    {
        var box = new RawDetection("cup", 0.5, 0, 0, 10, 10);
        var far = new RawDetection("cup", 0.5, 100, 100, 10, 10);

        Assert.Equal(1.0, YoloPostProcessor.IntersectionOverUnion(box, box), 6);
        Assert.Equal(0.0, YoloPostProcessor.IntersectionOverUnion(box, far), 6);
    }

    private static float[] NewOutput(int anchorCount) => new float[(4 + ClassCount) * anchorCount];

    private static void SetBox(float[] output, int anchorCount, int anchor, float cx, float cy, float width, float height)
    {
        output[anchor] = cx;
        output[anchorCount + anchor] = cy;
        output[2 * anchorCount + anchor] = width;
        output[3 * anchorCount + anchor] = height;
    }

    private static void SetScore(float[] output, int anchorCount, int anchor, int classIndex, float score) =>
        output[(4 + classIndex) * anchorCount + anchor] = score;
}
