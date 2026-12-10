namespace Iso20022.Cards.Tests;

[Collection(CardRunCollection.Name)]
public class GuardrailTests(CardRunFixture fixture)
{
    private GuardrailResult Result => fixture.Report.Guardrails;

    [Fact]
    public void Quarantine_MatchesInjectedDefectsAndCascade()
    {
        var expected = fixture.Truth.Defects.ToHashSet();
        var actual = Result.Quarantined.Select(q => (q.LineNumber, q.CheckId)).ToHashSet();

        Assert.Equal(expected.Count, actual.Count);
        Assert.Empty(expected.Except(actual));
    }

    [Fact]
    public void EveryLine_IsCleanOrQuarantined()
    {
        var dataLines = File.ReadLines(fixture.Paths.Export).Skip(1).Count(l => l.Length > 0);
        Assert.Equal(dataLines, Result.Total);
        Assert.True(Result.Clean.Count > 4_500);
    }

    [Fact]
    public void CleanRows_SatisfyTheLoadConstraints()
    {
        var ids = Result.Clean.Select(t => t.UniqueId).ToHashSet();

        Assert.Equal(Result.Clean.Count, ids.Count);
        Assert.All(Result.Clean, t =>
        {
            Assert.True(t.ReferenceId.Length == 0 || ids.Contains(t.ReferenceId));
            Assert.False(t.Debit < 0 || t.Credit < 0);
            Assert.False(t.Debit is not null && t.Credit is not null);
            Assert.Equal(t.Outcome == OutcomeClass.Approved, t.Result == "ACK");
        });
    }

    [Theory]
    [InlineData("Credit", "", CardGuardrails.NullAmount)]
    [InlineData("Credit", "-12.50", CardGuardrails.NegativeAmount)]
    [InlineData("Debit", "12.50", CardGuardrails.BothSides)]
    [InlineData("Currency", "", CardGuardrails.MissingCurrency)]
    [InlineData("Result", "NCK", CardGuardrails.ResultMismatch)]
    [InlineData("ResultTimestamp", "2026-11-02 08:00:00", CardGuardrails.TimestampOrder)]
    [InlineData("ReferenceId", "8a000000000000000000000000000000", CardGuardrails.OrphanReference)]
    [InlineData("Credit", "abc", CardGuardrails.Malformed)]
    public void SingleDefect_IsQuarantinedWithItsCheck(string column, string value, string checkId)
    {
        var result = CardGuardrails.Apply(SampleExport.Parse(SampleExport.Debit(new() { [column] = value })));

        var quarantined = Assert.Single(result.Quarantined);
        Assert.Equal(checkId, quarantined.CheckId);
        Assert.Empty(result.Clean);
    }

    [Fact]
    public void ApprovedDebit_IsClean()
    {
        var result = CardGuardrails.Apply(SampleExport.Parse(SampleExport.Debit()));

        Assert.Single(result.Clean);
        Assert.Empty(result.Quarantined);
    }

    [Fact]
    public void Duplicate_QuarantinesTheSecondDelivery()
    {
        var line = SampleExport.Debit();
        var result = CardGuardrails.Apply(SampleExport.Parse(line, line));

        Assert.Single(result.Clean);
        Assert.Equal((3, CardGuardrails.Duplicate), (result.Quarantined[0].LineNumber, result.Quarantined[0].CheckId));
    }

    [Fact]
    public void ExtraField_IsMalformed()
    {
        var result = CardGuardrails.Apply(SampleExport.Parse(SampleExport.Debit() + ";"));

        Assert.Equal(CardGuardrails.Malformed, Assert.Single(result.Quarantined).CheckId);
    }

    [Fact]
    public void ChildOfQuarantinedRow_IsQuarantinedByCascade()
    {
        var sale = SampleExport.Debit(new() { ["Credit"] = "" });
        var refund = SampleExport.Debit(new()
        {
            ["ShortId"] = "0000.0000.0002", ["UniqueId"] = "8a222222222222222222222222222222", ["PaymentType"] = "RF",
            ["Credit"] = "", ["Debit"] = "10.00", ["ReferenceId"] = SampleExport.SaleId,
        });

        var result = CardGuardrails.Apply(SampleExport.Parse(sale, refund));

        Assert.Equal([CardGuardrails.NullAmount, CardGuardrails.ParentQuarantined], result.Quarantined.Select(q => q.CheckId));
    }

    [Fact]
    public void RefundAboveSale_IsQuarantined()
    {
        var sale = SampleExport.Debit();
        var refund = SampleExport.Debit(new()
        {
            ["ShortId"] = "0000.0000.0002", ["UniqueId"] = "8a222222222222222222222222222222", ["PaymentType"] = "RF",
            ["Credit"] = "", ["Debit"] = "99.00", ["ReferenceId"] = SampleExport.SaleId,
        });

        var result = CardGuardrails.Apply(SampleExport.Parse(sale, refund));

        Assert.Equal(CardGuardrails.RefundExceedsSale, Assert.Single(result.Quarantined).CheckId);
    }

    [Theory]
    [InlineData("000.000.000", OutcomeClass.Approved)]
    [InlineData("000.400.110", OutcomeClass.Approved)]
    [InlineData("800.100.151", OutcomeClass.BankDecline)]
    [InlineData("900.100.300", OutcomeClass.GatewayError)]
    [InlineData("100.390.124", OutcomeClass.Risk)]
    [InlineData("100.100.303", OutcomeClass.Validation)]
    public void ReturnCode_IsClassified(string code, OutcomeClass expected) => Assert.Equal(expected, ReturnCodes.Classify(code));
}

/// <summary>Builds one-row exports in the 40-column layout.</summary>
internal static class SampleExport
{
    public const string SaleId = "8a111111111111111111111111111111";

    private static readonly string[] Header = File.ReadLines(CardDataPaths.Default.Export).First().Split(';');

    public static string Debit(Dictionary<string, string>? overrides = null)
    {
        var values = new Dictionary<string, string>
        {
            ["ShortId"] = "0000.0000.0001", ["UniqueId"] = SaleId, ["PaymentType"] = "DB", ["PaymentMethod"] = "CC",
            ["Mode"] = "LIVE", ["RequestTimestamp"] = "2026-11-02 09:00:00", ["ResultTimestamp"] = "2026-11-02 09:00:05",
            ["TransactionId"] = "123456789", ["ChannelName"] = "contoso-outdoor.com", ["CustomerCountry"] = "US",
            ["AccountCountry"] = "US", ["ReturnCode"] = "000.000.000", ["Brand"] = "VISA", ["Credit"] = "12.50",
            ["Currency"] = "USD", ["Result"] = "ACK", ["StatusCode"] = "90", ["ReasonCode"] = "00", ["Bin"] = "411111",
            ["IpCountry"] = "US", ["Source"] = "OPPUI", ["MerchantName"] = "Contoso Outdoor", ["ClearingInstituteCountry"] = "US",
        };
        foreach (var (key, value) in overrides ?? [])
        {
            values[key] = value;
        }

        return string.Join(';', Header.Select(c => values.GetValueOrDefault(c, "")));
    }

    public static IReadOnlyList<ExportLine> Parse(params string[] lines) => CardExportReader.Parse([string.Join(';', Header), .. lines]);
}
