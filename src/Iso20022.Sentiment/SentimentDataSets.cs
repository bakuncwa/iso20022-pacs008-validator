namespace Iso20022.Sentiment;

/// <summary>A labelled data file the model can be trained from. Each one keeps its own saved models and feedback.</summary>
/// <param name="Name">Name shown in the form's data-set list.</param>
/// <param name="FileName">Tab-separated <c>Comment</c>/<c>Sentiment</c> file under the app's <c>Data</c> folder.</param>
/// <param name="ModelFolder">Sub-folder of the app's <c>Models</c> folder for this data set's models and feedback.</param>
/// <param name="Source">Where the comments come from, for the metrics panel.</param>
public sealed record SentimentDataSet(string Name, string FileName, string ModelFolder, string Source)
{
    public override string ToString() => Name;
}

/// <summary>The data sets shipped with the app.</summary>
public static class SentimentDataSets
{
    /// <summary>
    /// Yelp restaurant reviews from the UCI Sentiment Labelled Sentences dataset: the course demo's data set and the
    /// default for the assignment.
    /// </summary>
    public static readonly SentimentDataSet Yelp = new(
        "Yelp restaurant reviews (course demo data, 996 comments)",
        "yelp_labelled_clean.tsv",
        "yelp",
        "UCI Sentiment Labelled Sentences, Yelp subset (Kotzias et al., 2015)");

    /// <summary>
    /// App Store reviews of Philippine e-wallet, payment and banking apps that mention a card or money movement,
    /// labelled by star rating (1-2 negative, 4-5 positive). Built by Data/prepare_fintech_reviews.py.
    /// </summary>
    public static readonly SentimentDataSet FintechPayments = new(
        "Card & payment app reviews (Kaggle fintech reviews, 4,256 comments)",
        "fintech_reviews_clean.tsv",
        "fintech",
        "Kaggle: Philippine FinTech Apple App Store Reviews (CC0), star rating as label");

    public static IReadOnlyList<SentimentDataSet> All { get; } = [Yelp, FintechPayments];
}
