namespace Iso20022.Sentiment.Tests;

/// <summary>Part A: initialization, training and evaluation from the data file.</summary>
public class TrainingTests(TrainedModelFixture fixture) : IClassFixture<TrainedModelFixture>
{
    private readonly TrainingReport _report = fixture.Report;

    [Fact]
    public void UsesEveryRowWithAnEightyTwentySplit()
    {
        Assert.Equal(996, _report.TotalRows);
        Assert.Equal(_report.TotalRows, _report.TrainRows + _report.TestRows);
        Assert.InRange(_report.TestRows / (double)_report.TotalRows, 0.15, 0.25);
    }

    [Fact]
    public void TestSplitAccuracyAndAucAreHigh()
    {
        Assert.True(_report.TestMetrics.Accuracy >= 0.82, $"Accuracy {_report.TestMetrics.Accuracy:P1}");
        Assert.True(_report.TestMetrics.AreaUnderRocCurve >= 0.90, $"AUC {_report.TestMetrics.AreaUnderRocCurve:F3}");
        Assert.True(_report.TestMetrics.F1Score >= 0.80, $"F1 {_report.TestMetrics.F1Score:F3}");
    }

    [Fact]
    public void CrossValidationAgreesWithTheTestSplit()
    {
        Assert.Equal(5, _report.CrossValidation.Folds);
        Assert.True(_report.CrossValidation.MeanAccuracy >= 0.78, $"CV accuracy {_report.CrossValidation.MeanAccuracy:P1}");
        Assert.True(_report.CrossValidation.AccuracyStdDev < 0.05);
    }

    [Fact]
    public void SavesFeaturizerAndModelSeparately()
    {
        Assert.True(File.Exists(Path.Combine(fixture.ModelDirectory, SentimentModelService.FeaturizerFileName)));
        Assert.True(File.Exists(Path.Combine(fixture.ModelDirectory, SentimentModelService.OriginalModelFileName)));
        Assert.True(_report.FeatureCount > 1000);
    }

    [Fact]
    public void TrainingIsRepeatable()
    {
        var again = new SentimentModelService(TrainedModelFixture.DataFile, fixture.NewDirectory()).TrainFromFile();
        Assert.Equal(_report.TestMetrics.Accuracy, again.TestMetrics.Accuracy);
        Assert.Equal(_report.FeatureCount, again.FeatureCount);
    }

    [Fact]
    public void LogisticRegressionIsTheBestOrTiedLinearTrainer()
    {
        var scores = fixture.CreateIsolatedService().CompareTrainers();
        var selected = Assert.Single(scores, s => s.IsSelected);
        Assert.Equal(5, scores.Count);
        Assert.True(selected.Accuracy >= scores.Max(s => s.Accuracy) - 0.02, string.Join("; ", scores.Select(s => $"{s.Trainer} {s.Accuracy:P1}")));

        var regression = Assert.Single(scores, s => s.Task == "Regression");
        Assert.NotNull(regression.RootMeanSquaredError);
        Assert.NotNull(regression.RSquared);
    }

    [Fact]
    public void MissingDataFileGivesAClearError()
    {
        var service = new SentimentModelService(Path.Combine(fixture.NewDirectory(), "missing.tsv"), fixture.NewDirectory());
        Assert.Throws<FileNotFoundException>(service.TrainFromFile);
    }
}
