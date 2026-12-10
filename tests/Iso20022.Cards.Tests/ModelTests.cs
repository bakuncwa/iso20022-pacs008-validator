namespace Iso20022.Cards.Tests;

[Collection(CardRunCollection.Name)]
public class ModelTests(CardRunFixture fixture)
{
    private CardRunReport Report => fixture.Report;

    [Fact]
    public void AnomalyScore_RanksScenarioAttemptsAboveNormalOnes()
    {
        Assert.True(Report.Anomaly.Auc >= 0.90, $"AUC {Report.Anomaly.Auc:F3}");
        Assert.True(Report.Anomaly.FalseFlagRate <= 0.03, $"false flags {Report.Anomaly.FalseFlagRate:P1}");
    }

    [Fact]
    public void AnomalyFlags_MostCardTestingAttempts()
    {
        var cardTesting = Report.Scores.Where(s => s.Scenario == "S2-CARD-TESTING").ToList();

        Assert.NotEmpty(cardTesting);
        Assert.True(cardTesting.Count(s => s.Flagged) >= cardTesting.Count / 2);
    }

    [Fact]
    public void DeclineModel_UsesNoPostAuthorisationField()
    {
        Assert.DoesNotContain(nameof(PaymentFeatures.Outcome), FeatureBuilder.Categorical);
        Assert.DoesNotContain(nameof(PaymentFeatures.Outcome), FeatureBuilder.Numeric);
    }

    [Fact]
    public void DeclineModel_RanksBetterThanChanceOnNormalTraffic()
    {
        Assert.True(Report.Decline.Auc > 0.5, $"AUC {Report.Decline.Auc:F3}");
        Assert.All(Report.Scores, s => Assert.InRange(s.BankDeclineProbability, 0, 1));
    }

    [Fact]
    public void CardTesting_DeclinesFarExceedTheModelExpectation()
    {
        var cardTesting = Assert.Single(Report.Decline.Scenarios, s => s.Group == "S2-CARD-TESTING");

        Assert.True(cardTesting.Observed > 5 * cardTesting.Expected, $"{cardTesting.Observed} observed, {cardTesting.Expected:F1} expected");
    }

    [Fact]
    public void Monitor_AlertsExactlyOnTheOutageAndCardTestingDays()
    {
        var alerts = Report.MerchantDays.Where(d => d.Alert).Select(d => (d.Merchant, d.Day, d.Kind)).ToList();

        Assert.Equal(
            [("Fabrikam Books", new DateOnly(2026, 11, 24), RateKind.BankDecline), ("Northwind Coffee", new DateOnly(2026, 11, 18), RateKind.GatewayError)],
            alerts);
    }

    [Theory]
    [InlineData(0, 10, 0.5, 1.0)]
    [InlineData(10, 10, 0.5, 1.0 / 1024)]
    [InlineData(5, 10, 0.5, 0.623046875)]
    [InlineData(11, 10, 0.5, 0.0)]
    public void BinomialUpperTail_MatchesExactValues(int k, int n, double p, double expected) =>
        Assert.Equal(expected, MerchantDayMonitor.BinomialUpperTail(k, n, p), 12);

    [Fact]
    public void Auc_IsOneHalfForTiesAndOneForPerfectRanking()
    {
        Assert.Equal(0.5, Ranking.Auc([1, 1, 1, 1], [true, false, true, false]));
        Assert.Equal(1.0, Ranking.Auc([0.1, 0.2, 0.8, 0.9], [false, false, true, true]));
    }
}
