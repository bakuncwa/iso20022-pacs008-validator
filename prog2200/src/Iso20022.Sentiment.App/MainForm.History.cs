using System.Globalization;
using System.Text;
using Iso20022.Cards;
using Iso20022.ModelRegistry;

namespace Iso20022.Sentiment.App;

/// <summary>
/// Model history on both pages: the version list and audit trail come from <see cref="ModelRegistryStore"/>;
/// selecting a version shows the metrics and report stored when it was registered.
/// </summary>
public partial class MainForm
{
    private readonly ModelRegistryStore _registry = new(Path.Combine(AppContext.BaseDirectory, "Registry"));

    private CardRunReport? _lastCardRun;

    /// <summary>Combo item: version id, local creation time, active marker.</summary>
    private sealed record VersionItem(ModelVersionRecord Record)
    {
        public override string ToString() =>
            $"{Record.ModelVersion}  {Record.CreatedAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture)}" +
            (Record.IsActive ? "  (active)" : string.Empty);
    }

    private void ConfigureHistoryGrids()
    {
        AddColumns(dgvSentimentHistory, ("Time", 110), ("Version", 95), ("Action", 70), ("Accuracy", 65), ("AUC", 55), ("Detail", 170));
        AddColumns(dgvCardHistory, ("Time", 110), ("Version", 70), ("Action", 70), ("Anomaly AUC", 80), ("Decline AUC", 80), ("Detail", 160));
        dgvSentimentHistory.CellDoubleClick += (_, e) => SelectFromHistory(dgvSentimentHistory, e.RowIndex, cboSentimentVersion, ShowSentimentVersion);
        dgvCardHistory.CellDoubleClick += (_, e) => SelectFromHistory(dgvCardHistory, e.RowIndex, cboCardVersion, ShowCardVersion);
    }

    private void cboSentimentVersion_SelectionChangeCommitted(object? sender, EventArgs e)
    {
        if (cboSentimentVersion.SelectedItem is VersionItem item)
        {
            ShowSentimentVersion(item.Record);
        }
    }

    private void cboCardVersion_SelectionChangeCommitted(object? sender, EventArgs e)
    {
        if (cboCardVersion.SelectedItem is VersionItem item)
        {
            ShowCardVersion(item.Record);
        }
    }

    /// <summary>Reload the sentiment version list and audit trail; selects the active version.</summary>
    private void RefreshSentimentHistory() =>
        RefreshHistory(SentimentModelService.ModelType, cboSentimentVersion, dgvSentimentHistory, "Accuracy", "AUC", "P1", "F3");

    private void RefreshCardHistory() =>
        RefreshHistory(CardMonitorService.ModelType, cboCardVersion, dgvCardHistory, "Anomaly.AUC", "Decline.AUC", "F3", "F3");

    private void RefreshHistory(string modelType, ComboBox combo, DataGridView grid, string metricA, string metricB, string formatA, string formatB)
    {
        var versions = _registry.GetVersions(modelType);
        combo.BeginUpdate();
        combo.Items.Clear();
        foreach (var version in versions)
        {
            combo.Items.Add(new VersionItem(version));
        }

        combo.SelectedIndex = versions.ToList().FindIndex(v => v.IsActive);
        combo.EndUpdate();

        var metrics = versions.ToDictionary(v => v.ModelVersion, v => _registry.GetMetrics(v.ModelVersion), StringComparer.Ordinal);
        string Metric(string version, string name, string format) =>
            metrics.GetValueOrDefault(version)?.GetValueOrDefault(name, double.NaN) is { } v && double.IsFinite(v)
                ? v.ToString(format, CultureInfo.CurrentCulture)
                : NoValue;

        grid.Rows.Clear();
        foreach (var entry in _registry.GetAuditTrail(modelType))
        {
            grid.Rows.Add(entry.OccurredAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture), entry.ModelVersion, entry.Action,
                Metric(entry.ModelVersion, metricA, formatA), Metric(entry.ModelVersion, metricB, formatB), entry.Detail);
        }
    }

    private void ShowSentimentVersion(ModelVersionRecord record)
    {
        txtMetrics.Text = VersionHeader(record) + record.Report;
        ShowEvaluation(ModelMetrics.FromMetricValues(_registry.GetMetrics(record.ModelVersion)));
    }

    /// <summary>The run in memory keeps its grids; an earlier version shows its stored summary only.</summary>
    private void ShowCardVersion(ModelVersionRecord record)
    {
        txtCardSummary.Text = VersionHeader(record) + record.Report;
        if (_lastCardRun is { } run && run.ModelVersion == record.ModelVersion)
        {
            ShowCardGrids(run);
        }
        else
        {
            foreach (var grid in new[] { dgvQuarantine, dgvAnomalies, dgvAlerts, dgvSettlements })
            {
                grid.Rows.Clear();
            }
        }
    }

    private void SelectFromHistory(DataGridView grid, int rowIndex, ComboBox combo, Action<ModelVersionRecord> show)
    {
        if (rowIndex < 0 || grid.Rows[rowIndex].Cells["Version"].Value is not string version)
        {
            return;
        }

        var item = combo.Items.OfType<VersionItem>().FirstOrDefault(i => i.Record.ModelVersion == version);
        if (item is not null)
        {
            combo.SelectedItem = item;
            show(item.Record);
        }
    }

    private string VersionHeader(ModelVersionRecord r)
    {
        var artifacts = _registry.GetArtifacts(r.ModelVersion);
        var text = new StringBuilder()
            .AppendLine($"Version     : {r.ModelVersion} ({r.Status.ToLowerInvariant()})")
            .AppendLine($"Created     : {r.CreatedAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture)}");
        if (r.ParentVersion is not null)
        {
            text.AppendLine($"Parent      : {r.ParentVersion}");
        }

        return text
            .AppendLine($"Data SHA-256: {r.DataSha256[..Math.Min(16, r.DataSha256.Length)]}")
            .AppendLine($"Archive     : {artifacts.Count} files, {(_registry.VerifyArchive(r.ModelVersion) ? "checksums match" : "checksum mismatch")}")
            .AppendLine()
            .ToString();
    }
}
