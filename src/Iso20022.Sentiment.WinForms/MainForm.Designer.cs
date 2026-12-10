#nullable disable

namespace Iso20022.Sentiment.WinForms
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
            grpModel = new GroupBox();
            lblDataSet = new Label();
            cboDataSet = new ComboBox();
            btnTrain = new Button();
            btnCompare = new Button();
            txtMetrics = new TextBox();
            grpPredict = new GroupBox();
            lblComment = new Label();
            txtComment = new TextBox();
            btnGuess = new Button();
            lblGuessCaption = new Label();
            lblGuess = new Label();
            lblCertaintyCaption = new Label();
            lblCertainty = new Label();
            lblModelUsed = new Label();
            grpRetrain = new GroupBox();
            lblYourLabel = new Label();
            rbPositive = new RadioButton();
            rbNegative = new RadioButton();
            lblWeight = new Label();
            nudWeight = new NumericUpDown();
            lblWeightHint = new Label();
            btnRetrain = new Button();
            btnReset = new Button();
            lblFeedback = new Label();
            tabResults = new TabControl();
            tabTrainers = new TabPage();
            dgvTrainers = new DataGridView();
            tabParameters = new TabPage();
            dgvWeights = new DataGridView();
            txtComparison = new TextBox();
            statusStrip = new StatusStrip();
            lblStatus = new ToolStripStatusLabel();
            progressBar = new ToolStripProgressBar();
            errorProvider = new ErrorProvider(components);
            grpModel.SuspendLayout();
            grpPredict.SuspendLayout();
            grpRetrain.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)nudWeight).BeginInit();
            tabResults.SuspendLayout();
            tabTrainers.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvTrainers).BeginInit();
            tabParameters.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvWeights).BeginInit();
            statusStrip.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)errorProvider).BeginInit();
            SuspendLayout();
            //
            // grpModel
            //
            grpModel.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            grpModel.Controls.Add(lblDataSet);
            grpModel.Controls.Add(cboDataSet);
            grpModel.Controls.Add(btnTrain);
            grpModel.Controls.Add(btnCompare);
            grpModel.Controls.Add(txtMetrics);
            grpModel.Location = new Point(12, 12);
            grpModel.Name = "grpModel";
            grpModel.Size = new Size(500, 300);
            grpModel.TabIndex = 0;
            grpModel.TabStop = false;
            grpModel.Text = "1. Model: initialize, train and evaluate from a data file (Part A)";
            //
            // lblDataSet
            //
            lblDataSet.AutoSize = true;
            lblDataSet.Location = new Point(12, 27);
            lblDataSet.Name = "lblDataSet";
            lblDataSet.Size = new Size(54, 15);
            lblDataSet.TabIndex = 0;
            lblDataSet.Text = "&Data set:";
            //
            // cboDataSet
            //
            cboDataSet.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            cboDataSet.DropDownStyle = ComboBoxStyle.DropDownList;
            cboDataSet.Location = new Point(80, 23);
            cboDataSet.Name = "cboDataSet";
            cboDataSet.Size = new Size(408, 23);
            cboDataSet.TabIndex = 1;
            cboDataSet.SelectionChangeCommitted += cboDataSet_SelectionChangeCommitted;
            //
            // btnTrain
            //
            btnTrain.Location = new Point(12, 54);
            btnTrain.Name = "btnTrain";
            btnTrain.Size = new Size(150, 30);
            btnTrain.TabIndex = 2;
            btnTrain.Text = "&Train && Evaluate";
            btnTrain.UseVisualStyleBackColor = true;
            btnTrain.Click += btnTrain_Click;
            //
            // btnCompare
            //
            btnCompare.Location = new Point(168, 54);
            btnCompare.Name = "btnCompare";
            btnCompare.Size = new Size(150, 30);
            btnCompare.TabIndex = 3;
            btnCompare.Text = "&Compare Trainers";
            btnCompare.UseVisualStyleBackColor = true;
            btnCompare.Click += btnCompare_Click;
            //
            // txtMetrics
            //
            txtMetrics.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            txtMetrics.BackColor = SystemColors.Window;
            txtMetrics.Font = new Font("Consolas", 8.25F);
            txtMetrics.Location = new Point(12, 92);
            txtMetrics.Multiline = true;
            txtMetrics.Name = "txtMetrics";
            txtMetrics.ReadOnly = true;
            txtMetrics.ScrollBars = ScrollBars.Both;
            txtMetrics.Size = new Size(476, 196);
            txtMetrics.TabIndex = 4;
            txtMetrics.WordWrap = false;
            //
            // grpPredict
            //
            grpPredict.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            grpPredict.Controls.Add(lblComment);
            grpPredict.Controls.Add(txtComment);
            grpPredict.Controls.Add(btnGuess);
            grpPredict.Controls.Add(lblGuessCaption);
            grpPredict.Controls.Add(lblGuess);
            grpPredict.Controls.Add(lblCertaintyCaption);
            grpPredict.Controls.Add(lblCertainty);
            grpPredict.Controls.Add(lblModelUsed);
            grpPredict.Location = new Point(12, 318);
            grpPredict.Name = "grpPredict";
            grpPredict.Size = new Size(500, 170);
            grpPredict.TabIndex = 1;
            grpPredict.TabStop = false;
            grpPredict.Text = "2. Predict the sentiment of a comment (Part A)";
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
            // btnGuess
            //
            btnGuess.Location = new Point(12, 114);
            btnGuess.Name = "btnGuess";
            btnGuess.Size = new Size(100, 30);
            btnGuess.TabIndex = 2;
            btnGuess.Text = "&Guess";
            btnGuess.UseVisualStyleBackColor = true;
            btnGuess.Click += btnGuess_Click;
            //
            // lblGuessCaption
            //
            lblGuessCaption.AutoSize = true;
            lblGuessCaption.Location = new Point(124, 112);
            lblGuessCaption.Name = "lblGuessCaption";
            lblGuessCaption.Size = new Size(65, 15);
            lblGuessCaption.TabIndex = 3;
            lblGuessCaption.Text = "Prediction:";
            //
            // lblGuess
            //
            lblGuess.AutoSize = true;
            lblGuess.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblGuess.Location = new Point(200, 112);
            lblGuess.Name = "lblGuess";
            lblGuess.Size = new Size(15, 15);
            lblGuess.TabIndex = 4;
            lblGuess.Text = "–";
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
            // grpRetrain
            //
            grpRetrain.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            grpRetrain.Controls.Add(lblYourLabel);
            grpRetrain.Controls.Add(rbPositive);
            grpRetrain.Controls.Add(rbNegative);
            grpRetrain.Controls.Add(lblWeight);
            grpRetrain.Controls.Add(nudWeight);
            grpRetrain.Controls.Add(lblWeightHint);
            grpRetrain.Controls.Add(btnRetrain);
            grpRetrain.Controls.Add(btnReset);
            grpRetrain.Controls.Add(lblFeedback);
            grpRetrain.Location = new Point(12, 494);
            grpRetrain.Name = "grpRetrain";
            grpRetrain.Size = new Size(500, 190);
            grpRetrain.TabIndex = 2;
            grpRetrain.TabStop = false;
            grpRetrain.Text = "3. Retrain the model with your own label for the comment (Part B)";
            //
            // lblYourLabel
            //
            lblYourLabel.AutoSize = true;
            lblYourLabel.Location = new Point(12, 28);
            lblYourLabel.Name = "lblYourLabel";
            lblYourLabel.Size = new Size(165, 15);
            lblYourLabel.TabIndex = 0;
            lblYourLabel.Text = "Your label for the comment:";
            //
            // rbPositive
            //
            rbPositive.AutoSize = true;
            rbPositive.Location = new Point(200, 26);
            rbPositive.Name = "rbPositive";
            rbPositive.Size = new Size(68, 19);
            rbPositive.TabIndex = 1;
            rbPositive.TabStop = true;
            rbPositive.Text = "&Positive";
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
            lblWeight.Size = new Size(100, 15);
            lblWeight.TabIndex = 3;
            lblWeight.Text = "&Feedback weight:";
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
            lblWeightHint.Text = "how many training rows each of your labelled comments counts as";
            //
            // btnRetrain
            //
            btnRetrain.Location = new Point(12, 94);
            btnRetrain.Name = "btnRetrain";
            btnRetrain.Size = new Size(150, 30);
            btnRetrain.TabIndex = 6;
            btnRetrain.Text = "&Retrain Model";
            btnRetrain.UseVisualStyleBackColor = true;
            btnRetrain.Click += btnRetrain_Click;
            //
            // btnReset
            //
            btnReset.Location = new Point(168, 94);
            btnReset.Name = "btnReset";
            btnReset.Size = new Size(150, 30);
            btnReset.TabIndex = 7;
            btnReset.Text = "Re&set to Original";
            btnReset.UseVisualStyleBackColor = true;
            btnReset.Click += btnReset_Click;
            //
            // lblFeedback
            //
            lblFeedback.Location = new Point(12, 134);
            lblFeedback.Name = "lblFeedback";
            lblFeedback.Size = new Size(476, 44);
            lblFeedback.TabIndex = 8;
            lblFeedback.Text = "Labelled comments: 0. Predictions use the original model.";
            //
            // tabResults
            //
            tabResults.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            tabResults.Controls.Add(tabTrainers);
            tabResults.Controls.Add(tabParameters);
            tabResults.Location = new Point(524, 12);
            tabResults.Name = "tabResults";
            tabResults.SelectedIndex = 0;
            tabResults.Size = new Size(564, 672);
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
            tabParameters.Text = "Parameter comparison (Part B)";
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
            txtComparison.Text = "Retrain the model (Part B) to compare its parameters with the original model.";
            txtComparison.WordWrap = false;
            //
            // statusStrip
            //
            statusStrip.Items.AddRange(new ToolStripItem[] { lblStatus, progressBar });
            statusStrip.Location = new Point(0, 694);
            statusStrip.Name = "statusStrip";
            statusStrip.Size = new Size(1100, 22);
            statusStrip.TabIndex = 4;
            //
            // lblStatus
            //
            lblStatus.Name = "lblStatus";
            lblStatus.Size = new Size(983, 17);
            lblStatus.Spring = true;
            lblStatus.Text = "Ready";
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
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
            AcceptButton = btnGuess;
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1100, 716);
            Controls.Add(grpModel);
            Controls.Add(grpPredict);
            Controls.Add(grpRetrain);
            Controls.Add(tabResults);
            Controls.Add(statusStrip);
            MinimumSize = new Size(1000, 755);
            Name = "MainForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Sentiment Analysis with ML.NET (PROG 2200 Assign #3)";
            Load += MainForm_Load;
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
            statusStrip.ResumeLayout(false);
            statusStrip.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)errorProvider).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private GroupBox grpModel;
        private Label lblDataSet;
        private ComboBox cboDataSet;
        private Button btnTrain;
        private Button btnCompare;
        private TextBox txtMetrics;
        private GroupBox grpPredict;
        private Label lblComment;
        private TextBox txtComment;
        private Button btnGuess;
        private Label lblGuessCaption;
        private Label lblGuess;
        private Label lblCertaintyCaption;
        private Label lblCertainty;
        private Label lblModelUsed;
        private GroupBox grpRetrain;
        private Label lblYourLabel;
        private RadioButton rbPositive;
        private RadioButton rbNegative;
        private Label lblWeight;
        private NumericUpDown nudWeight;
        private Label lblWeightHint;
        private Button btnRetrain;
        private Button btnReset;
        private Label lblFeedback;
        private TabControl tabResults;
        private TabPage tabTrainers;
        private DataGridView dgvTrainers;
        private TabPage tabParameters;
        private DataGridView dgvWeights;
        private TextBox txtComparison;
        private StatusStrip statusStrip;
        private ToolStripStatusLabel lblStatus;
        private ToolStripProgressBar progressBar;
        private ErrorProvider errorProvider;
    }
}
