# PROG 2200 — Payment Sentiment Model (ML.NET)

A binary sentiment classifier for card and payment comments, with a Windows Forms client for prediction, warm-start retraining and parameter comparison. This folder is separate from the ISO 20022 validator described in the [root README](../README.md); it has its own solution, `Prog2200.Sentiment.sln`, and shares the root `Directory.Build.props` and CI. The client's **Card transactions** page uses `Iso20022.Cards` from the root project (see the root README, *Card Monitoring Models*).

| Project | Role |
|---------|------|
| `src/Iso20022.Sentiment` | Featurizer, trainer, evaluation, prediction, warm-start retraining, parameter comparison (`SentimentModelService`) |
| `src/Iso20022.Sentiment.App` | Windows Forms client (`net10.0-windows`); builds on any OS through `EnableWindowsTargeting`, runs on Windows |
| `tests/Iso20022.Sentiment.Tests` | 39 xUnit tests: data file, accuracy thresholds, prediction, retraining, reset, input validation |

## Data

`src/Iso20022.Sentiment/Data/fintech_reviews_clean.tsv` contains App Store reviews of 32 Philippine e-wallet, payment and banking applications from the Kaggle dataset *Philippine FinTech Apple App Store Reviews* (CC0) [6]. `prepare_fintech_reviews.py` in the same folder rebuilds the file from the download.

| Step | Rule | Rows removed |
|------|------|--------------|
| Label | 1–2 stars → `0`, 4–5 stars → `1`; 3 stars removed | 2,992 |
| Topic | Card or money movement (transfer, payment, refund, cash-in, fee, balance, …) | 21,146 |
| Language | English (stop-word ratio test) | 1,998 |
| Length | 4–60 words after cleaning | 3,492 |
| Privacy | E-mail, URL, @handle or 6+ digit run (phone, account, reference numbers) | 118 |
| Deduplication | Case-insensitive | 6 |
| Label noise | Out-of-fold (5-fold) Naive Bayes probability of the assigned label < 0.05 | 739 (527 labelled `1`, 212 labelled `0`) |
| Balance | All 1,601 remaining positives plus 1,601 sampled negatives (fixed seed) | 6,570 negatives |

Cleaning applies Unicode NFC, removes emoji and symbols, and collapses whitespace. User names, identifiers, dates and titles are never read. Result: 3,202 rows, `Comment` and `Sentiment` (`1` positive, `0` negative), tab-separated.

The label-noise step addresses star ratings that contradict the review text. Users frequently award five stars to support requests (for example *"Please I need my money. I can't open my acc…"*), which would otherwise train the model to treat complaints as positive. The filter is a confident-learning heuristic: a row is removed when a model trained without it assigns its label a probability below 0.05. `DataFileTests` verifies the file's format, balance, uniqueness and the absence of personal data.

## Model

| Stage | Implementation |
|-------|----------------|
| Featurization | `FeaturizeText`: lower-case word 1- and 2-grams and character 4-grams, L2-normalised (55,875 features); stop words retained so negations such as "not" persist |
| Training | `LbfgsLogisticRegression`, binary, Platt-calibrated, L2 = 0.1 (selected by 5-fold cross-validation); 80/20 split with a fixed seed; vocabulary learned from the training split only; featurizer and model saved as separate files |
| Evaluation | `BinaryClassification.Evaluate` on the held-out split plus 5-fold cross-validation on the training split |

| Measure (seed 1) | Value |
|------------------|-------|
| Test accuracy | 94.3% |
| Test AUC | 0.990 |
| Test F1 | 0.942 |
| Test log-loss | 0.200 |
| 5-fold cross-validated accuracy | 94.1% ± 1.0% |

| Actual \ Predicted | Positive | Negative | Recall |
|--------------------|----------|----------|--------|
| Positive | 308 | 19 | 0.942 |
| Negative | 19 | 317 | 0.943 |
| Precision | 0.942 | 0.943 | |

The label-noise filter also removes ambiguous rows from the test split, so these figures overstate accuracy on unfiltered production text. Before filtering, test accuracy was 85.5%.

**Compare Trainers** scores each linear trainer on the same split: L-BFGS logistic regression 94.3%, averaged perceptron 93.8%, SDCA logistic regression 93.7%, linear SVM 93.5%, and online-gradient-descent linear regression on the 0/1 label 87.3% (RMSE 0.435, R² 0.242). L-BFGS is selected because, unlike SDCA, it accepts the original weights as a starting point for retraining [2].

## Client

The **Prediction** group shows the sentiment, the certainty (calibrated probability of the predicted class), the raw linear score before calibration (positive values favour **Positive**), the model in use (original or retrained), and that model's test-split evaluation (accuracy, AUC, F1, log-loss). The evaluation is refreshed after training, retraining and reset.

## Retraining

