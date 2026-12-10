namespace Iso20022.Cards.Tests;

/// <summary>Runs the full card pipeline once for the test class collection.</summary>
public sealed class CardRunFixture
{
    public CardRunFixture()
    {
        Paths = CardDataPaths.Default;
        Truth = GroundTruth.Read(Paths.GroundTruth);
        Report = new CardMonitorService(Paths).Run();
    }

    public CardDataPaths Paths { get; }

    public GroundTruth Truth { get; }

    public CardRunReport Report { get; }
}

[CollectionDefinition(Name)]
public sealed class CardRunCollection : ICollectionFixture<CardRunFixture>
{
    public const string Name = "card run";
}
