using System.Globalization;
using System.Text;

namespace Iso20022.Sentiment.WinForms;

/// <summary>
/// PROG 2200 Assign #3, sentiment analysis with ML.NET.
/// Part A: the model is initialized, trained and evaluated from the data file; the user types a comment and
/// clicks Guess to see the predicted sentiment and its certainty.
/// Part B: the user gives their own label for the comment and retrains the model; the form then compares the
/// retrained model's parameters with the original model's.
/// </summary>
/// <remarks>
/// Event-handler layout follows the PROG 2200 course demo (D. Russell): btnGuess_Click, btnTrain_Click and
/// btnRetrain_Click. All ML.NET work lives in <see cref="SentimentModelService"/> and runs off the UI thread.
/// </remarks>
public partial class MainForm : Form
{
    private const string NoValue = "–";

    private static readonly Color PositiveColor = Color.FromArgb(0, 120, 0);
    private static readonly Color NegativeColor = Color.FromArgb(190, 0, 0);

    private SentimentDataSet _dataSet = SentimentDataSets.Yelp;
    private SentimentModelService _service;
    private readonly Font _selectedTrainerFont;
    private bool _isBusy;

    public MainForm()
    {
        InitializeComponent();

        _service = CreateService(_dataSet);
        cboDataSet.Items.AddRange([.. SentimentDataSets.All]);
        cboDataSet.SelectedItem = _dataSet;

        txtComment.MaxLength = SentimentModelService.MaxCommentLength;
        nudWeight.Minimum = (decimal)SentimentModelService.MinFeedbackWeight;
        nudWeight.Maximum = (decimal)SentimentModelService.MaxFeedbackWeight;
        nudWeight.Value = (decimal)SentimentModelService.DefaultFeedbackWeight;
        _selectedTrainerFont = new Font(dgvTrainers.Font, FontStyle.Bold);
        Disposed += (_, _) => _selectedTrainerFont.Dispose();
        ConfigureGrids();
    }

    /// <summary>On start-up, load the saved model, or train one from the data file if there is none yet.</summary>
    private async void MainForm_Load(object? sender, EventArgs e) => await LoadModelAsync();

    /// <summary>
    /// Switches to another data set. Each data set has its own saved models and labelled comments, so switching
    /// back later picks up where it left off.
    /// </summary>
    private async void cboDataSet_SelectionChangeCommitted(object? sender, EventArgs e)
    {
        if (_isBusy || cboDataSet.SelectedItem is not SentimentDataSet selected || selected == _dataSet)
        {
            cboDataSet.SelectedItem = _dataSet;
            return;
        }

        _dataSet = selected;
        _service = CreateService(selected);
        ClearComparison();
        ClearPrediction();
        dgvTrainers.Rows.Clear();
        await LoadModelAsync();
    }

    private async Task LoadModelAsync()
    {
        await RunBusyAsync($"Loading the model for {_dataSet.FileName}...", async () =>
        {
            if (_service.IsTrained)
            {
                var metrics = await Task.Run(_service.EvaluateCurrentModel);
                txtMetrics.Text = FormatSavedModel(metrics);
                lblStatus.Text = $"Loaded the saved model for {_dataSet.FileName}. Type a comment and click Guess.";
            }
            else
            {
                var report = await Task.Run(_service.TrainFromFile);
                txtMetrics.Text = FormatTrainingReport(report);
                lblStatus.Text = $"Trained a new model from {_dataSet.FileName}. Type a comment and click Guess.";
            }

            UpdateFeedbackStatus();
        });
    }

    private static SentimentModelService CreateService(SentimentDataSet dataSet) => new(
        Path.Combine(AppContext.BaseDirectory, "Data", dataSet.FileName),
        Path.Combine(AppContext.BaseDirectory, "Models", dataSet.ModelFolder));

    /// <summary>Part A: initialize, train and evaluate the model from the data file.</summary>
    private async void btnTrain_Click(object? sender, EventArgs e)
    {
        if (_service.IsRetrained && !Confirm(
            "Training from the data file replaces the current model and discards every comment you have labelled. Continue?"))
        {
            return;
        }

        await RunBusyAsync("Training and evaluating the model from the data file...", async () =>
        {
            var report = await Task.Run(_service.TrainFromFile);
            txtMetrics.Text = FormatTrainingReport(report);
            ClearComparison();
            ClearPrediction();
            UpdateFeedbackStatus();
            lblStatus.Text = $"Model trained in {report.Duration.TotalSeconds:F1} s: test accuracy {report.TestMetrics.Accuracy:P1}.";
        });
    }

