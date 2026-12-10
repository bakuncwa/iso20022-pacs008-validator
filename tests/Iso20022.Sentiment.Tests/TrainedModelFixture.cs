namespace Iso20022.Sentiment.Tests;

/// <summary>Trains the model once per test class; tests that change it work on a private copy.</summary>
public sealed class TrainedModelFixture : IDisposable
{
    private readonly List<string> _directories = [];

    public TrainedModelFixture()
    {
        ModelDirectory = NewDirectory();
        Report = new SentimentModelService(DataFile, ModelDirectory).TrainFromFile();
    }

    public static string DataFile => Path.Combine(AppContext.BaseDirectory, "Data", SentimentDataSets.Yelp.FileName);

    public string ModelDirectory { get; }

    public TrainingReport Report { get; }

    /// <summary>A service over a fresh copy of the trained original model, with no retraining or feedback.</summary>
    public SentimentModelService CreateIsolatedService()
    {
        var directory = NewDirectory();
        foreach (var file in new[] { SentimentModelService.FeaturizerFileName, SentimentModelService.OriginalModelFileName })
        {
            File.Copy(Path.Combine(ModelDirectory, file), Path.Combine(directory, file));
        }

        return new SentimentModelService(DataFile, directory);
    }

    public string NewDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "iso20022-sentiment-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        lock (_directories)
        {
            _directories.Add(directory);
        }

        return directory;
    }

    public void Dispose()
    {
        foreach (var directory in _directories.Where(Directory.Exists))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
