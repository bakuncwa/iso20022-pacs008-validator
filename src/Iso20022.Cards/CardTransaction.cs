using System.Globalization;

namespace Iso20022.Cards;

/// <summary>One gateway operation from the merchant transaction export (semicolon layout, 40 columns).</summary>
/// <remarks>Sales carry the amount in <see cref="Credit"/>; RV and RF in <see cref="Debit"/>.</remarks>
public sealed record CardTransaction(
    int LineNumber,
    string ShortId,
    string UniqueId,
    string PaymentType,
    string PaymentMethod,
    DateTime? RequestTimestamp,
    DateTime? ResultTimestamp,
    string TransactionId,
    string CustomerCountry,
    string AccountCountry,
    string ReturnCode,
    string Brand,
    decimal? Debit,
    decimal? Credit,
    string Currency,
    string Result,
    string Bin,
    string IpCountry,
    string Source,
    string ReferenceId,
    string MerchantName,
    string MerchantCountry,
    string Eci)
{
    public decimal? Amount => Credit ?? Debit;

    /// <summary>DB (debit) or PA (pre-authorisation): the authorisation attempts the models score.</summary>
    public bool IsAuthorisation => PaymentType is "DB" or "PA";

    public OutcomeClass Outcome => ReturnCodes.Classify(ReturnCode);
}

/// <summary>A line of the export; <see cref="Transaction"/> is null when the line cannot be parsed.</summary>
public sealed record ExportLine(int LineNumber, string Raw, CardTransaction? Transaction);

public static class CardExportReader
{
    public const char Delimiter = ';';
    private const string TimestampFormat = "yyyy-MM-dd HH:mm:ss";

    private static readonly string[] RequiredColumns =
    [
        "ShortId", "UniqueId", "PaymentType", "PaymentMethod", "RequestTimestamp", "ResultTimestamp", "TransactionId",
        "CustomerCountry", "AccountCountry", "ReturnCode", "Brand", "Debit", "Credit", "Currency", "Result", "Bin",
        "IpCountry", "Source", "ReferenceId", "MerchantName", "ClearingInstituteCountry", "ECI",
    ];

    public static IReadOnlyList<ExportLine> Read(string path) => Parse(File.ReadLines(path));

    public static IReadOnlyList<ExportLine> Parse(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        using var enumerator = lines.GetEnumerator();
        if (!enumerator.MoveNext())
        {
            throw new InvalidDataException("The export is empty.");
        }

        var header = enumerator.Current.Split(Delimiter);
        var index = header.Select((name, i) => (name, i)).ToDictionary(x => x.name, x => x.i, StringComparer.Ordinal);
        var missing = RequiredColumns.Where(c => !index.ContainsKey(c)).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidDataException($"Missing columns: {string.Join(", ", missing)}.");
        }

        var result = new List<ExportLine>();
        var lineNumber = 1;
        while (enumerator.MoveNext())
        {
            lineNumber++;
            var raw = enumerator.Current;
            if (raw.Length == 0)
            {
                continue;
            }

            var fields = raw.Split(Delimiter);
            result.Add(new ExportLine(lineNumber, raw, fields.Length == header.Length ? ToTransaction(lineNumber, fields, index) : null));
        }

        return result;
    }

    private static CardTransaction? ToTransaction(int lineNumber, string[] f, Dictionary<string, int> i)
    {
        string Field(string name) => f[i[name]];

        if (!TryAmount(Field("Debit"), out var debit) || !TryAmount(Field("Credit"), out var credit)
            || !TryTimestamp(Field("RequestTimestamp"), out var requested) || !TryTimestamp(Field("ResultTimestamp"), out var resulted))
        {
            return null;
        }

        return new CardTransaction(
            lineNumber, Field("ShortId"), Field("UniqueId"), Field("PaymentType"), Field("PaymentMethod"), requested, resulted,
            Field("TransactionId"), Field("CustomerCountry"), Field("AccountCountry"), Field("ReturnCode"), Field("Brand"),
            debit, credit, Field("Currency"), Field("Result"), Field("Bin"), Field("IpCountry"), Field("Source"),
            Field("ReferenceId"), Field("MerchantName"), Field("ClearingInstituteCountry"), Field("ECI"));
    }

    private static bool TryAmount(string text, out decimal? value)
    {
        value = null;
        if (text.Length == 0)
        {
            return true;
        }

        if (decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed))
        {
            value = parsed;
            return true;
        }

        return false;
    }

    private static bool TryTimestamp(string text, out DateTime? value)
    {
        value = null;
        if (text.Length == 0)
        {
            return true;
        }

        if (DateTime.TryParseExact(text, TimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            value = parsed;
            return true;
        }

        return false;
    }
}