    /// <summary>Scores several linear trainers on the same split, to show why logistic regression was chosen.</summary>
    private async void btnCompare_Click(object? sender, EventArgs e)
    {
        await RunBusyAsync("Comparing linear trainers on the same train/test split...", async () =>
        {
            var scores = await Task.Run(_service.CompareTrainers);
            ShowTrainerScores(scores);
            tabResults.SelectedTab = tabTrainers;
            lblStatus.Text = "Trainer comparison complete. The selected trainer is shown in bold.";
        });
    }

    /// <summary>Part A: predict the sentiment of the comment in the text box.</summary>
    private async void btnGuess_Click(object? sender, EventArgs e)
    {
        if (!ValidateComment())
        {
            return;
        }

        var comment = txtComment.Text;
        await RunBusyAsync("Predicting...", async () =>
        {
            var result = await Task.Run(() => _service.Predict(comment));
            ShowPrediction(result);
            lblStatus.Text = $"The {result.ModelName.ToLowerInvariant()} model predicts {result.Label.ToLowerInvariant()} " +
                $"({result.Certainty:P1} certain). Disagree? Choose your own label and click Retrain Model.";
        });
    }

    /// <summary>
    /// Part B: retrain the model with the user's own label for the comment, then compare the retrained model's
    /// parameters with the original model's.
    /// </summary>
    private async void btnRetrain_Click(object? sender, EventArgs e)
    {
        // Non-short-circuit "|" so both validation errors show at once.
        if (!ValidateComment() | !ValidateLabelChoice())
        {
            return;
        }

        var comment = txtComment.Text;
        var isPositive = rbPositive.Checked;
        var weight = (float)nudWeight.Value;

        await RunBusyAsync("Retraining the model with your label...", async () =>
        {
            var report = await Task.Run(() => _service.Retrain(comment, isPositive, weight));
            ShowComparison(report);
            ShowPrediction(report.RetrainedPrediction);
            UpdateFeedbackStatus();
            tabResults.SelectedTab = tabParameters;

            var parameters = report.Parameters;
            lblStatus.Text = $"Retrained in {report.Duration.TotalSeconds:F1} s. Parameters differ from the original: " +
                $"{(parameters.ParametersDiffer ? "yes" : "no")}.";
            MessageBox.Show(
                this,
                $"The model was retrained with your label ({(isPositive ? "Positive" : "Negative")}).{Environment.NewLine}{Environment.NewLine}" +
                $"Parameters differ from the original model: {(parameters.ParametersDiffer ? "YES" : "NO")}{Environment.NewLine}" +
                $"Weights changed: {parameters.ChangedWeightCount:N0} of {parameters.WeightCount:N0} (largest change {parameters.MaxAbsoluteChange:F4}){Environment.NewLine}" +
                $"Bias: {parameters.OriginalBias:F4} -> {parameters.RetrainedBias:F4}{Environment.NewLine}{Environment.NewLine}" +
                $"Prediction for this comment: {report.OriginalPrediction.Label} ({report.OriginalPrediction.Probability:P1} positive) -> " +
                $"{report.RetrainedPrediction.Label} ({report.RetrainedPrediction.Probability:P1} positive)",
                "Retrained",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        });
    }

    /// <summary>Discards the retrained model and the labelled comments.</summary>
    private async void btnReset_Click(object? sender, EventArgs e)
    {
        if (!Confirm("Discard the retrained model and all the comments you have labelled?"))
        {
            return;
        }

        await RunBusyAsync("Restoring the original model...", async () =>
        {
            await Task.Run(_service.ResetToOriginal);
            ClearComparison();
            ClearPrediction();
            UpdateFeedbackStatus();
            lblStatus.Text = "Back to the original model.";
        });
    }

    private void txtComment_TextChanged(object? sender, EventArgs e)
    {
        // A new comment has not been predicted yet.
        ClearPrediction();
        errorProvider.SetError(txtComment, string.Empty);
    }

    private void rbLabel_CheckedChanged(object? sender, EventArgs e) => errorProvider.SetError(rbNegative, string.Empty);

    /// <summary>
    /// Runs one operation at a time with the buttons disabled and a busy indicator, and turns exceptions into
    /// messages for the user instead of crashing the application.
    /// </summary>
    private async Task RunBusyAsync(string status, Func<Task> operation)
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        SetButtonsEnabled();
        UseWaitCursor = true;
        progressBar.Visible = true;
        lblStatus.Text = status;

        try
        {
            await operation();
        }
        catch (ArgumentException ex)
        {
            lblStatus.Text = ex.Message;
            MessageBox.Show(this, ex.Message, "Check your input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
        {
            lblStatus.Text = "The operation failed: " + ex.Message;
            MessageBox.Show(this, ex.Message, "Sentiment model", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (Exception ex)
        {
            // Last resort for an async void handler: report rather than terminate the application.
            lblStatus.Text = "Unexpected error: " + ex.Message;
            MessageBox.Show(this, ex.ToString(), "Unexpected error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _isBusy = false;
            UseWaitCursor = false;
            progressBar.Visible = false;
            SetButtonsEnabled();
        }
    }

    private void SetButtonsEnabled()
    {
        var idle = !_isBusy;
        cboDataSet.Enabled = idle;
        btnTrain.Enabled = idle;
        btnCompare.Enabled = idle;
        btnGuess.Enabled = idle && _service.IsTrained;
        btnRetrain.Enabled = idle && _service.IsTrained;
        btnReset.Enabled = idle && _service.IsRetrained;
    }

    private bool ValidateComment()
    {
        if (string.IsNullOrWhiteSpace(txtComment.Text))
        {
            errorProvider.SetError(txtComment, "Enter a comment first.");
            txtComment.Focus();
            return false;
        }

        errorProvider.SetError(txtComment, string.Empty);
        return true;
    }

    private bool ValidateLabelChoice()
    {
        if (!rbPositive.Checked && !rbNegative.Checked)
        {
            errorProvider.SetError(rbNegative, "Choose Positive or Negative: the label you think is right.");
            return false;
        }

        errorProvider.SetError(rbNegative, string.Empty);
        return true;
    }

    private bool Confirm(string question) =>
        MessageBox.Show(this, question, "Please confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
        == DialogResult.Yes;

    private void ShowPrediction(SentimentResult result)
    {
        lblGuess.Text = result.Label;
        lblGuess.ForeColor = result.IsPositive ? PositiveColor : NegativeColor;
        lblCertainty.Text = result.Certainty.ToString("P1", CultureInfo.CurrentCulture);
        lblModelUsed.Text = $"Model: {result.ModelName}";
    }

    private void ClearPrediction()
    {
        lblGuess.Text = NoValue;
        lblGuess.ForeColor = SystemColors.ControlText;
        lblCertainty.Text = NoValue;
        lblModelUsed.Text = $"Model: {NoValue}";
    }

    private void UpdateFeedbackStatus()
    {
        var count = _service.FeedbackCount;
        lblFeedback.Text = _service.IsRetrained
            ? $"Labelled comments: {count}. Predictions use the retrained model; parameters are always compared with the original model."
            : $"Labelled comments: {count}. Predictions use the original model trained from {_dataSet.FileName}.";
        SetButtonsEnabled();
    }

    private void ConfigureGrids()
    {
        dgvTrainers.Columns.Add("Trainer", "Trainer");
        dgvTrainers.Columns.Add("Task", "Task");
        dgvTrainers.Columns.Add("Accuracy", "Accuracy");
        dgvTrainers.Columns.Add("Auc", "AUC");
        dgvTrainers.Columns.Add("F1", "F1");
        dgvTrainers.Columns.Add("Rmse", "RMS error");
        dgvTrainers.Columns.Add("RSquared", "R²");
        dgvTrainers.Columns["Trainer"]!.FillWeight = 260;
        dgvTrainers.Columns["Task"]!.FillWeight = 120;

        dgvWeights.Columns.Add("Feature", "Feature (n-gram)");
        dgvWeights.Columns.Add("Original", "Original weight");
        dgvWeights.Columns.Add("Retrained", "Retrained weight");
        dgvWeights.Columns.Add("Change", "Change");
        dgvWeights.Columns["Feature"]!.FillWeight = 160;

        foreach (DataGridViewColumn column in dgvWeights.Columns)
        {
            if (column.Name != "Feature")
            {
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }
    }

    private void ShowTrainerScores(IReadOnlyList<TrainerScore> scores)
    {
        static string Format(double? value, string format) =>
            value is { } v ? v.ToString(format, CultureInfo.CurrentCulture) : NoValue;

        dgvTrainers.Rows.Clear();
        foreach (var score in scores)
        {
            var index = dgvTrainers.Rows.Add(
                score.Trainer,
                score.Task,
                score.Accuracy.ToString("P1", CultureInfo.CurrentCulture),
                Format(score.AreaUnderRocCurve, "F3"),
                Format(score.F1Score, "F3"),
                Format(score.RootMeanSquaredError, "F3"),
                Format(score.RSquared, "F3"));

            if (score.IsSelected)
            {
                dgvTrainers.Rows[index].DefaultCellStyle.Font = _selectedTrainerFont;
            }
        }
    }

    private void ShowComparison(RetrainReport report)
    {
        var parameters = report.Parameters;
        var original = report.OriginalPrediction;
        var retrained = report.RetrainedPrediction;
        var text = new StringBuilder()
            .AppendLine($"Comment        : \"{report.Comment}\"")
            .AppendLine($"Your label     : {(report.UserLabelIsPositive ? "Positive" : "Negative")} (weight {report.FeedbackWeight:0.#}; {report.FeedbackCount} labelled comment(s) in total)")
            .AppendLine($"Prediction     : original {original.Label} ({original.Probability:P1} positive) -> retrained {retrained.Label} ({retrained.Probability:P1} positive)")
            .AppendLine()
            .AppendLine($"PARAMETERS DIFFER FROM THE ORIGINAL MODEL: {(parameters.ParametersDiffer ? "YES" : "NO")}")
            .AppendLine($"  Bias         : {parameters.OriginalBias:F4} -> {parameters.RetrainedBias:F4} (change {parameters.BiasChange:+0.0000;-0.0000;0})")
            .AppendLine($"  Weights      : {parameters.ChangedWeightCount:N0} of {parameters.WeightCount:N0} changed")
            .AppendLine($"  Largest      : {parameters.MaxAbsoluteChange:F4}   L2 norm of all changes: {parameters.L2NormOfChange:F4}")
            .AppendLine()
            .AppendLine($"Test accuracy  : original {report.OriginalTestMetrics.Accuracy:P1} -> retrained {report.RetrainedTestMetrics.Accuracy:P1}")
            .AppendLine($"Test AUC       : original {report.OriginalTestMetrics.AreaUnderRocCurve:F3} -> retrained {report.RetrainedTestMetrics.AreaUnderRocCurve:F3}")
            .AppendLine()
            .Append($"The {parameters.LargestChanges.Count} largest weight changes are listed below (\"_\" = space, \"^\"/\"$\" = start/end of comment).");
        txtComparison.Text = text.ToString();

        dgvWeights.Rows.Clear();
        foreach (var change in parameters.LargestChanges)
        {
            var index = dgvWeights.Rows.Add(change.Feature, change.Original.ToString("F4"), change.Retrained.ToString("F4"), change.Change.ToString("+0.0000;-0.0000;0"));
            dgvWeights.Rows[index].Cells["Change"].Style.ForeColor = change.Change >= 0 ? PositiveColor : NegativeColor;
        }
    }

    private void ClearComparison()
    {
        txtComparison.Text = "Retrain the model (Part B) to compare its parameters with the original model.";
        dgvWeights.Rows.Clear();
    }

    private string FormatTrainingReport(TrainingReport report)
    {
        var cv = report.CrossValidation;
        return new StringBuilder()
            .AppendLine($"Data file   : {Path.GetFileName(report.DataFilePath)}")
            .AppendLine($"Source      : {_dataSet.Source}")
            .AppendLine($"Comments    : {report.TotalRows:N0} ({report.PositiveRows:N0} positive, {report.TotalRows - report.PositiveRows:N0} negative)")
            .AppendLine($"Split       : {report.TrainRows:N0} train / {report.TestRows:N0} test (80/20)")
            .AppendLine($"Algorithm   : {report.Algorithm}")
            .AppendLine($"Features    : {report.FeatureCount:N0} (word 1-2-grams + character 4-grams)")
            .AppendLine($"Trained in  : {report.Duration.TotalSeconds:F1} s")
            .AppendLine()
            .AppendLine($"{cv.Folds}-fold cross-validation (train split)")
            .AppendLine($"  Accuracy  : {cv.MeanAccuracy:P1} +/- {cv.AccuracyStdDev:P1}   AUC {cv.MeanAreaUnderRocCurve:F3}")
            .AppendLine()
            .Append(FormatMetrics("Evaluation on the held-out test split", report.TestMetrics))
            .ToString();
    }

    private string FormatSavedModel(ModelMetrics metrics) =>
        $"Saved model for {_dataSet.FileName} loaded. Click Train & Evaluate to rebuild it from the data file." + Environment.NewLine +
        $"Source: {_dataSet.Source}" + Environment.NewLine + Environment.NewLine +
        FormatMetrics("Current model on the held-out test split", metrics);

    private static string FormatMetrics(string title, ModelMetrics metrics) =>
        new StringBuilder()
            .AppendLine(title)
            .AppendLine($"  Accuracy  : {metrics.Accuracy:P1}")
            .AppendLine($"  AUC       : {metrics.AreaUnderRocCurve:F3}")
            .AppendLine($"  F1 score  : {metrics.F1Score:F3}")
            .AppendLine($"  Log-loss  : {metrics.LogLoss:F3}")
            .AppendLine($"  Precision : positive {metrics.PositivePrecision:F3}, negative {metrics.NegativePrecision:F3}")
            .AppendLine($"  Recall    : positive {metrics.PositiveRecall:F3}, negative {metrics.NegativeRecall:F3}")
            .AppendLine()
            .AppendLine("RMS error and R-squared measure regression; for a positive/negative label")
            .AppendLine("accuracy, AUC and F1 are the appropriate measures (see Compare Trainers).")
            .AppendLine()
            .Append(metrics.ConfusionMatrix)
            .ToString();
}
