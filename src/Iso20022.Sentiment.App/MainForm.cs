using System.Globalization;
using System.Text;

namespace Iso20022.Sentiment.App;

/// <summary>Cards page (MainForm.Cards.cs) and sentiment page: train, evaluate and retrain the payment-comment model.</summary>
/// <remarks>ML.NET work runs in <see cref="SentimentModelService"/> and <see cref="Iso20022.Cards.CardMonitorService"/>, off the UI thread.</remarks>
public partial class MainForm : Form
{
    private const string DataFileName = "fintech_reviews_clean.tsv";
    private const string NoValue = "–";
    private const string Ready = "Ready";

    private static readonly Color PositiveColor = Color.FromArgb(0, 120, 0);
    private static readonly Color NegativeColor = Color.FromArgb(190, 0, 0);

    private readonly SentimentModelService _service;
    private readonly Font _selectedTrainerFont;
    private bool _isBusy;

    public MainForm()
    {
        InitializeComponent();

        _service = new SentimentModelService(
            Path.Combine(AppContext.BaseDirectory, "Data", DataFileName),
            Path.Combine(AppContext.BaseDirectory, "Models"));

        txtComment.MaxLength = SentimentModelService.MaxCommentLength;
        nudWeight.Minimum = (decimal)SentimentModelService.MinFeedbackWeight;
        nudWeight.Maximum = (decimal)SentimentModelService.MaxFeedbackWeight;
        nudWeight.Value = (decimal)SentimentModelService.DefaultFeedbackWeight;
        _selectedTrainerFont = new Font(dgvTrainers.Font, FontStyle.Bold);
        Disposed += (_, _) => _selectedTrainerFont.Dispose();
        ConfigureGrids();
        ConfigureCardGrids();
        AcceptButton = btnCardRun;
        tabMain.SelectedIndexChanged += tabMain_SelectedIndexChanged;
    }

    private async void MainForm_Load(object? sender, EventArgs e)
    {
        await RunBusyAsync("Loading...", async () =>
        {
            if (_service.IsTrained)
            {
                var metrics = await Task.Run(_service.EvaluateCurrentModel);
                txtMetrics.Text = FormatMetrics("Saved model, test split", metrics);
                ShowEvaluation(metrics);
            }
            else
            {
                ShowTrainingReport(await Task.Run(_service.TrainFromFile));
            }

            SetButtonsEnabled();
        });
    }

    private async void btnTrain_Click(object? sender, EventArgs e)
    {
        if (_service.IsRetrained && !Confirm("Replace the current model and discard labelled comments?"))
        {
            return;
        }

        await RunBusyAsync("Training...", async () =>
        {
            ShowTrainingReport(await Task.Run(_service.TrainFromFile));
            ClearComparison();
            ClearPrediction();
        });
    }

    private async void btnCompare_Click(object? sender, EventArgs e)
    {
        await RunBusyAsync("Comparing trainers...", async () =>
        {
            ShowTrainerScores(await Task.Run(_service.CompareTrainers));
            tabResults.SelectedTab = tabTrainers;
        });
    }

    private async void btnPredict_Click(object? sender, EventArgs e)
    {
        if (!ValidateComment())
        {
            return;
        }

        var comment = txtComment.Text;
        await RunBusyAsync("Predicting...", async () => ShowPrediction(await Task.Run(() => _service.Predict(comment))));
    }

