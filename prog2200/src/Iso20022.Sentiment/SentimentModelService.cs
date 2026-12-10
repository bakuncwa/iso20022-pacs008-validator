using System.Diagnostics;
using Microsoft.ML;
using Microsoft.ML.Calibrators;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers;
using Iso20022.ModelRegistry;

namespace Iso20022.Sentiment;

/// <summary>
/// Sentiment model for card and payment comments: <see cref="TrainFromFile"/>, <see cref="Predict"/>,
/// <see cref="Retrain"/> (warm start from the original weights) and parameter comparison.
/// Featurizer and model are saved separately so retraining reuses the vocabulary and weights can be compared.
/// </summary>
/// <remarks>
/// Based on Microsoft Learn "Analyze sentiment using ML.NET" and "Re-train a model" (README references).
/// Public methods are serialized with a lock: PredictionEngine is not thread-safe.
/// With a <see cref="Registry"/>, every train, retrain and reset is versioned, archived and audited.
/// </remarks>
public sealed class SentimentModelService
{
    public const string FeaturizerFileName = "sentiment-featurizer.zip";
    public const string OriginalModelFileName = "sentiment-lbfgs-original.zip";
    public const string RetrainedModelFileName = "sentiment-lbfgs-retrained.zip";
    public const string FeedbackFileName = "sentiment-feedback.tsv";

    /// <summary>MODEL_VERSION.ModelType of this model.</summary>
    public const string ModelType = "SENTIMENT";

    public const int MaxCommentLength = 1000;
    public const float MinFeedbackWeight = 1f;
    public const float MaxFeedbackWeight = 100f;
    public const float DefaultFeedbackWeight = 25f;

    private const double TestFraction = 0.2;
    private const int CrossValidationFolds = 5;
    private const int LargestChangesShown = 15;

    /// <summary>Changes smaller than this are floating-point noise from the optimizer, not learning.</summary>
    private const float ChangeTolerance = 1e-6f;

    private readonly MLContext _mlContext;
    private readonly int _seed;
    private readonly FeedbackStore _feedback;
    private readonly Lock _gate = new();

    private PredictionEngine<SentimentData, SentimentPrediction>? _engine;
    private string _engineModelName = string.Empty;

    /// <param name="dataFilePath">Tab-separated file with a header row: Comment, Sentiment (1 = positive, 0 = negative).</param>
    /// <param name="modelDirectory">Folder for the saved featurizer, models and user feedback. Created if missing.</param>
    /// <param name="seed">Fixes the train/test split and cross-validation folds so results are repeatable.</param>
    public SentimentModelService(string dataFilePath, string modelDirectory, int seed = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelDirectory);

