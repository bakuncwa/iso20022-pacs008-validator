using System.Globalization;

namespace Iso20022.Cards.Tests;

[Collection(CardRunCollection.Name)]
public class SettlementTests(CardRunFixture fixture)
{
    private static readonly IReadOnlyList<Dictionary<string, string>> Expected = ReadSummary();

    [Fact]
    public void EverySettlement_HasTheGeneratedStatus()
    {
        var checks = fixture.Report.Settlements.ToDictionary(c => c.MsgId);

        Assert.Equal(Expected.Count, checks.Count);
        Assert.All(Expected, row =>
        {
            var check = checks[row["MsgId"]];
            Assert.Equal(row["Status"] == "ACCEPTED", check.Accepted);
            Assert.All(row["FailureCodes"].Split(',', StringSplitOptions.RemoveEmptyEntries), code => Assert.Contains(code, check.FailureCodes));
        });
    }

    [Fact]
    public void NegativeNet_FailsTheSchemaAndRBus01()
    {
        var rejected = Assert.Single(fixture.Report.Settlements, c => c.Amount <= 0);

        Assert.Equal("R-SCH-01,R-BUS-01", rejected.FailureCodes);
    }

    [Fact]
    public void UnknownCreditorBic_FailsRRef01Only()
    {
        var stale = fixture.Report.Settlements.Where(c => c.FailureCodes == "R-REF-01").ToList();

        Assert.Equal(2, stale.Count);
        Assert.All(stale, c => Assert.Equal("ZZDZIE22", c.CreditorAgent));
    }

    [Fact]
    public void SettledAmount_EqualsTheNetOfCleanRows()
    {
        var clean = fixture.Report.Guardrails.Clean;
        var amounts = fixture.Report.Settlements.ToDictionary(c => c.MsgId, c => c.Amount);

        Assert.All(Expected, row =>
        {
            var net = SettlementValidator.ExpectedNet(clean, row["MerchantName"], row["Currency"],
                DateOnly.Parse(row["WindowStart"], CultureInfo.InvariantCulture), DateOnly.Parse(row["WindowEnd"], CultureInfo.InvariantCulture));
            Assert.Equal(decimal.Parse(row["NetAmount"], CultureInfo.InvariantCulture), net);
            Assert.Equal(net, amounts[row["MsgId"]]);
        });
    }

    [Theory]
    [InlineData("GB82WEST12345698765432", true)]
    [InlineData("GB82WEST12345698765433", false)]
    [InlineData("GB8", false)]
    public void Iban_Mod97(string iban, bool valid) => Assert.Equal(valid, SettlementValidator.IbanIsValid(iban));

    private static List<Dictionary<string, string>> ReadSummary()
    {
        var lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "CardData", "card_settlements.csv"));
        var header = lines[0].Split(';');
        return lines.Skip(1).Select(l => header.Zip(l.Split(';')).ToDictionary(p => p.First, p => p.Second)).ToList();
    }
}
