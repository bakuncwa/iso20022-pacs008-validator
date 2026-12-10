using System.Text.RegularExpressions;

namespace Iso20022.Sentiment.Tests;

/// <summary>Trains the card &amp; payment review model once for <see cref="FintechDataSetTests"/>.</summary>
public sealed class FintechModelFixture : IDisposable
{
    public FintechModelFixture()
    {
        ModelDirectory = Path.Combine(Path.GetTempPath(), "iso20022-sentiment-tests", Guid.NewGuid().ToString("N"));
        Service = new SentimentModelService(DataFile, ModelDirectory);
        Report = Service.TrainFromFile();
    }

    public static string DataFile => Path.Combine(AppContext.BaseDirectory, "Data", SentimentDataSets.FintechPayments.FileName);

    public string ModelDirectory { get; }

    public SentimentModelService Service { get; }

    public TrainingReport Report { get; }

    public void Dispose()
    {
        if (Directory.Exists(ModelDirectory))
        {
            Directory.Delete(ModelDirectory, recursive: true);
        }
    }
}

/// <summary>The card &amp; payment review data set: a clean file, a model that learns it, and Part B retraining.</summary>
public class FintechDataSetTests(FintechModelFixture fixture) : IClassFixture<FintechModelFixture>
{
    private static readonly string[] Lines = File.ReadAllLines(FintechModelFixture.DataFile);

    [Fact]
    public void HasHeaderTwoColumnsAndExactlyBalancedLabels()
    {
        Assert.Equal("Comment\tSentiment", Lines[0]);
        var rows = Lines.Skip(1).Select(l => l.Split('\t')).ToList();
        Assert.All(rows, r => Assert.Equal(2, r.Length));
        Assert.Equal(4256, rows.Count);
        Assert.Equal(2128, rows.Count(r => r[1] == "1"));
        Assert.Equal(2128, rows.Count(r => r[1] == "0"));
    }

    [Fact]
    public void CommentsAreTrimmedUniqueAndFourToSixtyWords()
    {
        var comments = Lines.Skip(1).Select(l => l.Split('\t')[0]).ToList();
        Assert.All(comments, c => Assert.Equal(c.Trim(), c));
        Assert.All(comments, c => Assert.InRange(c.Split(' ').Length, 4, 60));
        Assert.Equal(comments.Count, comments.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void ContainsNoEmailUrlHandleOrLongDigitRun()
    {
        // Comment column only: the tab before the label must not join a trailing number to the label digit.
        var personal = new Regex(@"@|https?://|www\.|\d[\d -]{4,}\d");
        Assert.DoesNotContain(Lines.Skip(1).Select(l => l.Split('\t')[0]), comment => personal.IsMatch(comment));
    }

    [Fact]
    public void TrainsToHighAccuracy()
    {
        var test = fixture.Report.TestMetrics;
        Assert.Equal(4256, fixture.Report.TotalRows);
        Assert.True(test.Accuracy >= 0.83, $"Accuracy {test.Accuracy:P1}");
        Assert.True(test.AreaUnderRocCurve >= 0.90, $"AUC {test.AreaUnderRocCurve:F3}");
        Assert.True(fixture.Report.CrossValidation.MeanAccuracy >= 0.80, $"CV {fixture.Report.CrossValidation.MeanAccuracy:P1}");
    }

    [Theory]
    [InlineData("My card payment was declined twice and the money was still deducted.", false)]
    [InlineData("The transfer failed and customer service never answered about my refund.", false)]
    [InlineData("Cash in is fast and the fees are low.", true)]
    [InlineData("Paying bills with this app is quick and easy, very convenient.", true)]
    public void PredictsCardAndPaymentComments(string comment, bool expectedPositive)
    {
        var result = fixture.Service.Predict(comment);
        Assert.Equal(expectedPositive, result.IsPositive);
    }

    [Fact]
    public void RetrainingWithTheUsersLabelChangesTheParameters()
    {
        var directory = Path.Combine(Path.GetTempPath(), "iso20022-sentiment-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            foreach (var file in new[] { SentimentModelService.FeaturizerFileName, SentimentModelService.OriginalModelFileName })
            {
                File.Copy(Path.Combine(fixture.ModelDirectory, file), Path.Combine(directory, file));
            }

            var service = new SentimentModelService(FintechModelFixture.DataFile, directory);
            var report = service.Retrain("The refund was reversed to my card the same day.", isPositive: true);

            Assert.True(report.Parameters.ParametersDiffer);
            Assert.True(report.RetrainedPrediction.Probability > report.OriginalPrediction.Probability);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void EveryCataloguedDataSetShipsWithTheAppInItsOwnModelFolder()
    {
        Assert.All(SentimentDataSets.All, d => Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "Data", d.FileName)), d.FileName));
        Assert.Equal(SentimentDataSets.All.Count, SentimentDataSets.All.Select(d => d.ModelFolder).Distinct().Count());
    }
}
