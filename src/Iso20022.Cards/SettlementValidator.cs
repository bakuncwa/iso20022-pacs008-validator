using System.Globalization;
using System.Numerics;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using Iso20022.Core;

namespace Iso20022.Cards;

/// <summary>Outcome of the checks on one settlement credit transfer.</summary>
public sealed record SettlementCheck(
    string FileName, string MsgId, string Creditor, string Currency, decimal Amount, string DebtorAgent, string CreditorAgent,
    IReadOnlyList<RuleFailure> Failures)
{
    public bool Accepted => Failures.Count == 0;

    public string FailureCodes => string.Join(",", Failures.Select(f => f.RuleId).Distinct());
}

/// <summary>
/// Checks a pacs.008.001.08 merchant settlement: R-SCH-01 (CBPR+ XSD), R-BUS-01 (amount above zero),
/// R-REF-01 (agent BICs in the directory), R-FMT-02 (IBAN mod-97, ISO 13616). IBANs in details are masked.
/// </summary>
public sealed class SettlementValidator
{
    private static readonly XNamespace Doc = "urn:iso:std:iso:20022:tech:xsd:pacs.008.001.08";

    private readonly XmlSchemaSet _schemas;
    private readonly IReadOnlySet<string> _debtorAgents;
    private readonly IReadOnlySet<string> _creditorAgents;

    public SettlementValidator(XmlSchemaSet schemas, IReadOnlySet<string> debtorAgents, IReadOnlySet<string> creditorAgents)
    {
        _schemas = schemas ?? throw new ArgumentNullException(nameof(schemas));
        _debtorAgents = debtorAgents ?? throw new ArgumentNullException(nameof(debtorAgents));
        _creditorAgents = creditorAgents ?? throw new ArgumentNullException(nameof(creditorAgents));
    }

    public static SettlementValidator Load(string schemaDirectory, string sourceBics, string destinationBics)
    {
        var schemas = new XmlSchemaSet { XmlResolver = null };
        foreach (var path in Directory.EnumerateFiles(schemaDirectory, "*.xsd"))
        {
            using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
            schemas.Add(null, reader);
        }

        schemas.Compile();
        return new SettlementValidator(schemas, ReadBics(sourceBics), ReadBics(destinationBics));
    }

    public static IReadOnlySet<string> ReadBics(string path) =>
        File.ReadLines(path).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(',')[0]).ToHashSet(StringComparer.Ordinal);

    public SettlementCheck Validate(string path)
    {
        using var stream = File.OpenRead(path);
        var document = XDocument.Load(XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }));
        return Validate(Path.GetFileName(path), document);
    }

    public SettlementCheck Validate(string fileName, XDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var body = document.Descendants(Doc + "Document").FirstOrDefault()
                   ?? throw new InvalidDataException($"{fileName}: no pacs.008 Document element.");
        var failures = new List<RuleFailure>();

        var schemaErrors = new List<string>();
        new XDocument(new XElement(body)).Validate(_schemas, (_, e) => schemaErrors.Add(e.Message));
        failures.AddRange(schemaErrors.Select(m => new RuleFailure("R-SCH-01", null, m)));

        var tx = body.Descendants(Doc + "CdtTrfTxInf").First();
        var amountElement = tx.Element(Doc + "IntrBkSttlmAmt");
        var amount = decimal.Parse(amountElement?.Value ?? "0", NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        if (amount <= 0)
        {
            failures.Add(new RuleFailure("R-BUS-01", "//CdtTrfTxInf/IntrBkSttlmAmt", $"amount {amount} not above zero"));
        }

        string Bic(string agent) => tx.Element(Doc + agent)?.Descendants(Doc + "BICFI").FirstOrDefault()?.Value ?? "";
        foreach (var (agent, directory) in new[] { ("DbtrAgt", _debtorAgents), ("InstgAgt", _debtorAgents), ("CdtrAgt", _creditorAgents), ("InstdAgt", _creditorAgents) })
        {
            if (!directory.Contains(Bic(agent)))
            {
                failures.Add(new RuleFailure("R-REF-01", $"//CdtTrfTxInf/{agent}", $"BIC {Bic(agent)} not in the directory"));
            }
        }

        foreach (var iban in body.Descendants(Doc + "IBAN").Select(e => e.Value))
        {
            if (!IbanIsValid(iban))
            {
                failures.Add(new RuleFailure("R-FMT-02", "//IBAN", $"IBAN {IbanMasker.Mask(iban)} fails mod-97"));
            }
        }

        return new SettlementCheck(
            fileName,
            body.Descendants(Doc + "MsgId").First().Value,
            tx.Element(Doc + "Cdtr")?.Element(Doc + "Nm")?.Value ?? "",
            amountElement?.Attribute("Ccy")?.Value ?? "",
            amount,
            Bic("DbtrAgt"),
            Bic("CdtrAgt"),
            failures);
    }

    public static bool IbanIsValid(string iban)
    {
        if (iban.Length < 5 || !iban.All(char.IsAsciiLetterOrDigit))
        {
            return false;
        }

        var rearranged = iban[4..] + iban[..4];
        var digits = string.Concat(rearranged.Select(c => char.IsAsciiDigit(c) ? c.ToString() : (char.ToUpperInvariant(c) - 'A' + 10).ToString(CultureInfo.InvariantCulture)));
        return BigInteger.Parse(digits, CultureInfo.InvariantCulture) % 97 == 1;
    }

    /// <summary>Net of the clean rows a settlement should pay: approved DB + CP - RF in the window.</summary>
    public static decimal ExpectedNet(IEnumerable<CardTransaction> clean, string merchant, string currency, DateOnly windowStart, DateOnly windowEnd)
    {
        ArgumentNullException.ThrowIfNull(clean);
        return clean
            .Where(t => t.MerchantName == merchant && t.Currency == currency && t.Result == "ACK" && t.RequestTimestamp is not null)
            .Where(t => DateOnly.FromDateTime(t.RequestTimestamp!.Value) is var d && d >= windowStart && d <= windowEnd)
            .Sum(t => t.PaymentType switch
            {
                "DB" or "CP" => t.Credit ?? 0,
                "RF" => -(t.Debit ?? 0),
                _ => 0,
            });
    }
}
