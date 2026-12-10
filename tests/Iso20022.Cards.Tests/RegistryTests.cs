using Iso20022.ModelRegistry;

namespace Iso20022.Cards.Tests;

/// <summary>Model registry store and versioning of card runs.</summary>
public sealed class RegistryTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "iso20022-registry-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void EachRegistrationArchivesThePreviousActiveVersion()
    {
        var registry = new ModelRegistryStore(_directory);
        var artifact = Path.Combine(_directory, "model.zip");
        File.WriteAllText(artifact, "weights");

        var v1 = registry.Register(Model(artifact, 0.9));
        var v2 = registry.Register(Model(artifact, double.NaN));

        Assert.Equal(("test-v1", "test-v2"), (v1.ModelVersion, v2.ModelVersion));
        Assert.Equal("test-v2", registry.GetActive("TEST")!.ModelVersion);
        Assert.Equal(ModelStatus.Archived, registry.GetVersion("test-v1")!.Status);
        Assert.Equal(0.9, registry.GetMetrics("test-v1")["AUC"]);
        Assert.True(double.IsNaN(registry.GetMetrics("test-v2")["AUC"]));
        Assert.Equal(["test-v2", "test-v1"], registry.GetVersions("TEST").Select(v => v.ModelVersion));

        registry.Activate("test-v1", AuditAction.Reset);
        Assert.Equal("test-v1", registry.GetActive("TEST")!.ModelVersion);
    }

    [Fact]
    public void ArchiveDetectsATamperedFile()
    {
        var registry = new ModelRegistryStore(_directory);
        var artifact = Path.Combine(_directory, "model.zip");
        File.WriteAllText(artifact, "weights");
        var version = registry.Register(Model(artifact, 0.5));

        Assert.True(registry.VerifyArchive(version.ModelVersion));
        File.WriteAllText(Path.Combine(version.ArchivePath, "model.zip"), "changed");
        Assert.False(registry.VerifyArchive(version.ModelVersion));
    }

    [Fact]
    public void CardRunIsRegisteredWithBothModels()
    {
        var registry = new ModelRegistryStore(_directory);
        var service = new CardMonitorService(CardDataPaths.Default) { Registry = registry };

        var report = service.Run();

        Assert.Equal("card-v1", report.ModelVersion);
        Assert.Equal([CardModels.AnomalyModelFileName, CardModels.DeclineModelFileName],
            registry.GetArtifacts("card-v1").Select(a => a.FileName).Order(StringComparer.Ordinal));
        Assert.Equal(report.Anomaly.Auc, registry.GetMetrics("card-v1")["Anomaly.AUC"], 12);
        Assert.Equal(2, registry.GetMetrics("card-v1")["Monitor.Alerts"]);
        Assert.Equal(CardReportText.Format(report), registry.GetVersion("card-v1")!.Report);
    }

    private static NewModelVersion Model(string artifact, double auc) => new(
        "TEST", AuditAction.Train, null, "algorithm", artifact, 10, 5,
        new Dictionary<string, double> { ["AUC"] = auc }, "report", [artifact]);
}