1. A comment is entered, **Predict** is run, a label (**Positive** or **Negative**) is selected and **Retrain** is run.
2. The saved featurizer and original model are loaded; the original `LinearBinaryModelParameters` (weights and bias) are extracted from the calibrated model.
3. The retraining set is the original training split plus all labelled comments, each weighted by **Weight** (default 25) through an example-weight column.
4. `LbfgsLogisticRegression().Fit(data, originalParameters)` retrains from the original weights. The retrained model is saved and the comment is appended to `Models/sentiment-feedback.tsv`.
5. The client reports whether the parameters changed, the bias before and after, the number of changed weights, the largest and L2 change, the 15 largest changes by n-gram, and the prediction and test accuracy of both models. **Reset** restores the original model and clears the feedback.

Retraining on the labelled comment alone collapses the model: regularisation drives the remaining weights towards zero. Retaining the training split prevents this. Labelling *"Sending money abroad is fast and cheap."* as negative moves its prediction from 92.7% to 2.0% positive while test accuracy remains 94.3%; the largest weight changes are the comment's own n-grams ("and cheap", "cheap", "is fast"). Words absent from the training vocabulary receive no word features on retraining but contribute through character 4-grams.

## Versioning and audit trail

Each train, retrain and reset is recorded in a local SQLite registry (`Registry/model-registry.db`, tables as in `sql/05_model_registry.sql`):

- **Versioning:** `sentiment-v{n}`; a retrained version references the original it was warm-started from (`ParentVersion`). One version is active at a time; the previous one is archived.
- **Archive:** featurizer, model and feedback file are copied to `Registry/archive/{version}/` with SHA-256 checksums, verified when the version is viewed.
- **Evaluation:** test-split metrics are stored per version (`MODEL_EVALUATION`).
- **Audit trail:** append-only `TRAIN`, `RETRAIN`, `RESET`, `REGISTER`, `ARCHIVE`, `ACTIVATE` entries.

The version list in the **Model** group shows a stored version's report and evaluation; the **History** tab lists the audit trail (double-click to open a version). The card transactions page records each run as `card-v{n}` with both models archived.

## Scope relative to pacs.008

The model classifies free text; it does not read ISO 20022 messages. pacs.008 carries free text in `RmtInf/Ustrd` and `InstrForCdtrAgt/InstrInf`, but those fields hold remittance references and instructions rather than customer sentiment, so the model is not applied to them.

## Running

On Windows, open `prog2200/Prog2200.Sentiment.sln` in Visual Studio 2026 (.NET 10 SDK); `Iso20022.Sentiment.App` is the first project and the startup project (launch profile **App** in `Prog2200.Sentiment.slnLaunch`). From the repository root:

```bash
make sentiment-app     # dotnet run --project prog2200/src/Iso20022.Sentiment.App (Windows)
make sentiment-test    # dotnet test prog2200/tests/Iso20022.Sentiment.Tests (any OS)
```

On first start the client trains and saves the sentiment model under `bin/.../Models/`. The **Card transactions** page's **Run** checks the card export, trains the card models and validates the settlements (under 1 s).

## Citations

The pipeline follows Microsoft's sentiment-analysis tutorial [1] and retraining guide [2]; trainer and featurizer options follow the ML.NET API documentation [3][4]. The separate featurizer/model files and the retrain-and-compare approach follow D. Russell's ML.NET demonstration code [5]. Data: Kaggle [6].

## References

[1] Microsoft. (n.d.). *Tutorial: Analyze sentiment of website comments with binary classification in ML.NET*. Microsoft Learn. https://learn.microsoft.com/dotnet/machine-learning/tutorials/sentiment-analysis

[2] Microsoft. (n.d.). *Re-train a model (ML.NET)*. Microsoft Learn. https://learn.microsoft.com/dotnet/machine-learning/how-to-guides/retrain-model-ml-net

[3] Microsoft. (n.d.). *LbfgsLogisticRegressionBinaryTrainer class (ML.NET)*. Microsoft Learn. https://learn.microsoft.com/dotnet/api/microsoft.ml.trainers.lbfgslogisticregressionbinarytrainer

[4] Microsoft. (n.d.). *TextFeaturizingEstimator class (ML.NET)*. Microsoft Learn. https://learn.microsoft.com/dotnet/api/microsoft.ml.transforms.text.textfeaturizingestimator

[5] Russell, D. (2023). *Demo: Sample ML code (Form1.cs) and BuildAndTrainModel()* [Course material]. PROG 2200 Advanced Topics in Programming, Nova Scotia Community College.

[6] bwandowando. (2023). *Philippine FinTech Apple App Store Reviews* [Data set]. Kaggle. CC0: Public Domain. https://www.kaggle.com/datasets/bwandowando/philippine-fintech-apple-app-store-reviews