        DataFilePath = Path.GetFullPath(dataFilePath);
        ModelDirectory = Path.GetFullPath(modelDirectory);
        _seed = seed;
        _mlContext = new MLContext(seed);
        _feedback = new FeedbackStore(Path.Combine(ModelDirectory, FeedbackFileName));
    }

    public string DataFilePath { get; }

    public string ModelDirectory { get; }

    /// <summary>Optional model registry; null disables versioning.</summary>
    public ModelRegistryStore? Registry { get; init; }

    /// <summary>True once <see cref="TrainFromFile"/> has saved a featurizer and an original model.</summary>
    public bool IsTrained => File.Exists(FeaturizerPath) && File.Exists(OriginalModelPath);

    /// <summary>True when a retrained model exists; predictions then use it instead of the original.</summary>
    public bool IsRetrained => File.Exists(RetrainedModelPath);

    /// <summary>Number of comments the user has labelled since the model was last trained from the file.</summary>
    public int FeedbackCount
    {
        get
        {
            lock (_gate)
            {
                return _feedback.ReadAll().Count;
            }
        }
    }

    private string FeaturizerPath => Path.Combine(ModelDirectory, FeaturizerFileName);

    private string OriginalModelPath => Path.Combine(ModelDirectory, OriginalModelFileName);

    private string RetrainedModelPath => Path.Combine(ModelDirectory, RetrainedModelFileName);

    /// <summary>Train, evaluate and save the original model; discards any retrained model and feedback.</summary>
    public TrainingReport TrainFromFile()
    {
        lock (_gate)
        {
            var stopwatch = Stopwatch.StartNew();
            var (all, split) = LoadSplit();

            // Initialize: the featurizer learns the vocabulary from the training split only, so the test split stays unseen.
            var featurizerEstimator = SentimentPipeline.BuildFeaturizer(_mlContext);
            var trainer = SentimentPipeline.BuildTrainer(_mlContext);

            // Test: k-fold cross-validation of the full pipeline on the training split.
            var folds = _mlContext.BinaryClassification.CrossValidate(
                split.TrainSet, featurizerEstimator.Append(trainer), CrossValidationFolds, SentimentPipeline.LabelColumn, seed: _seed);
            var accuracies = folds.Select(f => f.Metrics.Accuracy).ToArray();
            var crossValidation = new CrossValidationSummary(
                CrossValidationFolds,
                accuracies.Average(),
                StandardDeviation(accuracies),
                folds.Average(f => f.Metrics.AreaUnderRocCurve));

            // Train on the whole training split.
            var featurizer = featurizerEstimator.Fit(split.TrainSet);
            var featurizedTrain = featurizer.Transform(split.TrainSet);
            var model = trainer.Fit(featurizedTrain);

            // Evaluate on the held-out test split.
            var testMetrics = Evaluate(featurizer, model, split.TestSet);

            Directory.CreateDirectory(ModelDirectory);
            _mlContext.Model.Save(featurizer, split.TrainSet.Schema, FeaturizerPath);
            _mlContext.Model.Save(model, featurizedTrain.Schema, OriginalModelPath);
            DeleteIfExists(RetrainedModelPath);
            _feedback.Clear();
            ResetEngine();

            var rows = _mlContext.Data.CreateEnumerable<SentimentData>(all, reuseRowObject: false).ToList();
            var report = new TrainingReport(
                DataFilePath,
                rows.Count,
                rows.Count(r => r.Sentiment),
                CountRows(split.TrainSet),
                CountRows(split.TestSet),
                model.Model.SubModel.Weights.Count,
                SentimentPipeline.AlgorithmName,
                crossValidation,
                testMetrics,
                stopwatch.Elapsed);

            var metrics = new Dictionary<string, double>(testMetrics.ToMetricValues(), StringComparer.Ordinal)
            {
                ["CvMeanAccuracy"] = crossValidation.MeanAccuracy,
                ["CvAccuracyStdDev"] = crossValidation.AccuracyStdDev,
                ["CvMeanAUC"] = crossValidation.MeanAreaUnderRocCurve,
            };
            var version = Register(AuditAction.Train, null, report.TrainRows, report.TestRows, metrics,
                SentimentReportText.Training(report), [FeaturizerPath, OriginalModelPath], $"{report.TotalRows:N0} rows");
            return report with { ModelVersion = version?.ModelVersion };
        }
    }

    /// <summary>Register the saved model if the registry has no active version (a model trained before versioning).</summary>
    public ModelVersionRecord? EnsureRegistered()
    {
        lock (_gate)
        {
            if (Registry is null || !IsTrained)
            {
                return null;
            }

            return Registry.GetActive(ModelType) ?? RegisterCurrent(AuditAction.Register, "saved model registered");
        }
    }

    /// <summary>Test-split metrics of the model currently used for predictions (retrained if there is one).</summary>
    public ModelMetrics EvaluateCurrentModel()
    {
        lock (_gate)
        {
            EnsureTrained();
            var featurizer = LoadFeaturizer();
            var model = LoadModel(IsRetrained ? RetrainedModelPath : OriginalModelPath);
            return Evaluate(featurizer, model, LoadSplit().Split.TestSet);
        }
    }

    /// <summary>Predict the sentiment of one comment with the current model.</summary>
    public SentimentResult Predict(string comment)
    {
        var text = ValidateComment(comment);
        lock (_gate)
        {
            EnsureTrained();
            if (_engine is null)
            {
                var useRetrained = IsRetrained;
                _engine = CreateEngine(LoadFeaturizer(), LoadModel(useRetrained ? RetrainedModelPath : OriginalModelPath));
                _engineModelName = useRetrained ? "Retrained" : "Original";
            }

            return ToResult(text, _engine.Predict(new SentimentData { Comment = text }), _engineModelName);
        }
    }

    /// <summary>Retrain with a labelled comment and compare original and retrained parameters.</summary>
    /// <remarks>
    /// Warm start from the original weights. Data: original training split plus all labelled comments, each
    /// weighted <paramref name="feedbackWeight"/>. Training on the comment alone would collapse the other weights.
    /// </remarks>
    public RetrainReport Retrain(string comment, bool isPositive, float feedbackWeight = DefaultFeedbackWeight)
    {
        var text = ValidateComment(comment);
        if (float.IsNaN(feedbackWeight) || feedbackWeight < MinFeedbackWeight || feedbackWeight > MaxFeedbackWeight)
        {
            throw new ArgumentOutOfRangeException(
                nameof(feedbackWeight), feedbackWeight, $"Feedback weight must be between {MinFeedbackWeight} and {MaxFeedbackWeight}.");
        }

        lock (_gate)
        {
            EnsureTrained();
            var stopwatch = Stopwatch.StartNew();

            // Load the saved data-prep pipeline and the original trained model, and extract its parameters.
            var featurizer = LoadFeaturizer();
            var originalModel = LoadModel(OriginalModelPath);
            LinearBinaryModelParameters originalParameters = originalModel.Model.SubModel;

            // New data: training split (weight 1) + all user feedback including this comment (weight = feedbackWeight).
            var (_, split) = LoadSplit();
            var feedback = _feedback.ReadAll().Append(new SentimentData { Comment = text, Sentiment = isPositive }).ToList();
            var rows = _mlContext.Data.CreateEnumerable<SentimentData>(split.TrainSet, reuseRowObject: false)
                .Select(r => new WeightedSentimentData { Comment = r.Comment, Label = r.Sentiment, Weight = 1f })
                .Concat(feedback.Select(r => new WeightedSentimentData { Comment = r.Comment, Label = r.Sentiment, Weight = feedbackWeight }))
                .ToList();

            // Apply the saved data-prep transforms (same vocabulary) and retrain from the original weights.
            var featurizedNewData = featurizer.Transform(_mlContext.Data.LoadFromEnumerable(rows));
            var retrainedModel = SentimentPipeline.BuildTrainer(_mlContext, SentimentPipeline.WeightColumn)
                .Fit(featurizedNewData, originalParameters);

            // Commit: save the retrained model, then record the feedback (only after the save succeeded).
            _mlContext.Model.Save(retrainedModel, featurizedNewData.Schema, RetrainedModelPath);
            _feedback.Append(text, isPositive);
            ResetEngine();

            var comparison = CompareParameters(
                originalParameters, retrainedModel.Model.SubModel, featurizedNewData.Schema[SentimentPipeline.FeaturesColumn]);
            var testSet = split.TestSet;

            var report = new RetrainReport(
                text,
                isPositive,
                feedbackWeight,
                feedback.Count,
                ToResult(text, CreateEngine(featurizer, originalModel).Predict(new SentimentData { Comment = text }), "Original"),
                ToResult(text, CreateEngine(featurizer, retrainedModel).Predict(new SentimentData { Comment = text }), "Retrained"),
                Evaluate(featurizer, originalModel, testSet),
                Evaluate(featurizer, retrainedModel, testSet),
                comparison,
                stopwatch.Elapsed);

            // Lineage: a retrained version always points at the original it was warm-started from.
            var active = Registry?.GetActive(ModelType);
            var parent = active?.ParentVersion ?? active?.ModelVersion;
            var version = Register(AuditAction.Retrain, parent, CountRows(split.TrainSet) + feedback.Count, CountRows(testSet),
                report.RetrainedTestMetrics.ToMetricValues(), SentimentReportText.Retraining(report, parent),
                [FeaturizerPath, RetrainedModelPath, _feedback.FilePath],
                $"{(isPositive ? "positive" : "negative")} label, weight {feedbackWeight:0.#}, {feedback.Count} labelled");
            return report with { ModelVersion = version?.ModelVersion };
        }
    }

    /// <summary>Discard the retrained model and all feedback; predictions go back to the original model.</summary>
    public void ResetToOriginal()
    {
        lock (_gate)
        {
            DeleteIfExists(RetrainedModelPath);
            _feedback.Clear();
            ResetEngine();

            if (Registry?.GetActive(ModelType) is { ParentVersion: { } original })
            {
                Registry.Activate(original, AuditAction.Reset, "retrained model discarded");
            }
            else if (Registry is not null && IsTrained)
            {
                RegisterCurrent(AuditAction.Reset, "retrained model discarded");
            }
        }
    }

    /// <summary>
    /// Score linear trainers on the same split. Linear regression (RMSE, R²) is scored on the 0/1 label with a
    /// 0.5 threshold for accuracy.
    /// </summary>
    public IReadOnlyList<TrainerScore> CompareTrainers()
    {
        lock (_gate)
        {
            var (_, split) = LoadSplit();
            var featurizer = SentimentPipeline.BuildFeaturizer(_mlContext).Fit(split.TrainSet);
            var train = featurizer.Transform(split.TrainSet);
            var test = featurizer.Transform(split.TestSet);
            var classifiers = _mlContext.BinaryClassification.Trainers;
            const string label = SentimentPipeline.LabelColumn;
            const string features = SentimentPipeline.FeaturesColumn;

            var candidates = new (string Name, IEstimator<ITransformer> Trainer, bool Selected)[]
            {
                (SentimentPipeline.AlgorithmName, SentimentPipeline.BuildTrainer(_mlContext), true),
                ("SDCA logistic regression", classifiers.SdcaLogisticRegression(new SdcaLogisticRegressionBinaryTrainer.Options
                    { LabelColumnName = label, FeatureColumnName = features, NumberOfThreads = 1 }), false),
                ("Averaged perceptron", classifiers.AveragedPerceptron(label, features), false),
                ("Linear SVM", classifiers.LinearSvm(label, features, numberOfIterations: 10), false),
            };

            var scores = new List<TrainerScore>();
            foreach (var (name, trainer, selected) in candidates)
            {
                var metrics = _mlContext.BinaryClassification.EvaluateNonCalibrated(trainer.Fit(train).Transform(test), label);
                scores.Add(new TrainerScore(name, "Binary classification", metrics.Accuracy, metrics.AreaUnderRocCurve, metrics.F1Score, null, null, selected));
            }

            // Linear regression (online gradient descent) on the label as a number 0 or 1.
            var regression = _mlContext.Transforms.Conversion.ConvertType("LabelValue", label, DataKind.Single)
                .Append(_mlContext.Regression.Trainers.OnlineGradientDescent("LabelValue", features));
            var regressionScored = regression.Fit(train).Transform(test);
            var regressionMetrics = _mlContext.Regression.Evaluate(regressionScored, "LabelValue");
            var regressionRows = _mlContext.Data.CreateEnumerable<RegressionScore>(regressionScored, reuseRowObject: false).ToList();
            var regressionAccuracy = regressionRows.Count(r => r.Score >= 0.5f == r.Label >= 0.5f) / (double)regressionRows.Count;
            scores.Add(new TrainerScore(
                "Online gradient descent (linear regression on 0/1)", "Regression", regressionAccuracy,
                null, null, regressionMetrics.RootMeanSquaredError, regressionMetrics.RSquared, false));

            return scores;
        }
    }

    private ModelVersionRecord? Register(string action, string? parent, int trainRows, int testRows,
        IReadOnlyDictionary<string, double> metrics, string report, string[] artifacts, string detail) =>
        Registry?.Register(new NewModelVersion(ModelType, action, parent, SentimentPipeline.AlgorithmName, DataFilePath, trainRows, testRows,
            metrics, report, artifacts.Where(File.Exists).ToList(), detail));

    /// <summary>Evaluate and register the model currently used for predictions (caller holds the lock).</summary>
    private ModelVersionRecord? RegisterCurrent(string action, string detail)
    {
        var split = LoadSplit().Split;
        var path = IsRetrained ? RetrainedModelPath : OriginalModelPath;
        var metrics = Evaluate(LoadFeaturizer(), LoadModel(path), split.TestSet);
        return Register(action, null, CountRows(split.TrainSet), CountRows(split.TestSet), metrics.ToMetricValues(),
            SentimentReportText.Metrics("Test split", metrics), [FeaturizerPath, path, _feedback.FilePath], detail);
    }

    private static string ValidateComment(string comment)
    {
        var text = FeedbackStore.Sanitize(comment ?? string.Empty);
        if (text.Length == 0)
        {
            throw new ArgumentException("Enter a comment.", nameof(comment));
        }

        if (text.Length > MaxCommentLength)
        {
            throw new ArgumentException($"Comments are limited to {MaxCommentLength} characters (this one has {text.Length}).", nameof(comment));
        }

        if (!text.Any(char.IsLetter))
        {
            throw new ArgumentException("The comment needs at least one word.", nameof(comment));
        }

        return text;
    }

    private (IDataView All, DataOperationsCatalog.TrainTestData Split) LoadSplit()
    {
        if (!File.Exists(DataFilePath))
        {
            throw new FileNotFoundException("The sentiment data file was not found.", DataFilePath);
        }

        // Quoting is off: some comments contain unbalanced double quotes.
        var all = _mlContext.Data.LoadFromTextFile<SentimentData>(DataFilePath, separatorChar: '\t', hasHeader: true, allowQuoting: false);
        if (CountRows(all) == 0)
        {
            throw new InvalidDataException($"The data file '{DataFilePath}' has no rows.");
        }

        return (all, _mlContext.Data.TrainTestSplit(all, TestFraction, seed: _seed));
    }

    private ModelMetrics Evaluate(ITransformer featurizer, ITransformer model, IDataView testSet)
    {
        var metrics = _mlContext.BinaryClassification.Evaluate(model.Transform(featurizer.Transform(testSet)), SentimentPipeline.LabelColumn);
        return new ModelMetrics(
            metrics.Accuracy,
            metrics.AreaUnderRocCurve,
            metrics.F1Score,
            metrics.LogLoss,
            metrics.PositivePrecision,
            metrics.PositiveRecall,
            metrics.NegativePrecision,
            metrics.NegativeRecall,
            metrics.ConfusionMatrix.GetFormattedConfusionTable().Replace("Confusion table", "Confusion matrix", StringComparison.Ordinal));
    }

    private static ParameterComparison CompareParameters(
        LinearBinaryModelParameters original, LinearBinaryModelParameters retrained, DataViewSchema.Column featuresColumn)
    {
        var before = original.Weights;
        var after = retrained.Weights;
        if (before.Count != after.Count)
        {
            throw new InvalidOperationException($"Weight counts differ ({before.Count} vs {after.Count}); the models do not share a featurizer.");
        }

        var slotNames = default(VBuffer<ReadOnlyMemory<char>>);
        if (featuresColumn.HasSlotNames())
        {
            featuresColumn.GetSlotNames(ref slotNames);
        }

        var names = slotNames.Length == before.Count ? slotNames.DenseValues().Select(n => n.ToString()).ToArray() : null;

        var changed = 0;
        var sumOfSquares = 0d;
        var maxChange = 0d;
        for (var i = 0; i < before.Count; i++)
        {
            var change = Math.Abs((double)after[i] - before[i]);
            if (change > ChangeTolerance)
            {
                changed++;
            }

            sumOfSquares += change * change;
            maxChange = Math.Max(maxChange, change);
        }

        var largest = Enumerable.Range(0, before.Count)
            .OrderByDescending(i => Math.Abs(after[i] - before[i]))
            .Take(LargestChangesShown)
            .Select(i => new WeightChange(i, names is null ? $"feature #{i}" : FeatureNames.Describe(names[i]), before[i], after[i]))
            .ToList();

        return new ParameterComparison(original.Bias, retrained.Bias, before.Count, changed, maxChange, Math.Sqrt(sumOfSquares), largest);
    }

    private PredictionEngine<SentimentData, SentimentPrediction> CreateEngine(ITransformer featurizer, ITransformer model) =>
        _mlContext.Model.CreatePredictionEngine<SentimentData, SentimentPrediction>(new TransformerChain<ITransformer>(featurizer, model));

    private static SentimentResult ToResult(string comment, SentimentPrediction prediction, string modelName) =>
        new(comment, prediction.IsPositive, prediction.Probability, prediction.Score, modelName);

    private ITransformer LoadFeaturizer() => _mlContext.Model.Load(FeaturizerPath, out _);

    private BinaryPredictionTransformer<CalibratedModelParametersBase<LinearBinaryModelParameters, PlattCalibrator>> LoadModel(string path) =>
        _mlContext.Model.Load(path, out _) as BinaryPredictionTransformer<CalibratedModelParametersBase<LinearBinaryModelParameters, PlattCalibrator>>
        ?? throw new InvalidDataException($"'{path}' is not a calibrated linear binary model. Train the model again.");

    private void EnsureTrained()
    {
        if (!IsTrained)
        {
            throw new InvalidOperationException("No trained model yet. Train the model from the data file first.");
        }
    }

    private void ResetEngine()
    {
        _engine?.Dispose();
        _engine = null;
        _engineModelName = string.Empty;
    }

    private static int CountRows(IDataView data)
    {
        if (data.GetRowCount() is { } known)
        {
            return (int)known;
        }

        var count = 0;
        using var cursor = data.GetRowCursor([]);
        while (cursor.MoveNext())
        {
            count++;
        }

        return count;
    }

    private static double StandardDeviation(IReadOnlyCollection<double> values)
    {
        var mean = values.Average();
        return Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / values.Count);
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
