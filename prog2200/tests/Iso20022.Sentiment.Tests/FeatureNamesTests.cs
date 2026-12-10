namespace Iso20022.Sentiment.Tests;

public class FeatureNamesTests
{
    [Theory]
    [InlineData("Word.great", "word \"great\"")]
    [InlineData("Word.not|good", "word \"not good\"")]
    [InlineData("Char.<␠>|g|o|o", "chars \"_goo\"")]
    [InlineData("Char.<␂>|w|o|w", "chars \"^wow\"")]
    [InlineData("other", "other")]
    [InlineData("", "")]
    public void DescribesSlotNamesReadably(string slotName, string expected)
    {
        Assert.Equal(expected, FeatureNames.Describe(slotName));
    }
}
