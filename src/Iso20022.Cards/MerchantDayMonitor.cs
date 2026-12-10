namespace Iso20022.Cards;

public enum RateKind
{
    BankDecline,
    GatewayError,
}

/// <param name="BaselineRate">Pooled failure rate of the merchant over the baseline days.</param>
/// <param name="PValue">P(X &gt;= Failures) for X ~ Binomial(Attempts, BaselineRate).</param>
/// <param name="RobustZ">(rate - baseline median) / scale; scale = max(1.4826 MAD, binomial standard error).</param>
public sealed record MerchantDayRate(
    string Merchant, DateOnly Day, RateKind Kind, int Attempts, int Failures, double BaselineRate, double PValue, double RobustZ, bool Alert)
{
    public double Rate => Attempts == 0 ? 0 : Failures / (double)Attempts;
}

/// <summary>
/// Daily bank-decline and gateway-error rates per merchant against the merchant's own baseline.
/// H0: p_day &lt;= p_baseline, H1: p_day &gt; p_baseline (one-tailed exact binomial). Alert when p &lt; alpha / tests
/// (Bonferroni) and robust z &gt;= <see cref="MinRobustZ"/> (Iglewicz &amp; Hoaglin, 1993), so a significant but tiny
/// rise on a large merchant stays quiet.
/// </summary>
public sealed class MerchantDayMonitor
{
    public int BaselineDays { get; init; } = 14;

    public double Alpha { get; init; } = 0.05;

    public double MinRobustZ { get; init; } = 3.0;

    public IReadOnlyList<MerchantDayRate> Evaluate(IReadOnlyList<CardTransaction> clean)
    {
        ArgumentNullException.ThrowIfNull(clean);

        var attempts = clean.Where(t => t.IsAuthorisation && t.RequestTimestamp is not null).ToList();
        if (attempts.Count == 0)
        {
            return [];
        }

        var start = DateOnly.FromDateTime(attempts.Min(t => t.RequestTimestamp!.Value));
        var baselineEnd = start.AddDays(BaselineDays);
        var days = attempts
            .GroupBy(t => (t.MerchantName, Day: DateOnly.FromDateTime(t.RequestTimestamp!.Value)))
            .Select(g => (g.Key.MerchantName, g.Key.Day, Attempts: g.Count(),
                Bank: g.Count(t => t.Outcome == OutcomeClass.BankDecline), Gateway: g.Count(t => t.Outcome == OutcomeClass.GatewayError)))
            .OrderBy(d => d.MerchantName, StringComparer.Ordinal).ThenBy(d => d.Day)
            .ToList();

        var series = days.SelectMany(d => new[]
        {
            (d.MerchantName, d.Day, Kind: RateKind.BankDecline, d.Attempts, Failures: d.Bank),
            (d.MerchantName, d.Day, Kind: RateKind.GatewayError, d.Attempts, Failures: d.Gateway),
        }).ToList();
        var alpha = Alpha / series.Count;

        var results = new List<MerchantDayRate>();
        foreach (var group in series.GroupBy(s => (s.MerchantName, s.Kind)))
        {
            var baseline = group.Where(s => s.Day < baselineEnd).ToList();
            var baselineAttempts = baseline.Sum(s => s.Attempts);
            var p = baselineAttempts == 0 ? 0 : baseline.Sum(s => s.Failures) / (double)baselineAttempts;
            var rates = baseline.Select(s => s.Failures / (double)s.Attempts).ToArray();
            var median = Median(rates);
            var mad = Median(rates.Select(r => Math.Abs(r - median)).ToArray());

            foreach (var s in group)
            {
                var rate = s.Failures / (double)s.Attempts;
                var scale = Math.Max(1.4826 * mad, Math.Sqrt(Math.Max(p * (1 - p), 1e-6) / s.Attempts));
                var z = (rate - median) / scale;
                var pValue = BinomialUpperTail(s.Failures, s.Attempts, p);
                results.Add(new MerchantDayRate(s.MerchantName, s.Day, s.Kind, s.Attempts, s.Failures, p, pValue, z,
                    pValue < alpha && z >= MinRobustZ));
            }
        }

        return results.OrderBy(r => r.Merchant, StringComparer.Ordinal).ThenBy(r => r.Day).ThenBy(r => r.Kind).ToList();
    }

    /// <summary>P(X &gt;= k) for X ~ Binomial(n, p), summed in log space.</summary>
    public static double BinomialUpperTail(int k, int n, double p)
    {
        if (k <= 0)
        {
            return 1;
        }

        if (k > n || p <= 0)
        {
            return 0;
        }

        if (p >= 1)
        {
            return 1;
        }

        double sum = 0;
        for (var i = k; i <= n; i++)
        {
            sum += Math.Exp(LogChoose(n, i) + i * Math.Log(p) + (n - i) * Math.Log(1 - p));
        }

        return Math.Min(1, sum);
    }

    private static double LogChoose(int n, int k)
    {
        double value = 0;
        for (var i = 1; i <= k; i++)
        {
            value += Math.Log(n - k + i) - Math.Log(i);
        }

        return value;
    }

    private static double Median(double[] values)
    {
        if (values.Length == 0)
        {
            return 0;
        }

        var sorted = values.OrderBy(v => v).ToArray();
        var mid = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }
}
