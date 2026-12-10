using Microsoft.ML.Data;

namespace Iso20022.Sentiment;

/// <summary>One row of the labelled data file: a review comment and its sentiment (1 = positive, 0 = negative).</summary>
public sealed class SentimentData
{
    [LoadColumn(0)]
    public string Comment { get; set; } = string.Empty;

    [LoadColumn(1)]
    [ColumnName(SentimentPipeline.LabelColumn)]
    public bool Sentiment { get; set; }
}

/// <summary>A training row with an example weight, used when retraining with the user's own labelled comments.</summary>
internal sealed class WeightedSentimentData
{
    public string Comment { get; set; } = string.Empty;

    public bool Label { get; set; }

    public float Weight { get; set; }
}

/// <summary>What the model returns for one comment.</summary>
internal sealed class SentimentPrediction
{
    [ColumnName("PredictedLabel")]
    public bool IsPositive { get; set; }

    /// <summary>Calibrated probability that the comment is positive (0 to 1).</summary>
    public float Probability { get; set; }

    /// <summary>Raw linear score before calibration (bias + weights · features).</summary>
    public float Score { get; set; }
}

/// <summary>Label and score of a linear regression, used only to compare a regression trainer with the classifiers.</summary>
internal sealed class RegressionScore
{
    [ColumnName("LabelValue")]
    public float Label { get; set; }

    public float Score { get; set; }
}
