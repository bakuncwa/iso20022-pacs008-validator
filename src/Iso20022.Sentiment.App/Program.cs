namespace Iso20022.Sentiment.App;

internal static class Program
{
    /// <summary>Entry point: starts the sentiment analysis form.</summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
