using Microsoft.ML;
using Microsoft.ML.Data;

namespace Iso20022.Cards;

public sealed record TransactionScore(CardTransaction Transaction, double AnomalyScore, bool Flagged, double BankDeclineProbability, string? Scenario);

/// <param name="Threshold">Score at the baseline quantile; scores above it are flagged for review.</param>
/// <param name="Auc">Ranking quality of the score against scenario labels (outage, card testing) on the scored period.</param>
/// <param name="DetectionRate">Share of scenario attempts flagged.</param>
/// <param name="FalseFlagRate">Share of unlabelled attempts flagged in the scored period.</param>
public sealed record AnomalyReport(int TrainRows, int ScoredRows, double Threshold, double Auc, double DetectionRate, double FalseFlagRate, int Flagged);

/// <summary>Model-expected (sum of probabilities) against observed issuer declines for a group of attempts.</summary>
public sealed record ExpectedDeclines(string Group, int Attempts, double Expected, int Observed);

/// <param name="BaselineAccuracy">Accuracy of always predicting "no decline" on the test split.</param>
/// <param name="Scenarios">Expected against observed declines per scenario: a large excess marks abnormal decline traffic.</param>
public sealed record DeclineReport(
    int TrainRows, int TestRows, double TestDeclineRate, double Accuracy, double Auc, double F1, double LogLoss,
    double PositivePrecision, double PositiveRecall, double BaselineAccuracy, IReadOnlyList<ExpectedDeclines> Scenarios);

/// <summary>
/// Transaction-level models on clean DB/PA attempts.
/// Anomaly: randomized PCA (unsupervised; Halko, Martinsson &amp; Tropp, 2011), trained on the baseline period without
/// scenario rows; the score is the reconstruction error, the threshold a high baseline quantile.
/// Bank decline: L-BFGS logistic regression, label = 800.100.* (issuer decline), features known before authorisation
/// (the return code, result and outcome class are excluded), split by time; scenario rows are excluded from training
/// and evaluation and reported as expected against observed declines.
/// </summary>
public sealed class CardModels
{
    private readonly int _seed;

    public CardModels(int seed = 2026) => _seed = seed;

    /// <summary>Days from the first attempt that form the baseline (anomaly training, monitor baseline).</summary>
    public int BaselineDays { get; init; } = 14;

    /// <summary>Days from the first attempt used to train the decline model; later days are the test split.</summary>
    public int DeclineTrainDays { get; init; } = 21;

    public double ThresholdQuantile { get; init; } = 0.99;

    public int PcaRank { get; init; } = 8;

    public static bool IsAnomalyScenario(string? scenario) =>
        scenario is not null && (scenario.StartsWith("S1", StringComparison.Ordinal) || scenario.StartsWith("S2", StringComparison.Ordinal));

    public const string AnomalyModelFileName = "card-anomaly-pca.zip";
    public const string DeclineModelFileName = "card-decline-lbfgs.zip";
    public const string AlgorithmName = "Randomized PCA; L-BFGS logistic regression";

