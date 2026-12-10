using System.Text;

namespace Iso20022.Sentiment;

/// <summary>Plain-text reports shown in the client and stored with each registered model version.</summary>
public static class SentimentReportText
{
    public static string Training(TrainingReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var cv = report.CrossValidation;
        return new StringBuilder()
            .AppendLine($"Data        : {Path.GetFileName(report.DataFilePath)}")
            .AppendLine($"Rows        : {report.TotalRows:N0} ({report.PositiveRows:N0} positive, {report.TotalRows - report.PositiveRows:N0} negative)")
            .AppendLine($"Split       : {report.TrainRows:N0} train / {report.TestRows:N0} test")
            .AppendLine($"Algorithm   : {report.Algorithm}")
            .AppendLine($"Features    : {report.FeatureCount:N0}")
            .AppendLine($"Time        : {report.Duration.TotalSeconds:F1} s")
            .AppendLine($"{cv.Folds}-fold CV   : {cv.MeanAccuracy:P1} ± {cv.AccuracyStdDev:P1}; AUC {cv.MeanAreaUnderRocCurve:F3}")
            .AppendLine()
            .Append(Metrics("Test split", report.TestMetrics))
            .ToString();
    }

    public static string Retraining(RetrainReport report, string? parentVersion)
    {
        ArgumentNullException.ThrowIfNull(report);
        return new StringBuilder()
            .AppendLine($"Warm start  : {parentVersion ?? "original model"}")
            .AppendLine($"Labelled    : {report.FeedbackCount:N0} (weight {report.FeedbackWeight:0.#})")
            .AppendLine($"Weights     : {report.Parameters.ChangedWeightCount:N0} of {report.Parameters.WeightCount:N0} changed")
            .AppendLine($"Time        : {report.Duration.TotalSeconds:F1} s")
            .AppendLine()
            .Append(Metrics("Test split", report.RetrainedTestMetrics))
            .ToString();
    }

    public static string Metrics(string title, ModelMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        return new StringBuilder()
            .AppendLine(title)
            .AppendLine($"  Accuracy  : {metrics.Accuracy:P1}")
            .AppendLine($"  AUC       : {metrics.AreaUnderRocCurve:F3}")
            .AppendLine($"  F1        : {metrics.F1Score:F3}")
            .AppendLine($"  Log-loss  : {metrics.LogLoss:F3}")
            .AppendLine($"  Precision : positive {metrics.PositivePrecision:F3}, negative {metrics.NegativePrecision:F3}")
            .AppendLine($"  Recall    : positive {metrics.PositiveRecall:F3}, negative {metrics.NegativeRecall:F3}")
            .AppendLine()
            .Append(metrics.ConfusionMatrix)
            .ToString();
    }
}
