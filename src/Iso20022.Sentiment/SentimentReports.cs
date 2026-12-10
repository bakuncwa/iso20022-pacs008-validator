namespace Iso20022.Sentiment;

/// <summary>Classification metrics on the held-out test split.</summary>
public sealed record ModelMetrics(
    double Accuracy,
    double AreaUnderRocCurve,
    double F1Score,
    double LogLoss,
    double PositivePrecision,
    double PositiveRecall,
    double NegativePrecision,
    double NegativeRecall,
    string ConfusionMatrix);

/// <summary>Mean and standard deviation of k-fold cross-validation on the training split.</summary>
public sealed record CrossValidationSummary(int Folds, double MeanAccuracy, double AccuracyStdDev, double MeanAreaUnderRocCurve);

/// <summary>Result of initializing, training and evaluating the model from the data file (Part A).</summary>
public sealed record TrainingReport(
    string DataFilePath,
    int TotalRows,
    int PositiveRows,
    int TrainRows,
    int TestRows,
    int FeatureCount,
    string Algorithm,
    CrossValidationSummary CrossValidation,
    ModelMetrics TestMetrics,
    TimeSpan Duration);

/// <summary>One candidate trainer's score on the same train/test split, to justify the algorithm choice.</summary>
public sealed record TrainerScore(
    string Trainer,
    string Task,
    double Accuracy,
    double? AreaUnderRocCurve,
    double? F1Score,
    double? RootMeanSquaredError,
    double? RSquared,
    bool IsSelected);

/// <summary>A prediction for one comment.</summary>
public sealed record SentimentResult(string Comment, bool IsPositive, float Probability, float Score, string ModelName)
{
    public string Label => IsPositive ? "Positive" : "Negative";

    /// <summary>Probability of the predicted label (0.5 to 1).</summary>
    public float Certainty => IsPositive ? Probability : 1f - Probability;
}

/// <summary>How one model weight moved during retraining.</summary>
public sealed record WeightChange(int Index, string Feature, float Original, float Retrained)
{
    public float Change => Retrained - Original;
}

/// <summary>Comparison of the original and retrained model parameters.</summary>
public sealed record ParameterComparison(
    float OriginalBias,
    float RetrainedBias,
    int WeightCount,
    int ChangedWeightCount,
    double MaxAbsoluteChange,
    double L2NormOfChange,
    IReadOnlyList<WeightChange> LargestChanges)
{
    public float BiasChange => RetrainedBias - OriginalBias;

    public bool ParametersDiffer => ChangedWeightCount > 0 || BiasChange != 0f;
}

/// <summary>Result of retraining the model with a comment the user labelled (Part B).</summary>
public sealed record RetrainReport(
    string Comment,
    bool UserLabelIsPositive,
    float FeedbackWeight,
    int FeedbackCount,
    SentimentResult OriginalPrediction,
    SentimentResult RetrainedPrediction,
    ModelMetrics OriginalTestMetrics,
    ModelMetrics RetrainedTestMetrics,
    ParameterComparison Parameters,
    TimeSpan Duration);
