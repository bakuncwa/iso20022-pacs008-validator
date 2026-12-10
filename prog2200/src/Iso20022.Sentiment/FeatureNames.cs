namespace Iso20022.Sentiment;

/// <summary>Turns ML.NET text-featurizer slot names into something a person can read.</summary>
public static class FeatureNames
{
    /// <summary>
    /// "Word.not|good" becomes <c>word "not good"</c>; "Char.&lt;␠&gt;|g|o|o" becomes <c>chars "_goo"</c>.
    /// In character n-grams "_" marks a space and "^" / "$" the start and end of the comment.
    /// </summary>
    public static string Describe(string slotName)
    {
        if (string.IsNullOrEmpty(slotName))
        {
            return string.Empty;
        }

        if (slotName.StartsWith("Word.", StringComparison.Ordinal))
        {
            return $"word \"{slotName["Word.".Length..].Replace('|', ' ')}\"";
        }

        if (slotName.StartsWith("Char.", StringComparison.Ordinal))
        {
            var chars = slotName["Char.".Length..]
                .Replace("<␠>", "_", StringComparison.Ordinal)
                .Replace("<␂>", "^", StringComparison.Ordinal)
                .Replace("<␃>", "$", StringComparison.Ordinal)
                .Replace("|", string.Empty, StringComparison.Ordinal);
            return $"chars \"{chars}\"";
        }

        return slotName;
    }
}
