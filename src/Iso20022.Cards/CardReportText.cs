using System.Text;

namespace Iso20022.Cards;

/// <summary>Plain-text run summary shown in the client and stored with each registered model version.</summary>
public static class CardReportText
{
    public static string Format(CardRunReport r)
    {
        ArgumentNullException.ThrowIfNull(r);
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