    private async void btnRetrain_Click(object? sender, EventArgs e)
    {
        if (!ValidateComment() | !ValidateLabelChoice())  // non-short-circuit: show both errors
        {
            return;
        }

        var comment = txtComment.Text;
        var isPositive = rbPositive.Checked;
        var weight = (float)nudWeight.Value;

        await RunBusyAsync("Retraining...", async () =>
        {
            var report = await Task.Run(() => _service.Retrain(comment, isPositive, weight));
            ShowComparison(report);
            ShowPrediction(report.RetrainedPrediction);
            ShowEvaluation(report.RetrainedTestMetrics);
            tabResults.SelectedTab = tabParameters;

            var p = report.Parameters;
            MessageBox.Show(
                this,
                $"Parameters changed: {(p.ParametersDiffer ? "Yes" : "No")}{Environment.NewLine}" +
                $"Weights changed: {p.ChangedWeightCount:N0} of {p.WeightCount:N0}{Environment.NewLine}" +
                $"Bias: {p.OriginalBias:F4} → {p.RetrainedBias:F4}{Environment.NewLine}" +
                $"Prediction: {Describe(report.OriginalPrediction)} → {Describe(report.RetrainedPrediction)}",
                "Retrained",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        });
    }

    private async void btnReset_Click(object? sender, EventArgs e)
    {
        if (!Confirm("Discard the retrained model and labelled comments?"))
        {
            return;
        }

        await RunBusyAsync("Resetting...", async () =>
        {
            await Task.Run(_service.ResetToOriginal);
            ShowEvaluation(await Task.Run(_service.EvaluateCurrentModel));
            ClearComparison();
            ClearPrediction();
        });
    }

    private void txtComment_TextChanged(object? sender, EventArgs e)
    {
        ClearPrediction();
        errorProvider.SetError(txtComment, string.Empty);
    }

    private void rbLabel_CheckedChanged(object? sender, EventArgs e) => errorProvider.SetError(rbNegative, string.Empty);

    /// <summary>Runs one operation at a time, disables input while busy and reports exceptions.</summary>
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
            lblStatus.Text = Ready;
        }
        catch (ArgumentException ex)
        {
            lblStatus.Text = ex.Message;
            MessageBox.Show(this, ex.Message, "Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
        {
            lblStatus.Text = "Error: " + ex.Message;
            MessageBox.Show(this, ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (Exception ex)
        {
            // async void handler: report instead of terminating.
            lblStatus.Text = "Error: " + ex.Message;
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
        btnCardRun.Enabled = idle;
        btnTrain.Enabled = idle;
        btnCompare.Enabled = idle;
        btnPredict.Enabled = idle && _service.IsTrained;
        btnRetrain.Enabled = idle && _service.IsTrained;
        btnReset.Enabled = idle && _service.IsRetrained;
    }

    private bool ValidateComment()
    {
        if (string.IsNullOrWhiteSpace(txtComment.Text))
        {
            errorProvider.SetError(txtComment, "Enter a comment.");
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
            errorProvider.SetError(rbNegative, "Select a label.");
            return false;
        }

        errorProvider.SetError(rbNegative, string.Empty);
        return true;
    }

    private bool Confirm(string question) =>
        MessageBox.Show(this, question, "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
        == DialogResult.Yes;

    private static string Describe(SentimentResult result) =>
        $"{result.Label} ({result.Certainty.ToString("P1", CultureInfo.CurrentCulture)})";

    private void ShowPrediction(SentimentResult result)
    {
        lblPrediction.Text = result.Label;
        lblPrediction.ForeColor = result.IsPositive ? PositiveColor : NegativeColor;
        lblCertainty.Text = result.Certainty.ToString("P1", CultureInfo.CurrentCulture);
        lblModelUsed.Text = $"Model: {result.ModelName}";
        lblScore.Text = result.Score.ToString("+0.000;-0.000;0", CultureInfo.CurrentCulture);
    }

    private void ClearPrediction()
    {
        lblPrediction.Text = NoValue;
        lblPrediction.ForeColor = SystemColors.ControlText;
        lblCertainty.Text = NoValue;
        lblModelUsed.Text = $"Model: {NoValue}";
        lblScore.Text = NoValue;
    }

    private void ShowTrainingReport(TrainingReport report)
    {
        txtMetrics.Text = FormatTrainingReport(report);
        ShowEvaluation(report.TestMetrics);
    }

    /// <summary>Test-split scores of the model currently used for predictions.</summary>
    private void ShowEvaluation(ModelMetrics metrics) =>
        lblEvaluation.Text = string.Create(
            CultureInfo.CurrentCulture,
            $"Accuracy {metrics.Accuracy:P1} · AUC {metrics.AreaUnderRocCurve:F3} · F1 {metrics.F1Score:F3} · Log-loss {metrics.LogLoss:F3}");

    private void ConfigureGrids()
    {
        dgvTrainers.Columns.Add("Trainer", "Trainer");
        dgvTrainers.Columns.Add("Task", "Task");
        dgvTrainers.Columns.Add("Accuracy", "Accuracy");
        dgvTrainers.Columns.Add("Auc", "AUC");
        dgvTrainers.Columns.Add("F1", "F1");
        dgvTrainers.Columns.Add("Rmse", "RMSE");
        dgvTrainers.Columns.Add("RSquared", "R²");
        dgvTrainers.Columns["Trainer"]!.FillWeight = 260;
        dgvTrainers.Columns["Task"]!.FillWeight = 120;

        dgvWeights.Columns.Add("Feature", "Feature (n-gram)");
        dgvWeights.Columns.Add("Original", "Original");
        dgvWeights.Columns.Add("Retrained", "Retrained");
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
        var p = report.Parameters;
        txtComparison.Text = new StringBuilder()
            .AppendLine($"Comment     : \"{report.Comment}\"")
            .AppendLine($"Label       : {(report.LabelIsPositive ? "Positive" : "Negative")} (weight {report.FeedbackWeight:0.#}; {report.FeedbackCount} labelled)")
            .AppendLine($"Prediction  : {Describe(report.OriginalPrediction)} → {Describe(report.RetrainedPrediction)}")
            .AppendLine()
            .AppendLine($"Parameters changed: {(p.ParametersDiffer ? "Yes" : "No")}")
            .AppendLine($"  Bias      : {p.OriginalBias:F4} → {p.RetrainedBias:F4} ({p.BiasChange:+0.0000;-0.0000;0})")
            .AppendLine($"  Weights   : {p.ChangedWeightCount:N0} of {p.WeightCount:N0} changed")
            .AppendLine($"  Largest   : {p.MaxAbsoluteChange:F4}; L2 norm {p.L2NormOfChange:F4}")
            .AppendLine()
            .AppendLine($"Accuracy    : {report.OriginalTestMetrics.Accuracy:P1} → {report.RetrainedTestMetrics.Accuracy:P1}")
            .Append($"AUC         : {report.OriginalTestMetrics.AreaUnderRocCurve:F3} → {report.RetrainedTestMetrics.AreaUnderRocCurve:F3}")
            .ToString();

        dgvWeights.Rows.Clear();
        foreach (var change in p.LargestChanges)
        {
            var index = dgvWeights.Rows.Add(change.Feature, change.Original.ToString("F4"), change.Retrained.ToString("F4"), change.Change.ToString("+0.0000;-0.0000;0"));
            dgvWeights.Rows[index].Cells["Change"].Style.ForeColor = change.Change >= 0 ? PositiveColor : NegativeColor;
        }
    }

    private void ClearComparison()
    {
        txtComparison.Text = string.Empty;
        dgvWeights.Rows.Clear();
    }

    private static string FormatTrainingReport(TrainingReport report)
    {
        var cv = report.CrossValidation;
        return new StringBuilder()
            .AppendLine($"Data        : {Path.GetFileName(report.DataFilePath)}")
            .AppendLine($"Rows        : {report.TotalRows:N0} ({report.PositiveRows:N0} positive, {report.TotalRows - report.PositiveRows:N0} negative)")
            .AppendLine($"Split       : {report.TrainRows:N0} train / {report.TestRows:N0} test")
            .AppendLine($"Algorithm   : {report.Algorithm}")
            .AppendLine($"Features    : {report.FeatureCount:N0}")
            .AppendLine($"Time        : {report.Duration.TotalSeconds:F1} s")
            .AppendLine($"{cv.Folds}-fold CV   : {cv.MeanAccuracy:P1} ± {cv.AccuracyStdDev:P1}; AUC {cv.MeanAreaUnderRocCurve:F3}")
            .AppendLine()
            .Append(FormatMetrics("Test split", report.TestMetrics))
            .ToString();
    }

    private static string FormatMetrics(string title, ModelMetrics metrics) =>
        new StringBuilder()
            .AppendLine(title)
            .AppendLine($"  Accuracy  : {metrics.Accuracy:P1}")
            .AppendLine($"  AUC       : {metrics.AreaUnderRocCurve:F3}")
            .AppendLine($"  F1        : {metrics.F1Score:F3}")
            .AppendLine($"  Log-loss  : {metrics.LogLoss:F3}")
            .AppendLine($"  Precision : positive {metrics.PositivePrecision:F3}, negative {metrics.NegativePrecision:F3}")
            .AppendLine($"  Recall    : positive {metrics.PositiveRecall:F3}, negative {metrics.NegativeRecall:F3}")
            .AppendLine()
            .Append(metrics.ConfusionMatrix)
            .ToString();
}
