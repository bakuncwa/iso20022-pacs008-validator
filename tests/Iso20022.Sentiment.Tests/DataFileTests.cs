using System.Text.RegularExpressions;

namespace Iso20022.Sentiment.Tests;

/// <summary>The shipped data file: header, two columns, balanced 0/1 labels, clean unique comments, no personal data.</summary>
public class DataFileTests
{
    private static readonly string[] Lines = File.ReadAllLines(TrainedModelFixture.DataFile);
    private static readonly string[][] Rows = Lines.Skip(1).Select(l => l.Split('\t')).ToArray();

    [Fact]
    public void HasHeaderAndTwoTabSeparatedColumns()
    {
        Assert.Equal("Comment\tSentiment", Lines[0]);
        Assert.All(Rows, r => Assert.Equal(2, r.Length));
    }

    [Fact]
    public void LabelsAreZeroOrOneAndBalanced()
    {
        Assert.All(Rows, r => Assert.Contains(r[1], new[] { "0", "1" }));
        Assert.Equal(3202, Rows.Length);
        Assert.Equal(1601, Rows.Count(r => r[1] == "1"));
    }

    [Fact]
    public void CommentsAreTrimmedUniqueAndFourToSixtyWords()
    {
        var comments = Rows.Select(r => r[0]).ToList();
        Assert.All(comments, c => Assert.Equal(c.Trim(), c));
        Assert.All(comments, c => Assert.InRange(c.Split(' ').Length, 4, 60));
        Assert.Equal(comments.Count, comments.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void ContainsNoEmailUrlHandleOrLongDigitRun()
    {
        var personal = new Regex(@"@|https?://|www\.|\d[\d -]{4,}\d");
        Assert.DoesNotContain(Rows, r => personal.IsMatch(r[0]));
    }
}
