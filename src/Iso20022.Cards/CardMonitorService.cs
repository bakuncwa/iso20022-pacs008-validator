using System.Diagnostics;
using Iso20022.ModelRegistry;

namespace Iso20022.Cards;

/// <summary>File locations; <see cref="FromDirectory"/> expects the layout copied to CardData/ by the project.</summary>
public sealed record CardDataPaths(
    string Export, string GroundTruth, string SourceBics, string DestinationBics, string SettlementDirectory, string SchemaDirectory)
{
    public static CardDataPaths FromDirectory(string directory) => new(
        Path.Combine(directory, "card_transactions_raw.csv"),
        Path.Combine(directory, "card_ground_truth.csv"),
        Path.Combine(directory, "bics_source.csv"),
        Path.Combine(directory, "bics_destination.csv"),
        Path.Combine(directory, "card_settlements"),
        Path.Combine(directory, "schemas"));

    public static CardDataPaths Default => FromDirectory(Path.Combine(AppContext.BaseDirectory, "CardData"));
}

public sealed record GroundTruth(IReadOnlyList<(int LineNumber, string CheckId)> Defects, IReadOnlyDictionary<string, string> Scenarios)
{
    public static GroundTruth Read(string path)
    {
        var defects = new List<(int, string)>();
        var scenarios = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var fields in File.ReadLines(path).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(';')))
        {
            if (fields[2] == "DEFECT")
            {
                defects.Add((int.Parse(fields[0], System.Globalization.CultureInfo.InvariantCulture), fields[3]));
            }
            else
            {
                scenarios[fields[1]] = fields[3];
            }
        }

        return new GroundTruth(defects, scenarios);
    }
}

public sealed record CardRunReport(
    GuardrailResult Guardrails,
    AnomalyReport Anomaly,
    DeclineReport Decline,
    IReadOnlyList<TransactionScore> Scores,
    IReadOnlyList<MerchantDayRate> MerchantDays,
    IReadOnlyList<SettlementCheck> Settlements,
    TimeSpan Duration)
{
    /// <summary>Registered version, when the service has a model registry.</summary>
    public string? ModelVersion { get; init; }
}

/// <summary>Export → guardrails → models and monitor on clean rows → settlement checks.</summary>
/// <remarks>With a <see cref="Registry"/>, each run is registered as a version with both models archived.</remarks>
public sealed class CardMonitorService
{
    /// <summary>MODEL_VERSION.ModelType of the card models.</summary>
    public const string ModelType = "CARD";

    private readonly CardDataPaths _paths;

    public CardMonitorService(CardDataPaths paths) => _paths = paths ?? throw new ArgumentNullException(nameof(paths));

    public CardModels Models { get; init; } = new();

    public MerchantDayMonitor Monitor { get; init; } = new();

    /// <summary>Optional model registry; null disables versioning.</summary>
    public ModelRegistryStore? Registry { get; init; }

    public GuardrailResult CheckExport() => CardGuardrails.Apply(CardExportReader.Read(_paths.Export));

    public CardRunReport Run()
    {
        var timer = Stopwatch.StartNew();
        var guardrails = CheckExport();
        var truth = GroundTruth.Read(_paths.GroundTruth);
        var staging = Registry is null ? null : Path.Combine(Path.GetTempPath(), "iso20022-card-models", Guid.NewGuid().ToString("N"));
        try
        {
            var (anomaly, decline, scores) = Models.Run(guardrails.Clean, truth.Scenarios, staging);
            var merchantDays = Monitor.Evaluate(guardrails.Clean);
            var settlements = CheckSettlements();
            var report = new CardRunReport(guardrails, anomaly, decline, scores, merchantDays, settlements, timer.Elapsed);
            return staging is null ? report : report with { ModelVersion = Register(report, staging).ModelVersion };
        }
        finally
        {
            if (staging is not null && Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    /// <summary>Metric names as stored in MODEL_EVALUATION.</summary>
    public static IReadOnlyDictionary<string, double> MetricValues(CardRunReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var a = report.Anomaly;
        var d = report.Decline;
        return new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["Anomaly.AUC"] = a.Auc,
            ["Anomaly.DetectionRate"] = a.DetectionRate,
            ["Anomaly.FalseFlagRate"] = a.FalseFlagRate,
            ["Anomaly.Threshold"] = a.Threshold,
            ["Anomaly.Flagged"] = a.Flagged,
            ["Decline.AUC"] = d.Auc,
            ["Decline.Accuracy"] = d.Accuracy,
            ["Decline.F1"] = d.F1,
            ["Decline.LogLoss"] = d.LogLoss,
            ["Decline.Precision"] = d.PositivePrecision,
            ["Decline.Recall"] = d.PositiveRecall,
            ["Guardrails.Quarantined"] = report.Guardrails.Quarantined.Count,
            ["Monitor.Alerts"] = report.MerchantDays.Count(m => m.Alert),
            ["Settlements.Rejected"] = report.Settlements.Count(s => !s.Accepted),
        };
    }

    private ModelVersionRecord Register(CardRunReport report, string staging) =>
        Registry!.Register(new NewModelVersion(
            ModelType,
            AuditAction.Run,
            null,
            CardModels.AlgorithmName,
            _paths.Export,
            report.Decline.TrainRows,
            report.Decline.TestRows,
            MetricValues(report),
            CardReportText.Format(report),
            [Path.Combine(staging, CardModels.AnomalyModelFileName), Path.Combine(staging, CardModels.DeclineModelFileName)],
            $"{report.Guardrails.Clean.Count:N0} clean rows"));

    public IReadOnlyList<SettlementCheck> CheckSettlements()
    {
        var validator = SettlementValidator.Load(_paths.SchemaDirectory, _paths.SourceBics, _paths.DestinationBics);
        return Directory.EnumerateFiles(_paths.SettlementDirectory, "*.xml").Order(StringComparer.Ordinal).Select(validator.Validate).ToList();
    }
}
