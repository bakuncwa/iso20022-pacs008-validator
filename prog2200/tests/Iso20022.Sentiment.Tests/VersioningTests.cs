using Iso20022.ModelRegistry;

namespace Iso20022.Sentiment.Tests;

/// <summary>Train, retrain and reset are versioned, archived and audited in the model registry.</summary>
public class VersioningTests(TrainedModelFixture fixture) : IClassFixture<TrainedModelFixture>
{
    [Fact]
    public void LifecycleIsVersionedArchivedAndAudited()
    {
        var registry = new ModelRegistryStore(fixture.NewDirectory());
        var service = new SentimentModelService(TrainedModelFixture.DataFile, fixture.NewDirectory()) { Registry = registry };
        const string type = SentimentModelService.ModelType;

        var trained = service.TrainFromFile();
        Assert.Equal("sentiment-v1", trained.ModelVersion);

        var retrained = service.Retrain("The transfer went through but the fee was higher than expected.", isPositive: false);
        Assert.Equal("sentiment-v2", retrained.ModelVersion);
        var v2 = registry.GetVersion("sentiment-v2")!;
        Assert.Equal("sentiment-v1", v2.ParentVersion);
        Assert.True(v2.IsActive);
        Assert.False(registry.GetVersion("sentiment-v1")!.IsActive);

        service.ResetToOriginal();
        Assert.Equal("sentiment-v1", registry.GetActive(type)!.ModelVersion);

        Assert.Equal(trained.TestMetrics.Accuracy, registry.GetMetrics("sentiment-v1")["Accuracy"], 12);
        Assert.Equal(retrained.RetrainedTestMetrics.Accuracy, registry.GetMetrics("sentiment-v2")["Accuracy"], 12);
        Assert.Equal(2, registry.GetArtifacts("sentiment-v1").Count);
        Assert.Equal(3, registry.GetArtifacts("sentiment-v2").Count);
        Assert.True(registry.VerifyArchive("sentiment-v1"));
        Assert.True(registry.VerifyArchive("sentiment-v2"));

        // Newest first: v1 activated, v2 reset, v2 retrained, v1 archived, v1 trained.
        Assert.Equal(
            [AuditAction.Activate, AuditAction.Reset, AuditAction.Retrain, AuditAction.Archive, AuditAction.Train],
            registry.GetAuditTrail(type).Select(a => a.Action));
    }

    [Fact]
    public void SavedModelWithoutVersionIsRegisteredOnce()
    {
        var registry = new ModelRegistryStore(fixture.NewDirectory());
        var service = fixture.CreateIsolatedService();
        service = new SentimentModelService(TrainedModelFixture.DataFile, service.ModelDirectory) { Registry = registry };

        var first = service.EnsureRegistered();
        var second = service.EnsureRegistered();

        Assert.Equal("sentiment-v1", first!.ModelVersion);
        Assert.Equal(first.ModelVersion, second!.ModelVersion);
        Assert.Single(registry.GetAuditTrail(SentimentModelService.ModelType));
    }
}
