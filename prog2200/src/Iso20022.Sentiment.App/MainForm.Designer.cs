#nullable disable

namespace Iso20022.Sentiment.App
{
    partial class MainForm
    {
        /// <summary>Required designer variable.</summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>Clean up any resources being used.</summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            tabMain = new TabControl();
            pageCards = new TabPage();
            pageSentiment = new TabPage();
            btnCardRun = new Button();
            cboCardVersion = new ComboBox();
            txtCardSummary = new TextBox();
            tabCards = new TabControl();
            pageQuarantine = new TabPage();
            dgvQuarantine = new DataGridView();
            pageAnomalies = new TabPage();
            dgvAnomalies = new DataGridView();
            pageAlerts = new TabPage();
            dgvAlerts = new DataGridView();
            pageSettlements = new TabPage();
            dgvSettlements = new DataGridView();
            pageCardHistory = new TabPage();
            dgvCardHistory = new DataGridView();
            grpModel = new GroupBox();
            btnTrain = new Button();
            btnCompare = new Button();
            cboSentimentVersion = new ComboBox();
            txtMetrics = new TextBox();
            grpPredict = new GroupBox();
            lblComment = new Label();
            txtComment = new TextBox();
            btnPredict = new Button();
            lblPredictionCaption = new Label();
            lblPrediction = new Label();
            lblCertaintyCaption = new Label();
            lblCertainty = new Label();
            lblModelUsed = new Label();
            lblScoreCaption = new Label();
            lblScore = new Label();
            dgvEvaluation = new DataGridView();
            grpRetrain = new GroupBox();
            lblLabel = new Label();
            rbPositive = new RadioButton();
            rbNegative = new RadioButton();
            lblWeight = new Label();
            nudWeight = new NumericUpDown();
            lblWeightHint = new Label();
            btnRetrain = new Button();
            btnReset = new Button();
            tabResults = new TabControl();
            tabTrainers = new TabPage();
            dgvTrainers = new DataGridView();
            tabParameters = new TabPage();
            dgvWeights = new DataGridView();
            txtComparison = new TextBox();
            tabHistory = new TabPage();
            dgvSentimentHistory = new DataGridView();
            statusStrip = new StatusStrip();
            progressBar = new ToolStripProgressBar();
            errorProvider = new ErrorProvider(components);
            tabMain.SuspendLayout();
            pageCards.SuspendLayout();
            pageSentiment.SuspendLayout();
            tabCards.SuspendLayout();
            pageQuarantine.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvEvaluation).BeginInit();
            ((System.ComponentModel.ISupportInitialize)dgvQuarantine).BeginInit();
            pageAnomalies.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvAnomalies).BeginInit();
            pageAlerts.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvAlerts).BeginInit();
            pageSettlements.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvSettlements).BeginInit();
            pageCardHistory.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvCardHistory).BeginInit();
            grpModel.SuspendLayout();
            grpPredict.SuspendLayout();
            grpRetrain.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)nudWeight).BeginInit();
            tabResults.SuspendLayout();
            tabTrainers.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvTrainers).BeginInit();
            tabParameters.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvWeights).BeginInit();
            tabHistory.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvSentimentHistory).BeginInit();
            statusStrip.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)errorProvider).BeginInit();
            SuspendLayout();
            //
            // tabMain
            //
            tabMain.Controls.Add(pageSentiment);
            tabMain.Controls.Add(pageCards);
            tabMain.Dock = DockStyle.Fill;
            tabMain.Location = new Point(0, 0);
            tabMain.Name = "tabMain";
            tabMain.SelectedIndex = 0;
            tabMain.Size = new Size(1112, 756);
            tabMain.TabIndex = 0;
            //
            // pageCards
            //
            pageCards.Controls.Add(btnCardRun);
            pageCards.Controls.Add(cboCardVersion);
            pageCards.Controls.Add(txtCardSummary);
            pageCards.Controls.Add(tabCards);
            pageCards.Location = new Point(4, 24);
            pageCards.Name = "pageCards";
            pageCards.Size = new Size(1104, 728);
            pageCards.TabIndex = 1;
            pageCards.Text = "Card transactions";
            pageCards.UseVisualStyleBackColor = true;
            //
            // btnCardRun
            //
            btnCardRun.Location = new Point(12, 12);
            btnCardRun.Name = "btnCardRun";
            btnCardRun.Size = new Size(150, 30);
            btnCardRun.TabIndex = 0;
            btnCardRun.Text = "&Run";
            btnCardRun.UseVisualStyleBackColor = true;
            btnCardRun.Click += btnCardRun_Click;
            //
            // cboCardVersion
            //
            cboCardVersion.DropDownStyle = ComboBoxStyle.DropDownList;
            cboCardVersion.DropDownWidth = 260;
            cboCardVersion.Location = new Point(168, 16);
            cboCardVersion.Name = "cboCardVersion";
            cboCardVersion.Size = new Size(220, 23);
            cboCardVersion.TabIndex = 1;
            cboCardVersion.SelectionChangeCommitted += cboCardVersion_SelectionChangeCommitted;
            //
            // txtCardSummary
            //
            txtCardSummary.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            txtCardSummary.BackColor = SystemColors.Window;
            txtCardSummary.Font = new Font("Consolas", 8.25F);
            txtCardSummary.Location = new Point(12, 50);
            txtCardSummary.Multiline = true;
            txtCardSummary.Name = "txtCardSummary";
            txtCardSummary.ReadOnly = true;
            txtCardSummary.ScrollBars = ScrollBars.Both;
            txtCardSummary.Size = new Size(500, 666);
            txtCardSummary.TabIndex = 2;
            txtCardSummary.WordWrap = false;
            //
            // tabCards
            //
            tabCards.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            tabCards.Controls.Add(pageQuarantine);
            tabCards.Controls.Add(pageAnomalies);
            tabCards.Controls.Add(pageAlerts);
            tabCards.Controls.Add(pageSettlements);
            tabCards.Controls.Add(pageCardHistory);
            tabCards.Location = new Point(524, 12);
            tabCards.Name = "tabCards";
            tabCards.SelectedIndex = 0;
            tabCards.Size = new Size(580, 712);
            tabCards.TabIndex = 3;
            //
            // pageQuarantine
            //
            pageQuarantine.Controls.Add(dgvQuarantine);
            pageQuarantine.Location = new Point(4, 24);
            pageQuarantine.Name = "pageQuarantine";
            pageQuarantine.Padding = new Padding(3);
            pageQuarantine.Size = new Size(572, 656);
            pageQuarantine.TabIndex = 0;
            pageQuarantine.Text = "Quarantine";
            pageQuarantine.UseVisualStyleBackColor = true;
            //
            // dgvQuarantine
            //
            dgvQuarantine.AllowUserToAddRows = false;
            dgvQuarantine.AllowUserToDeleteRows = false;
            dgvQuarantine.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvQuarantine.BackgroundColor = SystemColors.Window;
            dgvQuarantine.Dock = DockStyle.Fill;
            dgvQuarantine.Location = new Point(3, 3);
            dgvQuarantine.Name = "dgvQuarantine";
            dgvQuarantine.ReadOnly = true;
            dgvQuarantine.RowHeadersVisible = false;
            dgvQuarantine.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvQuarantine.Size = new Size(566, 650);
            dgvQuarantine.TabIndex = 0;
            //
            // pageAnomalies
            //
            pageAnomalies.Controls.Add(dgvAnomalies);
            pageAnomalies.Location = new Point(4, 24);
            pageAnomalies.Name = "pageAnomalies";
            pageAnomalies.Padding = new Padding(3);
            pageAnomalies.Size = new Size(572, 656);
            pageAnomalies.TabIndex = 1;
            pageAnomalies.Text = "Anomalies";
            pageAnomalies.UseVisualStyleBackColor = true;
            //
            // dgvAnomalies
            //
            dgvAnomalies.AllowUserToAddRows = false;
            dgvAnomalies.AllowUserToDeleteRows = false;
            dgvAnomalies.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvAnomalies.BackgroundColor = SystemColors.Window;
            dgvAnomalies.Dock = DockStyle.Fill;
            dgvAnomalies.Location = new Point(3, 3);
            dgvAnomalies.Name = "dgvAnomalies";
            dgvAnomalies.ReadOnly = true;
            dgvAnomalies.RowHeadersVisible = false;
            dgvAnomalies.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvAnomalies.Size = new Size(566, 650);
            dgvAnomalies.TabIndex = 0;
            //
            // pageAlerts
            //
            pageAlerts.Controls.Add(dgvAlerts);
            pageAlerts.Location = new Point(4, 24);
            pageAlerts.Name = "pageAlerts";
            pageAlerts.Padding = new Padding(3);
            pageAlerts.Size = new Size(572, 656);
            pageAlerts.TabIndex = 2;
            pageAlerts.Text = "Alerts";
            pageAlerts.UseVisualStyleBackColor = true;
            //
            // dgvAlerts
            //
            dgvAlerts.AllowUserToAddRows = false;
            dgvAlerts.AllowUserToDeleteRows = false;
            dgvAlerts.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvAlerts.BackgroundColor = SystemColors.Window;
            dgvAlerts.Dock = DockStyle.Fill;
            dgvAlerts.Location = new Point(3, 3);
            dgvAlerts.Name = "dgvAlerts";
            dgvAlerts.ReadOnly = true;
            dgvAlerts.RowHeadersVisible = false;
            dgvAlerts.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvAlerts.Size = new Size(566, 650);
            dgvAlerts.TabIndex = 0;
            //
            // pageSettlements
            //
            pageSettlements.Controls.Add(dgvSettlements);
            pageSettlements.Location = new Point(4, 24);
            pageSettlements.Name = "pageSettlements";
            pageSettlements.Padding = new Padding(3);
            pageSettlements.Size = new Size(572, 656);
            pageSettlements.TabIndex = 3;
            pageSettlements.Text = "Settlements";
            pageSettlements.UseVisualStyleBackColor = true;
            //
            // dgvSettlements
            //
            dgvSettlements.AllowUserToAddRows = false;
            dgvSettlements.AllowUserToDeleteRows = false;
            dgvSettlements.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvSettlements.BackgroundColor = SystemColors.Window;
            dgvSettlements.Dock = DockStyle.Fill;
            dgvSettlements.Location = new Point(3, 3);
            dgvSettlements.Name = "dgvSettlements";
            dgvSettlements.ReadOnly = true;
            dgvSettlements.RowHeadersVisible = false;
            dgvSettlements.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvSettlements.Size = new Size(566, 650);
            dgvSettlements.TabIndex = 0;
            //
            // pageCardHistory
            //
            pageCardHistory.Controls.Add(dgvCardHistory);
            pageCardHistory.Location = new Point(4, 24);
            pageCardHistory.Name = "pageCardHistory";
            pageCardHistory.Padding = new Padding(3);
            pageCardHistory.Size = new Size(572, 656);
            pageCardHistory.TabIndex = 4;
            pageCardHistory.Text = "History";
            pageCardHistory.UseVisualStyleBackColor = true;
            //
            // dgvCardHistory
            //
            dgvCardHistory.AllowUserToAddRows = false;
            dgvCardHistory.AllowUserToDeleteRows = false;
            dgvCardHistory.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvCardHistory.BackgroundColor = SystemColors.Window;
            dgvCardHistory.Dock = DockStyle.Fill;
            dgvCardHistory.Location = new Point(3, 3);
            dgvCardHistory.Name = "dgvCardHistory";
            dgvCardHistory.ReadOnly = true;
            dgvCardHistory.RowHeadersVisible = false;
            dgvCardHistory.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvCardHistory.TabIndex = 0;
            //
            // pageSentiment
            //
            pageSentiment.Controls.Add(grpModel);
            pageSentiment.Controls.Add(grpPredict);
            pageSentiment.Controls.Add(grpRetrain);
            pageSentiment.Controls.Add(tabResults);
            pageSentiment.Location = new Point(4, 24);
            pageSentiment.Name = "pageSentiment";
            pageSentiment.Size = new Size(1104, 728);
            pageSentiment.TabIndex = 0;
            pageSentiment.Text = "Sentiment";
            pageSentiment.UseVisualStyleBackColor = true;
            //
            // grpModel
            //
            grpModel.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            grpModel.Controls.Add(btnTrain);
            grpModel.Controls.Add(btnCompare);
            grpModel.Controls.Add(cboSentimentVersion);
            grpModel.Controls.Add(txtMetrics);
            grpModel.Location = new Point(12, 12);
            grpModel.Name = "grpModel";
            grpModel.Size = new Size(500, 300);
            grpModel.TabIndex = 0;
            grpModel.TabStop = false;
            grpModel.Text = "Model";
            //
            // btnTrain
            //
            btnTrain.Location = new Point(12, 24);
            btnTrain.Name = "btnTrain";
            btnTrain.Size = new Size(150, 30);
            btnTrain.TabIndex = 0;
            btnTrain.Text = "&Train && Evaluate";
            btnTrain.UseVisualStyleBackColor = true;
            btnTrain.Click += btnTrain_Click;
            //
            // btnCompare
            //
            btnCompare.Location = new Point(168, 24);
            btnCompare.Name = "btnCompare";
            btnCompare.Size = new Size(150, 30);
            btnCompare.TabIndex = 1;
            btnCompare.Text = "&Compare Trainers";
            btnCompare.UseVisualStyleBackColor = true;
            btnCompare.Click += btnCompare_Click;
            //
            // cboSentimentVersion
            //
            cboSentimentVersion.DropDownStyle = ComboBoxStyle.DropDownList;
            cboSentimentVersion.DropDownWidth = 260;
            cboSentimentVersion.Location = new Point(324, 28);
            cboSentimentVersion.Name = "cboSentimentVersion";
            cboSentimentVersion.Size = new Size(164, 23);
            cboSentimentVersion.TabIndex = 2;
            cboSentimentVersion.SelectionChangeCommitted += cboSentimentVersion_SelectionChangeCommitted;
            //
            // txtMetrics
            //
            txtMetrics.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            txtMetrics.BackColor = SystemColors.Window;
            txtMetrics.Font = new Font("Consolas", 8.25F);
            txtMetrics.Location = new Point(12, 62);
            txtMetrics.Multiline = true;
            txtMetrics.Name = "txtMetrics";
            txtMetrics.ReadOnly = true;
            txtMetrics.ScrollBars = ScrollBars.Both;
            txtMetrics.Size = new Size(476, 226);
            txtMetrics.TabIndex = 3;
            txtMetrics.WordWrap = false;
            //
            // grpPredict
            //
            grpPredict.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            grpPredict.Controls.Add(lblComment);
            grpPredict.Controls.Add(txtComment);
            grpPredict.Controls.Add(btnPredict);
            grpPredict.Controls.Add(lblPredictionCaption);
            grpPredict.Controls.Add(lblPrediction);
            grpPredict.Controls.Add(lblCertaintyCaption);
            grpPredict.Controls.Add(lblCertainty);
            grpPredict.Controls.Add(lblModelUsed);
            grpPredict.Controls.Add(lblScoreCaption);
            grpPredict.Controls.Add(lblScore);
            grpPredict.Controls.Add(dgvEvaluation);
            grpPredict.Location = new Point(12, 318);
            grpPredict.Name = "grpPredict";
            grpPredict.Size = new Size(500, 240);
            grpPredict.TabIndex = 1;
            grpPredict.TabStop = false;
            grpPredict.Text = "Prediction";
            //
            // lblComment
            //
            lblComment.AutoSize = true;
            lblComment.Location = new Point(12, 24);
            lblComment.Name = "lblComment";
            lblComment.Size = new Size(64, 15);
            lblComment.TabIndex = 0;
            lblComment.Text = "Co&mment:";
            //
            // txtComment
            //
            txtComment.Location = new Point(12, 44);
            txtComment.MaxLength = 1000;
            txtComment.Multiline = true;
            txtComment.Name = "txtComment";
            txtComment.ScrollBars = ScrollBars.Vertical;
            txtComment.Size = new Size(460, 60);
            txtComment.TabIndex = 1;
            txtComment.TextChanged += txtComment_TextChanged;
            //
            // btnPredict
            //
            btnPredict.Location = new Point(12, 114);
            btnPredict.Name = "btnPredict";
            btnPredict.Size = new Size(100, 30);
            btnPredict.TabIndex = 2;
            btnPredict.Text = "&Predict";
            btnPredict.UseVisualStyleBackColor = true;
            btnPredict.Click += btnPredict_Click;
            //
            // lblPredictionCaption
            //
            lblPredictionCaption.AutoSize = true;
            lblPredictionCaption.Location = new Point(124, 112);
            lblPredictionCaption.Name = "lblPredictionCaption";
            lblPredictionCaption.Size = new Size(65, 15);
            lblPredictionCaption.TabIndex = 3;
            lblPredictionCaption.Text = "Sentiment:";
            //
            // lblPrediction
            //
            lblPrediction.AutoSize = true;
            lblPrediction.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblPrediction.Location = new Point(200, 112);
            lblPrediction.Name = "lblPrediction";
            lblPrediction.Size = new Size(15, 15);
            lblPrediction.TabIndex = 4;
            lblPrediction.Text = "–";
            //
            // lblCertaintyCaption
            //
            lblCertaintyCaption.AutoSize = true;
            lblCertaintyCaption.Location = new Point(124, 134);
            lblCertaintyCaption.Name = "lblCertaintyCaption";
            lblCertaintyCaption.Size = new Size(58, 15);
            lblCertaintyCaption.TabIndex = 5;
            lblCertaintyCaption.Text = "Certainty:";
            //
            // lblCertainty
            //
            lblCertainty.AutoSize = true;
            lblCertainty.Location = new Point(200, 134);
            lblCertainty.Name = "lblCertainty";
            lblCertainty.Size = new Size(12, 15);
            lblCertainty.TabIndex = 6;
            lblCertainty.Text = "–";
            //
            // lblModelUsed
            //
            lblModelUsed.AutoSize = true;
            lblModelUsed.ForeColor = SystemColors.GrayText;
            lblModelUsed.Location = new Point(300, 112);
            lblModelUsed.Name = "lblModelUsed";
            lblModelUsed.Size = new Size(55, 15);
            lblModelUsed.TabIndex = 7;
            lblModelUsed.Text = "Model: –";
            //
            // lblScoreCaption
            //
            lblScoreCaption.AutoSize = true;
            lblScoreCaption.Location = new Point(124, 156);
            lblScoreCaption.Name = "lblScoreCaption";
            lblScoreCaption.Size = new Size(39, 15);
            lblScoreCaption.TabIndex = 8;
            lblScoreCaption.Text = "Score:";
            //
            // lblScore
            //
            lblScore.AutoSize = true;
            lblScore.Location = new Point(200, 156);
            lblScore.Name = "lblScore";
            lblScore.Size = new Size(12, 15);
            lblScore.TabIndex = 9;
            lblScore.Text = "–";
            //
            // dgvEvaluation
            //
            dgvEvaluation.AllowUserToAddRows = false;
            dgvEvaluation.AllowUserToDeleteRows = false;
            dgvEvaluation.AllowUserToResizeColumns = false;
            dgvEvaluation.AllowUserToResizeRows = false;
            dgvEvaluation.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvEvaluation.BackgroundColor = SystemColors.Window;
            dgvEvaluation.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgvEvaluation.Location = new Point(12, 180);
            dgvEvaluation.MultiSelect = false;
            dgvEvaluation.Name = "dgvEvaluation";
            dgvEvaluation.ReadOnly = true;
            dgvEvaluation.RowHeadersVisible = false;
            dgvEvaluation.ScrollBars = ScrollBars.None;
            dgvEvaluation.Size = new Size(476, 48);
            dgvEvaluation.TabIndex = 10;
            dgvEvaluation.TabStop = false;
            //
            // grpRetrain
            //
            grpRetrain.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            grpRetrain.Controls.Add(lblLabel);
            grpRetrain.Controls.Add(rbPositive);
            grpRetrain.Controls.Add(rbNegative);
            grpRetrain.Controls.Add(lblWeight);
            grpRetrain.Controls.Add(nudWeight);
            grpRetrain.Controls.Add(lblWeightHint);
            grpRetrain.Controls.Add(btnRetrain);
            grpRetrain.Controls.Add(btnReset);
            grpRetrain.Location = new Point(12, 564);
            grpRetrain.Name = "grpRetrain";
            grpRetrain.Size = new Size(500, 140);
            grpRetrain.TabIndex = 2;
            grpRetrain.TabStop = false;
            grpRetrain.Text = "Retraining";
            //
            // lblLabel
            //
            lblLabel.AutoSize = true;
            lblLabel.Location = new Point(12, 28);
            lblLabel.Name = "lblLabel";
            lblLabel.Size = new Size(38, 15);
            lblLabel.TabIndex = 0;
            lblLabel.Text = "Label:";
            //
            // rbPositive
            //
            rbPositive.AutoSize = true;
            rbPositive.Location = new Point(200, 26);
            rbPositive.Name = "rbPositive";
            rbPositive.Size = new Size(68, 19);
            rbPositive.TabIndex = 1;
            rbPositive.TabStop = true;
            rbPositive.Text = "P&ositive";
            rbPositive.UseVisualStyleBackColor = true;
            rbPositive.CheckedChanged += rbLabel_CheckedChanged;
            //
            // rbNegative
            //
            rbNegative.AutoSize = true;
            rbNegative.Location = new Point(290, 26);
            rbNegative.Name = "rbNegative";
            rbNegative.Size = new Size(72, 19);
            rbNegative.TabIndex = 2;
            rbNegative.TabStop = true;
            rbNegative.Text = "&Negative";
            rbNegative.UseVisualStyleBackColor = true;
            rbNegative.CheckedChanged += rbLabel_CheckedChanged;
            //
            // lblWeight
            //
            lblWeight.AutoSize = true;
            lblWeight.Location = new Point(12, 60);
            lblWeight.Name = "lblWeight";
            lblWeight.Size = new Size(48, 15);
            lblWeight.TabIndex = 3;
            lblWeight.Text = "&Weight:";
            //
            // nudWeight
            //
            nudWeight.Location = new Point(200, 57);
            nudWeight.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            nudWeight.Name = "nudWeight";
            nudWeight.Size = new Size(70, 23);
            nudWeight.TabIndex = 4;
            nudWeight.Value = new decimal(new int[] { 25, 0, 0, 0 });
            //
            // lblWeightHint
            //
            lblWeightHint.ForeColor = SystemColors.GrayText;
            lblWeightHint.Location = new Point(276, 54);
            lblWeightHint.Name = "lblWeightHint";
            lblWeightHint.Size = new Size(212, 32);
            lblWeightHint.TabIndex = 5;
            lblWeightHint.Text = "rows per comment";
            //
            // btnRetrain
            //
            btnRetrain.Location = new Point(12, 94);
            btnRetrain.Name = "btnRetrain";
            btnRetrain.Size = new Size(150, 30);
            btnRetrain.TabIndex = 6;
            btnRetrain.Text = "&Retrain";
            btnRetrain.UseVisualStyleBackColor = true;
            btnRetrain.Click += btnRetrain_Click;
            //
            // btnReset
            //
            btnReset.Location = new Point(168, 94);
            btnReset.Name = "btnReset";
            btnReset.Size = new Size(150, 30);
            btnReset.TabIndex = 7;
            btnReset.Text = "Re&set";
            btnReset.UseVisualStyleBackColor = true;
            btnReset.Click += btnReset_Click;
            //
            // tabResults
            //
            tabResults.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            tabResults.Controls.Add(tabTrainers);
            tabResults.Controls.Add(tabParameters);
            tabResults.Controls.Add(tabHistory);
            tabResults.Location = new Point(524, 12);
            tabResults.Name = "tabResults";
            tabResults.SelectedIndex = 0;
            tabResults.Size = new Size(568, 712);
            tabResults.TabIndex = 3;
            //
            // tabTrainers
            //
            tabTrainers.Controls.Add(dgvTrainers);
            tabTrainers.Location = new Point(4, 24);
            tabTrainers.Name = "tabTrainers";
            tabTrainers.Padding = new Padding(3);
            tabTrainers.Size = new Size(556, 644);
            tabTrainers.TabIndex = 0;
            tabTrainers.Text = "Trainer comparison";
            tabTrainers.UseVisualStyleBackColor = true;
            //
            // dgvTrainers
            //
            dgvTrainers.AllowUserToAddRows = false;
            dgvTrainers.AllowUserToDeleteRows = false;
            dgvTrainers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvTrainers.BackgroundColor = SystemColors.Window;
            dgvTrainers.Dock = DockStyle.Fill;
            dgvTrainers.Location = new Point(3, 3);
            dgvTrainers.Name = "dgvTrainers";
            dgvTrainers.ReadOnly = true;
            dgvTrainers.RowHeadersVisible = false;
            dgvTrainers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvTrainers.Size = new Size(550, 638);
            dgvTrainers.TabIndex = 0;
            //
            // tabParameters
            //
            tabParameters.Controls.Add(dgvWeights);
            tabParameters.Controls.Add(txtComparison);
            tabParameters.Location = new Point(4, 24);
            tabParameters.Name = "tabParameters";
            tabParameters.Padding = new Padding(3);
            tabParameters.Size = new Size(556, 644);
            tabParameters.TabIndex = 1;
            tabParameters.Text = "Parameter comparison";
            tabParameters.UseVisualStyleBackColor = true;
            //
            // dgvWeights
            //
            dgvWeights.AllowUserToAddRows = false;
            dgvWeights.AllowUserToDeleteRows = false;
            dgvWeights.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvWeights.BackgroundColor = SystemColors.Window;
            dgvWeights.Dock = DockStyle.Fill;
            dgvWeights.Location = new Point(3, 203);
            dgvWeights.Name = "dgvWeights";
            dgvWeights.ReadOnly = true;
            dgvWeights.RowHeadersVisible = false;
            dgvWeights.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvWeights.Size = new Size(550, 438);
            dgvWeights.TabIndex = 1;
            //
            // txtComparison
            //
            txtComparison.BackColor = SystemColors.Window;
            txtComparison.Dock = DockStyle.Top;
            txtComparison.Font = new Font("Consolas", 8.25F);
            txtComparison.Location = new Point(3, 3);
            txtComparison.Multiline = true;
            txtComparison.Name = "txtComparison";
            txtComparison.ReadOnly = true;
            txtComparison.ScrollBars = ScrollBars.Both;
            txtComparison.Size = new Size(550, 200);
            txtComparison.TabIndex = 0;
            txtComparison.WordWrap = false;
            //
            // tabHistory
            //
            tabHistory.Controls.Add(dgvSentimentHistory);
            tabHistory.Location = new Point(4, 24);
            tabHistory.Name = "tabHistory";
            tabHistory.Padding = new Padding(3);
            tabHistory.Size = new Size(556, 644);
            tabHistory.TabIndex = 2;
            tabHistory.Text = "History";
            tabHistory.UseVisualStyleBackColor = true;
            //
            // dgvSentimentHistory
            //
            dgvSentimentHistory.AllowUserToAddRows = false;
            dgvSentimentHistory.AllowUserToDeleteRows = false;
            dgvSentimentHistory.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvSentimentHistory.BackgroundColor = SystemColors.Window;
            dgvSentimentHistory.Dock = DockStyle.Fill;
            dgvSentimentHistory.Location = new Point(3, 3);
            dgvSentimentHistory.Name = "dgvSentimentHistory";
            dgvSentimentHistory.ReadOnly = true;
            dgvSentimentHistory.RowHeadersVisible = false;
            dgvSentimentHistory.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvSentimentHistory.TabIndex = 0;
            //
            // statusStrip
            //
            statusStrip.Items.AddRange(new ToolStripItem[] { progressBar });
            statusStrip.Location = new Point(0, 756);
            statusStrip.Name = "statusStrip";
            statusStrip.Size = new Size(1112, 22);
            statusStrip.TabIndex = 4;
            //
            // progressBar
            //
            progressBar.Name = "progressBar";
            progressBar.Size = new Size(100, 16);
            progressBar.Style = ProgressBarStyle.Marquee;
            progressBar.Visible = false;
            //
            // errorProvider
            //
            errorProvider.BlinkStyle = ErrorBlinkStyle.NeverBlink;
            errorProvider.ContainerControl = this;
            //
            // MainForm
            //
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1112, 778);
            Controls.Add(tabMain);
            Controls.Add(statusStrip);
            MinimumSize = new Size(1020, 817);
            Name = "MainForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "ISO 20022 Payments";
            Load += MainForm_Load;
            tabMain.ResumeLayout(false);
            pageCards.ResumeLayout(false);
            pageCards.PerformLayout();
            pageSentiment.ResumeLayout(false);
            tabCards.ResumeLayout(false);
            pageQuarantine.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvEvaluation).EndInit();
            ((System.ComponentModel.ISupportInitialize)dgvQuarantine).EndInit();
            pageAnomalies.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvAnomalies).EndInit();
            pageAlerts.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvAlerts).EndInit();
            pageSettlements.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvSettlements).EndInit();
            pageCardHistory.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvCardHistory).EndInit();
            grpModel.ResumeLayout(false);
            grpModel.PerformLayout();
            grpPredict.ResumeLayout(false);
            grpPredict.PerformLayout();
            grpRetrain.ResumeLayout(false);
            grpRetrain.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)nudWeight).EndInit();
            tabResults.ResumeLayout(false);
            tabTrainers.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvTrainers).EndInit();
            tabParameters.ResumeLayout(false);
            tabParameters.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)dgvWeights).EndInit();
            tabHistory.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvSentimentHistory).EndInit();
            statusStrip.ResumeLayout(false);
            statusStrip.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)errorProvider).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private TabControl tabMain;
        private TabPage pageCards;
        private TabPage pageSentiment;
        private Button btnCardRun;
        private ComboBox cboCardVersion;
        private TabPage pageCardHistory;
        private DataGridView dgvCardHistory;
        private TextBox txtCardSummary;
        private TabControl tabCards;
        private TabPage pageQuarantine;
        private DataGridView dgvQuarantine;
        private TabPage pageAnomalies;
        private DataGridView dgvAnomalies;
        private TabPage pageAlerts;
        private DataGridView dgvAlerts;
        private TabPage pageSettlements;
        private DataGridView dgvSettlements;
        private GroupBox grpModel;
        private Button btnTrain;
        private Button btnCompare;
        private ComboBox cboSentimentVersion;
        private TabPage tabHistory;
        private DataGridView dgvSentimentHistory;
        private TextBox txtMetrics;
        private GroupBox grpPredict;
        private Label lblComment;
        private TextBox txtComment;
        private Button btnPredict;
        private Label lblPredictionCaption;
        private Label lblPrediction;
        private Label lblCertaintyCaption;
        private Label lblCertainty;
        private Label lblModelUsed;
        private Label lblScoreCaption;
        private Label lblScore;
        private DataGridView dgvEvaluation;
        private GroupBox grpRetrain;
        private Label lblLabel;
        private RadioButton rbPositive;
        private RadioButton rbNegative;
        private Label lblWeight;
        private NumericUpDown nudWeight;
        private Label lblWeightHint;
        private Button btnRetrain;
        private Button btnReset;
        private TabControl tabResults;
        private TabPage tabTrainers;
        private DataGridView dgvTrainers;
        private TabPage tabParameters;
        private DataGridView dgvWeights;
        private TextBox txtComparison;
        private StatusStrip statusStrip;
        private ToolStripProgressBar progressBar;
        private ErrorProvider errorProvider;
    }
}
