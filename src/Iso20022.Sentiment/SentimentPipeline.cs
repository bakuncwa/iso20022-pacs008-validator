using Microsoft.ML;
using Microsoft.ML.Trainers;
using Microsoft.ML.Transforms.Text;

namespace Iso20022.Sentiment;

/// <summary>Column names and the estimators shared by training, trainer comparison and retraining.</summary>
public static class SentimentPipeline
{
    public const string CommentColumn = "Comment";
    public const string LabelColumn = "Label";
    public const string FeaturesColumn = "Features";
    public const string WeightColumn = "Weight";

    public const string AlgorithmName = "L-BFGS logistic regression (binary, Platt-calibrated)";

    /// <summary>
    /// L2 penalty chosen by 5-fold cross-validation on the training split (0.01, 0.1, 0.5 and 1 were tried).
    /// L1 is off so every n-gram keeps a weight, which makes the before/after comparison complete.
    /// </summary>
    public const float L2Regularization = 0.1f;

    /// <summary>
    /// Text to numeric features: lower-cased word 1- and 2-grams plus character 4-grams, L2-normalised.
    /// Stop words are kept on purpose: removing them would drop "not", which flips sentiment.
    /// </summary>
    public static IEstimator<ITransformer> BuildFeaturizer(MLContext mlContext)
    {
        ArgumentNullException.ThrowIfNull(mlContext);

        var options = new TextFeaturizingEstimator.Options
        {
            CaseMode = TextNormalizingEstimator.CaseMode.Lower,
            KeepDiacritics = false,
            KeepPunctuations = false,
            KeepNumbers = true,
            WordFeatureExtractor = new WordBagEstimator.Options { NgramLength = 2, UseAllLengths = true },
            CharFeatureExtractor = new WordBagEstimator.Options { NgramLength = 4, UseAllLengths = false },
            Norm = TextFeaturizingEstimator.NormFunction.L2,
        };

        return mlContext.Transforms.Text.FeaturizeText(FeaturesColumn, options, CommentColumn);
    }

    /// <summary>
    /// Logistic regression is the linear model for a yes/no label. The L-BFGS trainer is used rather than SDCA
    /// because it accepts the original model's weights as a starting point, which Part B's retraining needs.
    /// </summary>
    public static LbfgsLogisticRegressionBinaryTrainer BuildTrainer(MLContext mlContext, string? exampleWeightColumn = null)
    {
        ArgumentNullException.ThrowIfNull(mlContext);

        return mlContext.BinaryClassification.Trainers.LbfgsLogisticRegression(new LbfgsLogisticRegressionBinaryTrainer.Options
        {
            LabelColumnName = LabelColumn,
            FeatureColumnName = FeaturesColumn,
            ExampleWeightColumnName = exampleWeightColumn,
            L1Regularization = 0f,
            L2Regularization = L2Regularization,
        });
    }
}
