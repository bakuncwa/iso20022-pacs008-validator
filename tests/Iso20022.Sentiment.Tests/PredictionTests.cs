namespace Iso20022.Sentiment.Tests;

/// <summary>Part A: predicting the sentiment of a comment typed on the form.</summary>
public class PredictionTests(TrainedModelFixture fixture) : IClassFixture<TrainedModelFixture>
{
    private readonly SentimentModelService _service = new(TrainedModelFixture.DataFile, fixture.ModelDirectory);

    [Theory]
    [InlineData("The food was amazing and the staff were so friendly.", true)]
    [InlineData("Great service, delicious pasta, I will definitely be back!", true)]
    [InlineData("The service was terrible and the food was cold.", false)]
    [InlineData("Worst meal I have ever had, never coming back.", false)]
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
        Assert.Throws<InvalidOperationException>(() => untrained.Predict("Nice place."));
    }
}
