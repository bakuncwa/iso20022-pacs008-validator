using System.Diagnostics;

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
    TimeSpan Duration);

/// <summary>Export → guardrails → models and monitor on clean rows → settlement checks.</summary>
public sealed class CardMonitorService
{
    private readonly CardDataPaths _paths;

    public CardMonitorService(CardDataPaths paths) => _paths = paths ?? throw new ArgumentNullException(nameof(paths));

    public CardModels Models { get; init; } = new();

    public MerchantDayMonitor Monitor { get; init; } = new();

    public GuardrailResult CheckExport() => CardGuardrails.Apply(CardExportReader.Read(_paths.Export));

    public CardRunReport Run()
    {
        var timer = Stopwatch.StartNew();
        var guardrails = CheckExport();
        var truth = GroundTruth.Read(_paths.GroundTruth);
        var (anomaly, decline, scores) = Models.Run(guardrails.Clean, truth.Scenarios);
        var merchantDays = Monitor.Evaluate(guardrails.Clean);
        var settlements = CheckSettlements();
        return new CardRunReport(guardrails, anomaly, decline, scores, merchantDays, settlements, timer.Elapsed);
    }

    public IReadOnlyList<SettlementCheck> CheckSettlements()
    {
        var validator = SettlementValidator.Load(_paths.SchemaDirectory, _paths.SourceBics, _paths.DestinationBics);
        return Directory.EnumerateFiles(_paths.SettlementDirectory, "*.xml").Order(StringComparer.Ordinal).Select(validator.Validate).ToList();
    }
}
