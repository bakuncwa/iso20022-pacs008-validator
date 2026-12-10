namespace Iso20022.Cards;

public sealed record QuarantinedLine(int LineNumber, string? UniqueId, string CheckId, string Detail);

public sealed record GuardrailResult(IReadOnlyList<CardTransaction> Clean, IReadOnlyList<QuarantinedLine> Quarantined)
{
    public int Total => Clean.Count + Quarantined.Count;
}

/// <summary>Row-level checks on the export before load; a failing row is quarantined with the first failing check.</summary>
/// <remarks>
/// Order: R-CRD-09, 06, 01, 02, 03, 04, 05, 08, 07, 10; then R-CRD-11 cascades to rows referencing a quarantined row,
/// so the clean set has no dangling ReferenceId (CARD_TRANSACTION foreign key).
/// </remarks>
public static class CardGuardrails
{
    public const string NullAmount = "R-CRD-01";
    public const string NegativeAmount = "R-CRD-02";
    public const string BothSides = "R-CRD-03";
    public const string MissingCurrency = "R-CRD-04";
    public const string ResultMismatch = "R-CRD-05";
    public const string Duplicate = "R-CRD-06";
    public const string OrphanReference = "R-CRD-07";
    public const string TimestampOrder = "R-CRD-08";
    public const string Malformed = "R-CRD-09";
    public const string RefundExceedsSale = "R-CRD-10";
    public const string ParentQuarantined = "R-CRD-11";

    public static IReadOnlyDictionary<string, string> Descriptions { get; } = new Dictionary<string, string>
    {
        [NullAmount] = "Null amount",
        [NegativeAmount] = "Negative amount",
        [BothSides] = "Debit and credit",
        [MissingCurrency] = "No currency",
        [ResultMismatch] = "Result/return code",
        [Duplicate] = "Duplicate",
        [OrphanReference] = "Unknown reference",
        [TimestampOrder] = "Timestamp order",
        [Malformed] = "Malformed",
        [RefundExceedsSale] = "Refund > sale",
        [ParentQuarantined] = "Parent quarantined",
    };

    private static readonly HashSet<string> AmountTypes = ["DB", "PA", "CP", "RF", "RV"];

    public static GuardrailResult Apply(IReadOnlyList<ExportLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var known = new HashSet<string>(StringComparer.Ordinal);
        var firstById = new Dictionary<string, CardTransaction>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            if (line.Transaction is { } t)
            {
                known.Add(t.UniqueId);
                firstById.TryAdd(t.UniqueId, t);
            }
            else if (UniqueIdOf(line.Raw) is { } id)
            {
                known.Add(id);
            }
        }

        var quarantined = new List<QuarantinedLine>();
        var pending = new List<CardTransaction>();
        var seenUniqueIds = new HashSet<string>(StringComparer.Ordinal);
        var seenShortIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var line in lines)
        {
            if (line.Transaction is not { } t)
            {
                var fields = line.Raw.Split(CardExportReader.Delimiter).Length;
                quarantined.Add(new QuarantinedLine(line.LineNumber, UniqueIdOf(line.Raw), Malformed, $"{fields} fields or unparseable value"));
                continue;
            }

            var repeated = !seenUniqueIds.Add(t.UniqueId) | !seenShortIds.Add(t.ShortId);
            var failure = repeated ? (Duplicate, $"ShortId {t.ShortId} repeated") : Check(t, known, firstById);
            if (failure is { } f)
            {
                quarantined.Add(new QuarantinedLine(t.LineNumber, t.UniqueId, f.CheckId, f.Detail));
            }
            else
            {
                pending.Add(t);
            }
        }

        var removed = quarantined.Where(q => q.CheckId != Duplicate && q.UniqueId is not null)
            .Select(q => q.UniqueId!).ToHashSet(StringComparer.Ordinal);
        bool changed;
        do
        {
            changed = false;
            for (var i = pending.Count - 1; i >= 0; i--)
            {
                var t = pending[i];
                if (t.ReferenceId.Length > 0 && removed.Contains(t.ReferenceId))
                {
                    quarantined.Add(new QuarantinedLine(t.LineNumber, t.UniqueId, ParentQuarantined, "references a quarantined row"));
                    removed.Add(t.UniqueId);
                    pending.RemoveAt(i);
                    changed = true;
                }
            }
        }
        while (changed);

        return new GuardrailResult(pending, quarantined.OrderBy(q => q.LineNumber).ToList());
    }

    private static (string CheckId, string Detail)? Check(CardTransaction t, HashSet<string> known, Dictionary<string, CardTransaction> byId)
    {
        if (AmountTypes.Contains(t.PaymentType) && t.Debit is null && t.Credit is null)
        {
            return (NullAmount, $"{t.PaymentType} without amount");
        }

        if (t.Debit < 0 || t.Credit < 0)
        {
            return (NegativeAmount, $"amount {t.Amount}");
        }

        if (t.Debit is not null && t.Credit is not null)
        {
            return (BothSides, "Debit and Credit both set");
        }

        if (t.Amount is { } amount && amount != 0 && !IsCurrencyCode(t.Currency))
        {
            return (MissingCurrency, "amount without currency");
        }

        if (t.Result is not ("ACK" or "NOK") || (t.Result == "ACK") != (t.Outcome == OutcomeClass.Approved))
        {
            return (ResultMismatch, $"Result {t.Result} with {t.ReturnCode}");
        }

        if (t.RequestTimestamp is null || t.ResultTimestamp < t.RequestTimestamp)
        {
            return (TimestampOrder, "result before request");
        }

        if (t.ReferenceId.Length > 0 && !known.Contains(t.ReferenceId))
        {
            return (OrphanReference, "ReferenceId not in the export");
        }

        if (t.PaymentType == "RF" && byId.TryGetValue(t.ReferenceId, out var sale) && t.Debit > sale.Credit)
        {
            return (RefundExceedsSale, $"refund {t.Debit} > sale {sale.Credit}");
        }

        return null;
    }

    private static bool IsCurrencyCode(string value) => value.Length == 3 && value.All(char.IsAsciiLetterUpper);

    private static string? UniqueIdOf(string raw)
    {
        var fields = raw.Split(CardExportReader.Delimiter);
        return fields.Length > 1 && fields[1].Length == 32 ? fields[1] : null;
    }
}
