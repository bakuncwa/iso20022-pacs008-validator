using System.Globalization;
using System.Text;

namespace Iso20022.Sentiment;

/// <summary>
/// Keeps every comment the user has labelled on the form, in the same tab-separated layout as the data file,
/// so each retrain learns from all feedback given so far and the feedback survives restarts.
/// </summary>
internal sealed class FeedbackStore(string filePath)
{
    private const string Header = "Comment\tSentiment";

    public string FilePath { get; } = filePath;

    public IReadOnlyList<SentimentData> ReadAll()
    {
        if (!File.Exists(FilePath))
        {
            return [];
        }

        var rows = new List<SentimentData>();
        foreach (var line in File.ReadLines(FilePath, Encoding.UTF8).Skip(1))
        {
            var tab = line.LastIndexOf('\t');
            if (tab <= 0 || !int.TryParse(line.AsSpan(tab + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var label) || label is not (0 or 1))
            {
                throw new InvalidDataException($"Feedback file '{FilePath}' has a malformed line: {line}");
            }

            rows.Add(new SentimentData { Comment = line[..tab], Sentiment = label == 1 });
        }

        return rows;
    }

    public void Append(string comment, bool isPositive)
    {
        var isNew = !File.Exists(FilePath);
        using var writer = new StreamWriter(FilePath, append: true, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        if (isNew)
        {
            writer.WriteLine(Header);
        }

        writer.WriteLine($"{Sanitize(comment)}\t{(isPositive ? 1 : 0)}");
    }

    public void Clear()
    {
        if (File.Exists(FilePath))
        {
            File.Delete(FilePath);
        }
    }

    /// <summary>Tabs and line breaks would break the file layout, so they become single spaces.</summary>
    internal static string Sanitize(string comment) =>
        string.Join(' ', comment.Split(['\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
