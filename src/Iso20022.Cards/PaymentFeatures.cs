namespace Iso20022.Cards;

/// <summary>ML.NET input row for one DB/PA attempt.</summary>
internal sealed class PaymentFeatures
{
    public bool Label { get; set; }

    public float LogAmount { get; set; }

    /// <summary>1 when the customer and card-account countries differ.</summary>
    public float CountryMismatch { get; set; }

    /// <summary>1 when the IP country differs from the merchant's acquiring country.</summary>
    public float ForeignIp { get; set; }

    /// <summary>1 when the ECI shows a fully authenticated 3-D Secure payment.</summary>
    public float Authenticated { get; set; }

    /// <summary>log(1 + attempts at the merchant in the same clock hour): burst velocity.</summary>
    public float MerchantHourVolume { get; set; }

    /// <summary>log(1 + attempts from the same BIN at the merchant in the same clock hour).</summary>
    public float BinHourVolume { get; set; }

    public string Merchant { get; set; } = "";

    public string PaymentType { get; set; } = "";

    public string PaymentMethod { get; set; } = "";

    public string Brand { get; set; } = "";

    public string Bin { get; set; } = "";

    public string Source { get; set; } = "";

    public string Hour { get; set; } = "";

    /// <summary>Gateway outcome class; anomaly model only (the decline model must not see the answer).</summary>
    public string Outcome { get; set; } = "";
}

internal sealed class ScoreOutput
{
    public float Score { get; set; }
}

internal sealed class ProbabilityOutput
{
    public float Probability { get; set; }
}

internal static class FeatureBuilder
{
    public static readonly string[] Numeric =
        [nameof(PaymentFeatures.LogAmount), nameof(PaymentFeatures.CountryMismatch), nameof(PaymentFeatures.ForeignIp),
         nameof(PaymentFeatures.Authenticated), nameof(PaymentFeatures.MerchantHourVolume), nameof(PaymentFeatures.BinHourVolume)];

    public static readonly string[] Categorical =
        [nameof(PaymentFeatures.Merchant), nameof(PaymentFeatures.PaymentType), nameof(PaymentFeatures.PaymentMethod),
         nameof(PaymentFeatures.Brand), nameof(PaymentFeatures.Bin), nameof(PaymentFeatures.Source), nameof(PaymentFeatures.Hour)];

    private static readonly HashSet<string> AuthenticatedEci = ["05", "02"];

    /// <summary>One feature row per DB/PA attempt, in input order.</summary>
    public static List<PaymentFeatures> Build(IReadOnlyList<CardTransaction> attempts, Func<CardTransaction, bool> label)
    {
        static DateTime Hour(CardTransaction t) => t.RequestTimestamp!.Value.Date.AddHours(t.RequestTimestamp.Value.Hour);

        var merchantHour = attempts.CountBy(t => (t.MerchantName, Hour(t))).ToDictionary();
        var binHour = attempts.CountBy(t => (t.MerchantName, t.Bin, Hour(t))).ToDictionary();

        return attempts.Select(t => new PaymentFeatures
        {
            Label = label(t),
            LogAmount = (float)Math.Log(1 + (double)Math.Abs(t.Amount ?? 0)),
            CountryMismatch = t.CustomerCountry == t.AccountCountry ? 0 : 1,
            ForeignIp = t.IpCountry == t.MerchantCountry ? 0 : 1,
            Authenticated = AuthenticatedEci.Contains(t.Eci) ? 1 : 0,
            MerchantHourVolume = (float)Math.Log(1 + merchantHour[(t.MerchantName, Hour(t))]),
            BinHourVolume = (float)Math.Log(1 + binHour[(t.MerchantName, t.Bin, Hour(t))]),
            Merchant = t.MerchantName,
            PaymentType = t.PaymentType,
            PaymentMethod = t.PaymentMethod,
            Brand = t.Brand,
            Bin = t.Bin,
            Source = t.Source,
            Hour = t.RequestTimestamp!.Value.Hour.ToString("00", System.Globalization.CultureInfo.InvariantCulture),
            Outcome = t.Outcome.ToString(),
        }).ToList();
    }
}

internal static class Ranking
{
    /// <summary>Area under the ROC curve via the Mann-Whitney U statistic (ties count one half).</summary>
    public static double Auc(IReadOnlyList<double> scores, IReadOnlyList<bool> labels)
    {
        var order = Enumerable.Range(0, scores.Count).OrderBy(i => scores[i]).ToArray();
        double rankSum = 0;
        var i = 0;
        while (i < order.Length)
        {
            var j = i;
            while (j + 1 < order.Length && scores[order[j + 1]] == scores[order[i]])
            {
                j++;
            }

            var averageRank = (i + j + 2) / 2.0;
            for (var k = i; k <= j; k++)
            {
                if (labels[order[k]])
                {
                    rankSum += averageRank;
                }
            }

            i = j + 1;
        }

        double positives = labels.Count(l => l);
        var negatives = labels.Count - positives;
        return positives == 0 || negatives == 0 ? double.NaN : (rankSum - positives * (positives + 1) / 2) / (positives * negatives);
    }

    public static double Quantile(IEnumerable<double> values, double q)
    {
        var sorted = values.OrderBy(v => v).ToArray();
        if (sorted.Length == 0)
        {
            return double.NaN;
        }

        var position = q * (sorted.Length - 1);
        var lower = (int)Math.Floor(position);
        var upper = (int)Math.Ceiling(position);
        return sorted[lower] + (sorted[upper] - sorted[lower]) * (position - lower);
    }
}
