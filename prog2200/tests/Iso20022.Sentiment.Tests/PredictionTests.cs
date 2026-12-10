namespace Iso20022.Sentiment.Tests;

/// <summary>Prediction of a single comment.</summary>
public class PredictionTests(TrainedModelFixture fixture) : IClassFixture<TrainedModelFixture>
{
    private readonly SentimentModelService _service = new(TrainedModelFixture.DataFile, fixture.ModelDirectory);

    [Theory]
    [InlineData("Cash in is fast and the fees are low.", true)]
    [InlineData("Paying bills with this app is quick and easy, very convenient.", true)]
    [InlineData("My card payment was declined twice and the money was still deducted.", false)]
    [InlineData("The transfer failed and customer service never answered about my refund.", false)]
    public void ClassifiesClearCommentsCorrectly(string comment, bool expectedPositive)
    {
        var result = _service.Predict(comment);

        Assert.Equal(expectedPositive, result.IsPositive);
        Assert.InRange(result.Certainty, 0.5f, 1f);
        Assert.Equal("Original", result.ModelName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12345 !!!")]
    public void RejectsCommentsWithoutWords(string comment)
    {
        Assert.Throws<ArgumentException>(() => _service.Predict(comment));
    }

    [Fact]
    public void RejectsOverlongComments()
    {
        Assert.Throws<ArgumentException>(() => _service.Predict(new string('a', SentimentModelService.MaxCommentLength + 1)));
    }

    [Fact]
    public void RequiresATrainedModel()
    {
        var untrained = new SentimentModelService(TrainedModelFixture.DataFile, fixture.NewDirectory());
        Assert.False(untrained.IsTrained);
        Assert.Throws<InvalidOperationException>(() => untrained.Predict("Nice app."));
    }
}
