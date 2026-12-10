namespace Iso20022.Sentiment.Tests;

/// <summary>The data file shipped with the app is clean: one header, two columns, 0/1 labels, no blanks or duplicates.</summary>
public class DataFileTests
{
    private static readonly string[] Lines = File.ReadAllLines(TrainedModelFixture.DataFile);

    [Fact]
    public void HasHeaderAndTwoTabSeparatedColumns()
    {
        Assert.Equal("Comment\tSentiment", Lines[0]);
        Assert.All(Lines.Skip(1), line => Assert.Equal(2, line.Split('\t').Length));
    }

    [Fact]
    public void LabelsAreZeroOrOneAndBalanced()
    {
        var labels = Lines.Skip(1).Select(l => l.Split('\t')[1]).ToList();
        Assert.All(labels, label => Assert.Contains(label, new[] { "0", "1" }));
        Assert.Equal(996, labels.Count);
        Assert.InRange(labels.Count(l => l == "1"), 490, 506);
    }

    [Fact]
    public void CommentsAreTrimmedNonEmptyAndUnique()
    {
        var comments = Lines.Skip(1).Select(l => l.Split('\t')[0]).ToList();
        Assert.All(comments, c => Assert.Equal(c.Trim(), c));
        Assert.DoesNotContain(comments, string.IsNullOrWhiteSpace);
        Assert.Equal(comments.Count, comments.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }
}