    /// <param name="saveDirectory">When set, both trained pipelines are saved there for archiving.</param>
    public (AnomalyReport Anomaly, DeclineReport Decline, IReadOnlyList<TransactionScore> Scores) Run(
        IReadOnlyList<CardTransaction> clean, IReadOnlyDictionary<string, string> scenarios, string? saveDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(clean);
        ArgumentNullException.ThrowIfNull(scenarios);

        var attempts = clean.Where(t => t.IsAuthorisation).OrderBy(t => t.RequestTimestamp).ThenBy(t => t.LineNumber).ToList();
        if (attempts.Count == 0)
        {
            throw new InvalidOperationException("No DB/PA attempts to score.");
        }

        var start = attempts[0].RequestTimestamp!.Value.Date;
        var baselineEnd = start.AddDays(BaselineDays);
        var declineEnd = start.AddDays(DeclineTrainDays);
        string? ScenarioOf(CardTransaction t) => scenarios.GetValueOrDefault(t.UniqueId);

        var features = FeatureBuilder.Build(attempts, t => t.Outcome == OutcomeClass.BankDecline);
        var ml = new MLContext(_seed);

        var (anomalyScores, anomaly) = RunAnomaly(ml, attempts, features, baselineEnd, ScenarioOf, saveDirectory);
        var (probabilities, decline) = RunDecline(ml, attempts, features, declineEnd, ScenarioOf, saveDirectory);

        decline = decline with
        {
            Scenarios = attempts.Select((t, i) => (Scenario: ScenarioOf(t), t, P: probabilities[i]))
                .Where(x => x.Scenario is not null)
                .GroupBy(x => x.Scenario!)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new ExpectedDeclines(g.Key, g.Count(), g.Sum(x => x.P), g.Count(x => x.t.Outcome == OutcomeClass.BankDecline)))
                .ToList(),
        };
        var scores = attempts.Select((t, i) => new TransactionScore(t, anomalyScores[i], anomalyScores[i] > anomaly.Threshold, probabilities[i], ScenarioOf(t)))
            .ToList();
        return (anomaly, decline, scores);
    }

    private (double[] Scores, AnomalyReport Report) RunAnomaly(MLContext ml, List<CardTransaction> attempts, List<PaymentFeatures> features,
        DateTime baselineEnd, Func<CardTransaction, string?> scenarioOf, string? saveDirectory)
    {
        var trainIndex = Enumerable.Range(0, attempts.Count)
            .Where(i => attempts[i].RequestTimestamp < baselineEnd && scenarioOf(attempts[i]) is null).ToList();

        var categorical = FeatureBuilder.Categorical.Append(nameof(PaymentFeatures.Outcome)).ToArray();
        var pipeline = Featurizer(ml, categorical)
            .Append(ml.AnomalyDetection.Trainers.RandomizedPca(featureColumnName: "Features", rank: PcaRank, ensureZeroMean: true, seed: _seed));
        var trainData = ml.Data.LoadFromEnumerable(trainIndex.Select(i => features[i]));
        var model = pipeline.Fit(trainData);
        Save(ml, model, trainData, saveDirectory, AnomalyModelFileName);
        var scores = ml.Data.CreateEnumerable<ScoreOutput>(model.Transform(ml.Data.LoadFromEnumerable(features)), reuseRowObject: false)
            .Select(o => (double)o.Score).ToArray();

        var threshold = Ranking.Quantile(trainIndex.Select(i => scores[i]), ThresholdQuantile);
        var scored = Enumerable.Range(0, attempts.Count).Where(i => attempts[i].RequestTimestamp >= baselineEnd).ToList();
        var labels = scored.Select(i => IsAnomalyScenario(scenarioOf(attempts[i]))).ToList();
        var positives = scored.Where((_, k) => labels[k]).ToList();
        var negatives = scored.Where((_, k) => !labels[k]).ToList();

        var report = new AnomalyReport(
            trainIndex.Count,
            scored.Count,
            threshold,
            Ranking.Auc(scored.Select(i => scores[i]).ToList(), labels),
            positives.Count == 0 ? double.NaN : positives.Count(i => scores[i] > threshold) / (double)positives.Count,
            negatives.Count == 0 ? double.NaN : negatives.Count(i => scores[i] > threshold) / (double)negatives.Count,
            scores.Count(s => s > threshold));
        return (scores, report);
    }

    private (double[] Probabilities, DeclineReport Report) RunDecline(MLContext ml, List<CardTransaction> attempts, List<PaymentFeatures> features,
        DateTime trainEnd, Func<CardTransaction, string?> scenarioOf, string? saveDirectory)
    {
        var normal = Enumerable.Range(0, attempts.Count).Where(i => scenarioOf(attempts[i]) is null).ToList();
        var train = normal.Where(i => attempts[i].RequestTimestamp < trainEnd).Select(i => features[i]).ToList();
        var test = normal.Where(i => attempts[i].RequestTimestamp >= trainEnd).Select(i => features[i]).ToList();
        if (train.Count == 0 || test.Count == 0 || train.All(f => f.Label) || train.All(f => !f.Label))
        {
            throw new InvalidOperationException("The decline split needs both classes in training and a non-empty test period.");
        }

        var pipeline = Featurizer(ml, FeatureBuilder.Categorical)
            .Append(ml.BinaryClassification.Trainers.LbfgsLogisticRegression(labelColumnName: "Label", featureColumnName: "Features", l2Regularization: 1f));
        var trainData = ml.Data.LoadFromEnumerable(train);
        var model = pipeline.Fit(trainData);
        Save(ml, model, trainData, saveDirectory, DeclineModelFileName);

        var metrics = ml.BinaryClassification.Evaluate(model.Transform(ml.Data.LoadFromEnumerable(test)));
        var probabilities = ml.Data.CreateEnumerable<ProbabilityOutput>(model.Transform(ml.Data.LoadFromEnumerable(features)), reuseRowObject: false)
            .Select(o => (double)o.Probability).ToArray();
        var declineRate = test.Count(f => f.Label) / (double)test.Count;

        var report = new DeclineReport(train.Count, test.Count, declineRate, metrics.Accuracy, metrics.AreaUnderRocCurve, metrics.F1Score,
            metrics.LogLoss, metrics.PositivePrecision, metrics.PositiveRecall, 1 - declineRate, []);
        return (probabilities, report);
    }

    private static void Save(MLContext ml, ITransformer model, IDataView data, string? directory, string fileName)
    {
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
            ml.Model.Save(model, data.Schema, Path.Combine(directory, fileName));
        }
    }

    private static IEstimator<ITransformer> Featurizer(MLContext ml, string[] categorical)
    {
        var encoded = categorical.Select(c => c + "Encoded").ToArray();
        return ml.Transforms.Categorical.OneHotEncoding(categorical.Select((c, i) => new InputOutputColumnPair(encoded[i], c)).ToArray())
            .Append(ml.Transforms.Concatenate("Features", FeatureBuilder.Numeric.Concat(encoded).ToArray()))
            .Append(ml.Transforms.NormalizeMinMax("Features"));
    }
}
