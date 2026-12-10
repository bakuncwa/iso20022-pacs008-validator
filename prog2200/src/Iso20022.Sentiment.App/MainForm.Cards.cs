using System.Globalization;
using System.Text;
using Iso20022.Cards;

namespace Iso20022.Sentiment.App;

/// <summary>Cards page: export guardrails, anomaly and bank-decline scores, merchant-day alerts, settlement checks.</summary>
/// <remarks>Logic lives in <see cref="CardMonitorService"/>; this file only binds results to the grids.</remarks>
public partial class MainForm
{
    private static readonly Color FlagColor = Color.FromArgb(190, 0, 0);

    private readonly CardMonitorService _cards = new(CardDataPaths.Default);

    private async void btnCardRun_Click(object? sender, EventArgs e)
    {
        await RunBusyAsync("Running...", async () =>
        {
            var report = await Task.Run(_cards.Run);
            txtCardSummary.Text = FormatCardReport(report);
            ShowQuarantine(report.Guardrails.Quarantined);
            ShowAnomalies(report.Scores);
            ShowAlerts(report.MerchantDays);
            ShowSettlements(report.Settlements);
        });
    }

    private void tabMain_SelectedIndexChanged(object? sender, EventArgs e) =>
        AcceptButton = tabMain.SelectedTab == pageCards ? btnCardRun : btnPredict;

    private void ConfigureCardGrids()
    {
        AddColumns(dgvQuarantine, ("Line", 60), ("Check", 70), ("Rule", 110), ("Detail", 220));
        AddColumns(dgvAnomalies, ("ShortId", 110), ("Merchant", 120), ("Type", 45), ("Amount", 70), ("Outcome", 90),
            ("Score", 60), ("Decline p", 70), ("Scenario", 120));
        AddColumns(dgvAlerts, ("Merchant", 120), ("Day", 80), ("Kind", 95), ("n", 45), ("Fail", 45), ("Rate", 60),
            ("Base", 60), ("z", 55));
        AddColumns(dgvSettlements, ("MsgId", 130), ("Creditor", 120), ("Amount", 85), ("Ccy", 40), ("Agent", 80), ("Status", 75),
            ("Codes", 110));

        foreach (var (grid, columns) in new[] { (dgvAnomalies, new[] { "Amount", "Score", "Decline p" }), (dgvAlerts, ["n", "Fail", "Rate", "Base", "z"]),
                     (dgvSettlements, ["Amount"]) })
        {
            foreach (var name in columns)
            {
                grid.Columns[name]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }
    }

    private static void AddColumns(DataGridView grid, params (string Name, int Weight)[] columns)
    {
        foreach (var (name, weight) in columns)
        {
            grid.Columns[grid.Columns.Add(name, name)].FillWeight = weight;
        }
    }

    private void ShowQuarantine(IReadOnlyList<QuarantinedLine> lines)
    {
        dgvQuarantine.Rows.Clear();
        foreach (var q in lines)
        {
            dgvQuarantine.Rows.Add(q.LineNumber, q.CheckId, CardGuardrails.Descriptions.GetValueOrDefault(q.CheckId, ""), q.Detail);
        }
    }

    private void ShowAnomalies(IReadOnlyList<TransactionScore> scores)
    {
        dgvAnomalies.Rows.Clear();
        foreach (var s in scores.OrderByDescending(s => s.AnomalyScore))
        {
            var t = s.Transaction;
            var index = dgvAnomalies.Rows.Add(t.ShortId, t.MerchantName, t.PaymentType, Number(t.Amount ?? 0, "N2"), t.Outcome,
                Number(s.AnomalyScore, "F3"), Number(s.BankDeclineProbability, "P0"), s.Scenario ?? "");
            if (s.Flagged)
            {
                dgvAnomalies.Rows[index].DefaultCellStyle.ForeColor = FlagColor;
            }
        }
    }

    private void ShowAlerts(IReadOnlyList<MerchantDayRate> days)
    {
        dgvAlerts.Rows.Clear();
        foreach (var d in days.OrderByDescending(d => d.Alert).ThenByDescending(d => d.RobustZ))
        {
            var index = dgvAlerts.Rows.Add(d.Merchant, d.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), d.Kind, d.Attempts, d.Failures,
                Number(d.Rate, "P1"), Number(d.BaselineRate, "P1"), Number(d.RobustZ, "F1"));
            if (d.Alert)
            {
                dgvAlerts.Rows[index].DefaultCellStyle.ForeColor = FlagColor;
            }
        }
    }

    private void ShowSettlements(IReadOnlyList<SettlementCheck> checks)
    {
        dgvSettlements.Rows.Clear();
        foreach (var c in checks)
        {
            var index = dgvSettlements.Rows.Add(c.MsgId, c.Creditor, Number(c.Amount, "N2"), c.Currency, c.CreditorAgent,
                c.Accepted ? "Accepted" : "Rejected", c.FailureCodes);
            if (!c.Accepted)
            {
                dgvSettlements.Rows[index].DefaultCellStyle.ForeColor = FlagColor;
            }
        }
    }

    private static string Number(double value, string format) => value.ToString(format, CultureInfo.CurrentCulture);

    private static string Number(decimal value, string format) => value.ToString(format, CultureInfo.CurrentCulture);

    private static string FormatCardReport(CardRunReport r)
    {
        var g = r.Guardrails;
        var a = r.Anomaly;
        var d = r.Decline;
        var text = new StringBuilder()
            .AppendLine($"Export      : {g.Total:N0} rows, {g.Clean.Count:N0} clean, {g.Quarantined.Count:N0} quarantined");
        foreach (var check in g.Quarantined.GroupBy(q => q.CheckId).OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            text.AppendLine($"  {check.Key}  {CardGuardrails.Descriptions.GetValueOrDefault(check.Key, ""),-20}{check.Count(),5}");
        }

        text.AppendLine()
            .AppendLine("Anomaly (PCA)")
            .AppendLine($"  AUC       : {a.Auc:F3}")
            .AppendLine($"  Detected  : {a.DetectionRate:P1}")
            .AppendLine($"  False flag: {a.FalseFlagRate:P1}")
            .AppendLine($"  Flagged   : {a.Flagged:N0} (threshold {a.Threshold:F3})")
            .AppendLine()
            .AppendLine("Bank decline (logistic regression, test split)")
            .AppendLine($"  AUC       : {d.Auc:F3}")
            .AppendLine($"  Accuracy  : {d.Accuracy:P1} (baseline {d.BaselineAccuracy:P1})")
            .AppendLine($"  Log-loss  : {d.LogLoss:F3}");
        foreach (var s in d.Scenarios)
        {
            text.AppendLine($"  {s.Group,-18}: {s.Observed} declined, {s.Expected:F1} expected");
        }

        var alerts = r.MerchantDays.Where(m => m.Alert).ToList();
        text.AppendLine()
            .AppendLine($"Alerts      : {alerts.Count}");
        foreach (var m in alerts)
        {
            text.AppendLine($"  {m.Day:yyyy-MM-dd} {m.Merchant,-17} {m.Kind,-12} {m.Rate:P0} vs {m.BaselineRate:P1}");
        }

        return text.AppendLine()
            .AppendLine($"Settlements : {r.Settlements.Count(s => s.Accepted)} accepted, {r.Settlements.Count(s => !s.Accepted)} rejected")
            .Append($"Time        : {r.Duration.TotalSeconds:F1} s")
            .ToString();
    }
}
