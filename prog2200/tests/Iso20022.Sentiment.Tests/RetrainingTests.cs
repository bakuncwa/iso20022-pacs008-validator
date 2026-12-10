namespace Iso20022.Sentiment.Tests;

/// <summary>Retraining with a labelled comment and comparison of original and retrained parameters.</summary>
public class RetrainingTests(TrainedModelFixture fixture) : IClassFixture<TrainedModelFixture>
{
    private const string Comment = "The transfer went through but the fee was higher than expected.";

    [Fact]
    public void RetrainedParametersDifferFromTheOriginal()
    {
        var report = fixture.CreateIsolatedService().Retrain(Comment, isPositive: false);

        Assert.True(report.Parameters.ParametersDiffer);
        Assert.True(report.Parameters.ChangedWeightCount > 0);
        Assert.NotEqual(0f, report.Parameters.BiasChange);
        Assert.Equal(15, report.Parameters.LargestChanges.Count);
        Assert.All(report.Parameters.LargestChanges, c => Assert.StartsWith(c.Feature.StartsWith("word", StringComparison.Ordinal) ? "word" : "chars", c.Feature));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PredictionMovesTowardsTheLabel(bool isPositive)
    {
        var report = fixture.CreateIsolatedService().Retrain(Comment, isPositive);

        if (isPositive)
        {
            Assert.True(report.RetrainedPrediction.Probability > report.OriginalPrediction.Probability);
        }
        else
        {
            Assert.True(report.RetrainedPrediction.Probability < report.OriginalPrediction.Probability);
        }

        Assert.Equal(isPositive, report.RetrainedPrediction.IsPositive);
    }

    [Fact]
    public void DefaultWeightFlipsAConfidentPrediction()
    {
        var service = fixture.CreateIsolatedService();
        const string comment = "Sending money abroad is fast and cheap.";
        Assert.True(service.Predict(comment).IsPositive);

        var report = service.Retrain(comment, isPositive: false);

        Assert.False(report.RetrainedPrediction.IsPositive);
        Assert.False(service.Predict(comment).IsPositive);
        Assert.Equal("Retrained", service.Predict(comment).ModelName);
    }

    [Fact]
    public void RetrainingKeepsWhatTheModelLearnedFromTheFile()
    {
        var report = fixture.CreateIsolatedService().Retrain(Comment, isPositive: false);

        Assert.True(report.RetrainedTestMetrics.Accuracy >= report.OriginalTestMetrics.Accuracy - 0.03,
            $"{report.OriginalTestMetrics.Accuracy:P1} -> {report.RetrainedTestMetrics.Accuracy:P1}");
    }

    [Fact]
    public void FeedbackAccumulatesAndComparisonIsAlwaysAgainstTheOriginal()
    {
        var service = fixture.CreateIsolatedService();
        var first = service.Retrain(Comment, isPositive: false);
        var second = service.Retrain("Easy bill payment, slow refunds.", isPositive: true);

        Assert.Equal(1, first.FeedbackCount);
        Assert.Equal(2, second.FeedbackCount);
        Assert.Equal(2, service.FeedbackCount);
        Assert.Equal(first.Parameters.OriginalBias, second.Parameters.OriginalBias);
        Assert.True(second.Parameters.L2NormOfChange > first.Parameters.L2NormOfChange * 0.5);
    }

    [Fact]
    public void ResetGoesBackToTheOriginalModel()
    {
        var service = fixture.CreateIsolatedService();
        var before = service.Predict(Comment);
        service.Retrain(Comment, isPositive: !before.IsPositive);
        Assert.True(service.IsRetrained);

        service.ResetToOriginal();

        Assert.False(service.IsRetrained);
        Assert.Equal(0, service.FeedbackCount);
        var after = service.Predict(Comment);
        Assert.Equal("Original", after.ModelName);
        Assert.Equal(before.Probability, after.Probability);
    }

    [Fact]
    public void TrainingFromTheFileClearsEarlierRetraining()
    {
        var service = fixture.CreateIsolatedService();
        service.Retrain(Comment, isPositive: true);

        service.TrainFromFile();

        Assert.False(service.IsRetrained);
        Assert.Equal(0, service.FeedbackCount);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    [InlineData(101f)]
    [InlineData(float.NaN)]
    public void RejectsFeedbackWeightOutOfRange(float weight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.CreateIsolatedService().Retrain(Comment, true, weight));
    }

    [Fact]
    public void StoresCommentsWithTabsAndLineBreaksSafely()
    {
        var service = fixture.CreateIsolatedService();
        var report = service.Retrain("Great\tapp,\r\nslow refund.", isPositive: false);

        Assert.Equal("Great app, slow refund.", report.Comment);
        Assert.Equal(1, service.FeedbackCount);
    }
}
