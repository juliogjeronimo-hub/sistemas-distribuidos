namespace AgroLens.Vision.Domain.Analyses;

public enum AnalysisFailureStage
{
    Load = 0,
    Decode,
    Detect,
    Ocr,
}
