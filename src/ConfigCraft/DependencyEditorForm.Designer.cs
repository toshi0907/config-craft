namespace ConfigCraft
{
    partial class DependencyEditorForm
    {
        /// <summary>
        /// 必要なデザイナー変数です。
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// 使用中のリソースをすべてクリーンアップします。
        /// </summary>
        /// <param name="disposing">マネージ リソースを破棄する場合は true。</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows フォーム デザイナーで生成されたコード

        /// <summary>
        /// デザイナー サポートに必要なメソッドです。このメソッドの内容を
        /// コード エディターで変更しないでください。
        /// </summary>
        private void InitializeComponent()
        {
            this._splitContainer = new System.Windows.Forms.SplitContainer();
            this._treeView = new ConfigCraft.Controls.LargeTreeView();
            this._treeButtonPanel = new System.Windows.Forms.FlowLayoutPanel();
            this._dialogButtonPanel = new System.Windows.Forms.FlowLayoutPanel();
            this._rulePanel = new System.Windows.Forms.TableLayoutPanel();
            this._conditionPanel = new System.Windows.Forms.TableLayoutPanel();
            this._addRuleButton = new System.Windows.Forms.Button();
            this._addConditionButton = new System.Windows.Forms.Button();
            this._removeButton = new System.Windows.Forms.Button();
            this._moveUpButton = new System.Windows.Forms.Button();
            this._moveDownButton = new System.Windows.Forms.Button();
            this._targetLabel = new System.Windows.Forms.Label();
            this._targetComboBox = new ConfigCraft.Controls.LargeComboBox();
            this._combinationLabel = new System.Windows.Forms.Label();
            this._combinationComboBox = new System.Windows.Forms.ComboBox();
            this._disablesCheckBox = new System.Windows.Forms.CheckBox();
            this._requiresCheckBox = new System.Windows.Forms.CheckBox();
            this._optionsCheckBox = new System.Windows.Forms.CheckBox();
            this._optionsTextBox = new System.Windows.Forms.TextBox();
            this._minimumLabel = new System.Windows.Forms.Label();
            this._minimumTextBox = new System.Windows.Forms.TextBox();
            this._maximumLabel = new System.Windows.Forms.Label();
            this._maximumTextBox = new System.Windows.Forms.TextBox();
            this._assignedValueCheckBox = new System.Windows.Forms.CheckBox();
            this._assignedValueComboBox = new System.Windows.Forms.ComboBox();
            this._assignedCheckedCheckBox = new System.Windows.Forms.CheckBox();
            this._assignedCheckedComboBox = new System.Windows.Forms.ComboBox();
            this._kindLabel = new System.Windows.Forms.Label();
            this._kindComboBox = new System.Windows.Forms.ComboBox();
            this._sourceLabel = new System.Windows.Forms.Label();
            this._sourceComboBox = new ConfigCraft.Controls.LargeComboBox();
            this._comparisonLabel = new System.Windows.Forms.Label();
            this._comparisonComboBox = new System.Windows.Forms.ComboBox();
            this._valueLabel = new System.Windows.Forms.Label();
            this._valueComboBox = new System.Windows.Forms.ComboBox();
            this._checkedLabel = new System.Windows.Forms.Label();
            this._checkedComboBox = new System.Windows.Forms.ComboBox();
            this._saveButton = new System.Windows.Forms.Button();
            this._cancelButton = new System.Windows.Forms.Button();
            ((System.ComponentModel.ISupportInitialize)(this._splitContainer)).BeginInit();
            this._splitContainer.Panel1.SuspendLayout();
            this._splitContainer.Panel2.SuspendLayout();
            this._splitContainer.SuspendLayout();
            this._rulePanel.SuspendLayout();
            this._conditionPanel.SuspendLayout();
            this._treeButtonPanel.SuspendLayout();
            this._dialogButtonPanel.SuspendLayout();
            this.SuspendLayout();
            // 
            // _splitContainer
            // 
            this._splitContainer.Dock = System.Windows.Forms.DockStyle.Fill;
            this._splitContainer.Location = new System.Drawing.Point(0, 0);
            this._splitContainer.Name = "_splitContainer";
            // 
            // _splitContainer.Panel1
            // 
            this._splitContainer.Panel1.Controls.Add(this._treeView);
            this._splitContainer.Panel1.Controls.Add(this._treeButtonPanel);
            this._splitContainer.Panel1MinSize = 220;
            // 
            // _splitContainer.Panel2
            // 
            this._splitContainer.Panel2.AutoScroll = true;
            this._splitContainer.Panel2.Controls.Add(this._conditionPanel);
            this._splitContainer.Panel2.Controls.Add(this._rulePanel);
            this._splitContainer.Panel2MinSize = 300;
            this._splitContainer.Size = new System.Drawing.Size(784, 523);
            this._splitContainer.SplitterDistance = 330;
            this._splitContainer.TabIndex = 0;
            this._splitContainer.TabStop = false;
            // 
            // _treeView
            // 
            this._treeView.Dock = System.Windows.Forms.DockStyle.Fill;
            this._treeView.Location = new System.Drawing.Point(0, 0);
            this._treeView.Name = "_treeView";
            this._treeView.Size = new System.Drawing.Size(330, 459);
            this._treeView.TabIndex = 0;
            // 
            // _treeButtonPanel
            // 
            this._treeButtonPanel.AutoSize = true;
            this._treeButtonPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this._treeButtonPanel.Controls.Add(this._addRuleButton);
            this._treeButtonPanel.Controls.Add(this._addConditionButton);
            this._treeButtonPanel.Controls.Add(this._removeButton);
            this._treeButtonPanel.Controls.Add(this._moveUpButton);
            this._treeButtonPanel.Controls.Add(this._moveDownButton);
            this._treeButtonPanel.Dock = System.Windows.Forms.DockStyle.Bottom;
            this._treeButtonPanel.Location = new System.Drawing.Point(0, 459);
            this._treeButtonPanel.Name = "_treeButtonPanel";
            this._treeButtonPanel.Size = new System.Drawing.Size(330, 64);
            this._treeButtonPanel.TabIndex = 1;
            // 
            // _addRuleButton
            // 
            this._addRuleButton.AutoSize = true;
            this._addRuleButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._addRuleButton.Name = "_addRuleButton";
            this._addRuleButton.TabIndex = 0;
            this._addRuleButton.Text = "依存関係を追加(&A)";
            this._addRuleButton.UseVisualStyleBackColor = true;
            this._addRuleButton.Click += new System.EventHandler(this.OnAddRuleButtonClick);
            // 
            // _addConditionButton
            // 
            this._addConditionButton.AutoSize = true;
            this._addConditionButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._addConditionButton.Name = "_addConditionButton";
            this._addConditionButton.TabIndex = 1;
            this._addConditionButton.Text = "条件を追加(&C)";
            this._addConditionButton.UseVisualStyleBackColor = true;
            this._addConditionButton.Click += new System.EventHandler(this.OnAddConditionButtonClick);
            // 
            // _removeButton
            // 
            this._removeButton.AutoSize = true;
            this._removeButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._removeButton.Name = "_removeButton";
            this._removeButton.TabIndex = 2;
            this._removeButton.Text = "削除(&D)";
            this._removeButton.UseVisualStyleBackColor = true;
            this._removeButton.Click += new System.EventHandler(this.OnRemoveButtonClick);
            // 
            // _moveUpButton
            // 
            this._moveUpButton.AutoSize = true;
            this._moveUpButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._moveUpButton.Name = "_moveUpButton";
            this._moveUpButton.TabIndex = 3;
            this._moveUpButton.Text = "上へ(&U)";
            this._moveUpButton.UseVisualStyleBackColor = true;
            this._moveUpButton.Click += new System.EventHandler(this.OnMoveUpButtonClick);
            // 
            // _moveDownButton
            // 
            this._moveDownButton.AutoSize = true;
            this._moveDownButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._moveDownButton.Name = "_moveDownButton";
            this._moveDownButton.TabIndex = 4;
            this._moveDownButton.Text = "下へ(&N)";
            this._moveDownButton.UseVisualStyleBackColor = true;
            this._moveDownButton.Click += new System.EventHandler(this.OnMoveDownButtonClick);
            // 
            // _rulePanel
            // 
            this._rulePanel.AutoSize = true;
            this._rulePanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this._rulePanel.ColumnCount = 2;
            this._rulePanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this._rulePanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this._rulePanel.Controls.Add(this._targetLabel, 0, 0);
            this._rulePanel.Controls.Add(this._targetComboBox, 1, 0);
            this._rulePanel.Controls.Add(this._combinationLabel, 0, 1);
            this._rulePanel.Controls.Add(this._combinationComboBox, 1, 1);
            this._rulePanel.Controls.Add(this._disablesCheckBox, 1, 2);
            this._rulePanel.Controls.Add(this._requiresCheckBox, 1, 3);
            this._rulePanel.Controls.Add(this._optionsCheckBox, 0, 4);
            this._rulePanel.Controls.Add(this._optionsTextBox, 1, 4);
            this._rulePanel.Controls.Add(this._minimumLabel, 0, 5);
            this._rulePanel.Controls.Add(this._minimumTextBox, 1, 5);
            this._rulePanel.Controls.Add(this._maximumLabel, 0, 6);
            this._rulePanel.Controls.Add(this._maximumTextBox, 1, 6);
            this._rulePanel.Controls.Add(this._assignedValueCheckBox, 0, 7);
            this._rulePanel.Controls.Add(this._assignedValueComboBox, 1, 7);
            this._rulePanel.Controls.Add(this._assignedCheckedCheckBox, 0, 8);
            this._rulePanel.Controls.Add(this._assignedCheckedComboBox, 1, 8);
            this._rulePanel.Dock = System.Windows.Forms.DockStyle.Top;
            this._rulePanel.Location = new System.Drawing.Point(0, 0);
            this._rulePanel.Name = "_rulePanel";
            this._rulePanel.Padding = new System.Windows.Forms.Padding(6);
            this._rulePanel.RowCount = 9;
            this._rulePanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._rulePanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._rulePanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._rulePanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._rulePanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._rulePanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._rulePanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._rulePanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._rulePanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._rulePanel.TabIndex = 0;
            // 
            // _targetLabel
            // 
            this._targetLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._targetLabel.AutoSize = true;
            this._targetLabel.Name = "_targetLabel";
            this._targetLabel.TabIndex = 0;
            this._targetLabel.Text = "対象";
            // 
            // _targetComboBox
            // 
            this._targetComboBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._targetComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this._targetComboBox.FormattingEnabled = true;
            this._targetComboBox.Name = "_targetComboBox";
            this._targetComboBox.Size = new System.Drawing.Size(300, 20);
            this._targetComboBox.TabIndex = 1;
            // 
            // _combinationLabel
            // 
            this._combinationLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._combinationLabel.AutoSize = true;
            this._combinationLabel.Name = "_combinationLabel";
            this._combinationLabel.TabIndex = 2;
            this._combinationLabel.Text = "いつ変えるか";
            // 
            // _combinationComboBox
            // 
            this._combinationComboBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._combinationComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this._combinationComboBox.FormattingEnabled = true;
            this._combinationComboBox.Name = "_combinationComboBox";
            this._combinationComboBox.Size = new System.Drawing.Size(300, 20);
            this._combinationComboBox.TabIndex = 3;
            // 
            // _disablesCheckBox
            // 
            this._disablesCheckBox.AutoSize = true;
            this._disablesCheckBox.Name = "_disablesCheckBox";
            this._disablesCheckBox.TabIndex = 4;
            this._disablesCheckBox.Text = "無効にする";
            this._disablesCheckBox.UseVisualStyleBackColor = true;
            // 
            // _requiresCheckBox
            // 
            this._requiresCheckBox.AutoSize = true;
            this._requiresCheckBox.Name = "_requiresCheckBox";
            this._requiresCheckBox.TabIndex = 5;
            this._requiresCheckBox.Text = "必須にする";
            this._requiresCheckBox.UseVisualStyleBackColor = true;
            // 
            // _optionsCheckBox
            // 
            this._optionsCheckBox.AutoSize = true;
            this._optionsCheckBox.Name = "_optionsCheckBox";
            this._optionsCheckBox.TabIndex = 6;
            this._optionsCheckBox.Text = "選択肢を変える（1行に1つ）";
            this._optionsCheckBox.UseVisualStyleBackColor = true;
            // 
            // _optionsTextBox
            // 
            this._optionsTextBox.AcceptsReturn = true;
            this._optionsTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._optionsTextBox.Multiline = true;
            this._optionsTextBox.Name = "_optionsTextBox";
            this._optionsTextBox.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this._optionsTextBox.Size = new System.Drawing.Size(300, 90);
            this._optionsTextBox.TabIndex = 7;
            // 
            // _minimumLabel
            // 
            this._minimumLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._minimumLabel.AutoSize = true;
            this._minimumLabel.Name = "_minimumLabel";
            this._minimumLabel.TabIndex = 8;
            this._minimumLabel.Text = "最小値（空なら変えない）";
            // 
            // _minimumTextBox
            // 
            this._minimumTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._minimumTextBox.Name = "_minimumTextBox";
            this._minimumTextBox.Size = new System.Drawing.Size(300, 19);
            this._minimumTextBox.TabIndex = 9;
            // 
            // _maximumLabel
            // 
            this._maximumLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._maximumLabel.AutoSize = true;
            this._maximumLabel.Name = "_maximumLabel";
            this._maximumLabel.TabIndex = 10;
            this._maximumLabel.Text = "最大値（空なら変えない）";
            // 
            // _maximumTextBox
            // 
            this._maximumTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._maximumTextBox.Name = "_maximumTextBox";
            this._maximumTextBox.Size = new System.Drawing.Size(300, 19);
            this._maximumTextBox.TabIndex = 11;
            // 
            // _assignedValueCheckBox
            // 
            this._assignedValueCheckBox.AutoSize = true;
            this._assignedValueCheckBox.Name = "_assignedValueCheckBox";
            this._assignedValueCheckBox.TabIndex = 12;
            this._assignedValueCheckBox.Text = "値を1度だけ設定する";
            this._assignedValueCheckBox.UseVisualStyleBackColor = true;
            // 
            // _assignedValueComboBox
            // 
            this._assignedValueComboBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._assignedValueComboBox.FormattingEnabled = true;
            this._assignedValueComboBox.Name = "_assignedValueComboBox";
            this._assignedValueComboBox.Size = new System.Drawing.Size(300, 20);
            this._assignedValueComboBox.TabIndex = 13;
            // 
            // _assignedCheckedCheckBox
            // 
            this._assignedCheckedCheckBox.AutoSize = true;
            this._assignedCheckedCheckBox.Name = "_assignedCheckedCheckBox";
            this._assignedCheckedCheckBox.TabIndex = 14;
            this._assignedCheckedCheckBox.Text = "チェックを1度だけ変える";
            this._assignedCheckedCheckBox.UseVisualStyleBackColor = true;
            // 
            // _assignedCheckedComboBox
            // 
            this._assignedCheckedComboBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._assignedCheckedComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this._assignedCheckedComboBox.FormattingEnabled = true;
            this._assignedCheckedComboBox.Name = "_assignedCheckedComboBox";
            this._assignedCheckedComboBox.Size = new System.Drawing.Size(300, 20);
            this._assignedCheckedComboBox.TabIndex = 15;
            // 
            // _conditionPanel
            // 
            this._conditionPanel.AutoSize = true;
            this._conditionPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this._conditionPanel.ColumnCount = 2;
            this._conditionPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this._conditionPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this._conditionPanel.Controls.Add(this._kindLabel, 0, 0);
            this._conditionPanel.Controls.Add(this._kindComboBox, 1, 0);
            this._conditionPanel.Controls.Add(this._sourceLabel, 0, 1);
            this._conditionPanel.Controls.Add(this._sourceComboBox, 1, 1);
            this._conditionPanel.Controls.Add(this._comparisonLabel, 0, 2);
            this._conditionPanel.Controls.Add(this._comparisonComboBox, 1, 2);
            this._conditionPanel.Controls.Add(this._valueLabel, 0, 3);
            this._conditionPanel.Controls.Add(this._valueComboBox, 1, 3);
            this._conditionPanel.Controls.Add(this._checkedLabel, 0, 4);
            this._conditionPanel.Controls.Add(this._checkedComboBox, 1, 4);
            this._conditionPanel.Dock = System.Windows.Forms.DockStyle.Top;
            this._conditionPanel.Location = new System.Drawing.Point(0, 0);
            this._conditionPanel.Name = "_conditionPanel";
            this._conditionPanel.Padding = new System.Windows.Forms.Padding(6);
            this._conditionPanel.RowCount = 5;
            this._conditionPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._conditionPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._conditionPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._conditionPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._conditionPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._conditionPanel.TabIndex = 1;
            // 
            // _kindLabel
            // 
            this._kindLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._kindLabel.AutoSize = true;
            this._kindLabel.Name = "_kindLabel";
            this._kindLabel.TabIndex = 0;
            this._kindLabel.Text = "種類";
            // 
            // _kindComboBox
            // 
            this._kindComboBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._kindComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this._kindComboBox.FormattingEnabled = true;
            this._kindComboBox.Name = "_kindComboBox";
            this._kindComboBox.Size = new System.Drawing.Size(300, 20);
            this._kindComboBox.TabIndex = 1;
            // 
            // _sourceLabel
            // 
            this._sourceLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._sourceLabel.AutoSize = true;
            this._sourceLabel.Name = "_sourceLabel";
            this._sourceLabel.TabIndex = 2;
            this._sourceLabel.Text = "設定";
            // 
            // _sourceComboBox
            // 
            this._sourceComboBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._sourceComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this._sourceComboBox.FormattingEnabled = true;
            this._sourceComboBox.Name = "_sourceComboBox";
            this._sourceComboBox.Size = new System.Drawing.Size(300, 20);
            this._sourceComboBox.TabIndex = 3;
            // 
            // _comparisonLabel
            // 
            this._comparisonLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._comparisonLabel.AutoSize = true;
            this._comparisonLabel.Name = "_comparisonLabel";
            this._comparisonLabel.TabIndex = 4;
            this._comparisonLabel.Text = "比べ方";
            // 
            // _comparisonComboBox
            // 
            this._comparisonComboBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._comparisonComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this._comparisonComboBox.FormattingEnabled = true;
            this._comparisonComboBox.Name = "_comparisonComboBox";
            this._comparisonComboBox.Size = new System.Drawing.Size(300, 20);
            this._comparisonComboBox.TabIndex = 5;
            // 
            // _valueLabel
            // 
            this._valueLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._valueLabel.AutoSize = true;
            this._valueLabel.Name = "_valueLabel";
            this._valueLabel.TabIndex = 6;
            this._valueLabel.Text = "値";
            // 
            // _valueComboBox
            // 
            this._valueComboBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._valueComboBox.FormattingEnabled = true;
            this._valueComboBox.Name = "_valueComboBox";
            this._valueComboBox.Size = new System.Drawing.Size(300, 20);
            this._valueComboBox.TabIndex = 7;
            // 
            // _checkedLabel
            // 
            this._checkedLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._checkedLabel.AutoSize = true;
            this._checkedLabel.Name = "_checkedLabel";
            this._checkedLabel.TabIndex = 8;
            this._checkedLabel.Text = "状態";
            // 
            // _checkedComboBox
            // 
            this._checkedComboBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._checkedComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this._checkedComboBox.FormattingEnabled = true;
            this._checkedComboBox.Name = "_checkedComboBox";
            this._checkedComboBox.Size = new System.Drawing.Size(300, 20);
            this._checkedComboBox.TabIndex = 9;
            // 
            // _dialogButtonPanel
            // 
            this._dialogButtonPanel.AutoSize = true;
            this._dialogButtonPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this._dialogButtonPanel.Controls.Add(this._cancelButton);
            this._dialogButtonPanel.Controls.Add(this._saveButton);
            this._dialogButtonPanel.Dock = System.Windows.Forms.DockStyle.Bottom;
            this._dialogButtonPanel.FlowDirection = System.Windows.Forms.FlowDirection.RightToLeft;
            this._dialogButtonPanel.Location = new System.Drawing.Point(0, 523);
            this._dialogButtonPanel.Name = "_dialogButtonPanel";
            this._dialogButtonPanel.Padding = new System.Windows.Forms.Padding(3);
            this._dialogButtonPanel.Size = new System.Drawing.Size(784, 38);
            this._dialogButtonPanel.TabIndex = 1;
            // 
            // _saveButton
            // 
            this._saveButton.AutoSize = true;
            this._saveButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._saveButton.Name = "_saveButton";
            this._saveButton.TabIndex = 0;
            this._saveButton.Text = "保存(&S)";
            this._saveButton.UseVisualStyleBackColor = true;
            this._saveButton.Click += new System.EventHandler(this.OnSaveButtonClick);
            // 
            // _cancelButton
            // 
            this._cancelButton.AutoSize = true;
            this._cancelButton.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this._cancelButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._cancelButton.Name = "_cancelButton";
            this._cancelButton.TabIndex = 1;
            this._cancelButton.Text = "キャンセル";
            this._cancelButton.UseVisualStyleBackColor = true;
            // 
            // DependencyEditorForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.CancelButton = this._cancelButton;
            this.ClientSize = new System.Drawing.Size(784, 561);
            this.Controls.Add(this._splitContainer);
            this.Controls.Add(this._dialogButtonPanel);
            this.MinimizeBox = false;
            this.MinimumSize = new System.Drawing.Size(600, 360);
            this.Name = "DependencyEditorForm";
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "dependencies.json の編集 - ConfigCraft";
            this._rulePanel.ResumeLayout(false);
            this._rulePanel.PerformLayout();
            this._conditionPanel.ResumeLayout(false);
            this._conditionPanel.PerformLayout();
            this._treeButtonPanel.ResumeLayout(false);
            this._treeButtonPanel.PerformLayout();
            this._dialogButtonPanel.ResumeLayout(false);
            this._dialogButtonPanel.PerformLayout();
            this._splitContainer.Panel1.ResumeLayout(false);
            this._splitContainer.Panel1.PerformLayout();
            this._splitContainer.Panel2.ResumeLayout(false);
            this._splitContainer.Panel2.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this._splitContainer)).EndInit();
            this._splitContainer.ResumeLayout(false);
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        #endregion

        private System.Windows.Forms.SplitContainer _splitContainer;
        private ConfigCraft.Controls.LargeTreeView _treeView;
        private System.Windows.Forms.FlowLayoutPanel _treeButtonPanel;
        private System.Windows.Forms.FlowLayoutPanel _dialogButtonPanel;
        private System.Windows.Forms.TableLayoutPanel _rulePanel;
        private System.Windows.Forms.TableLayoutPanel _conditionPanel;
        private System.Windows.Forms.Button _addRuleButton;
        private System.Windows.Forms.Button _addConditionButton;
        private System.Windows.Forms.Button _removeButton;
        private System.Windows.Forms.Button _moveUpButton;
        private System.Windows.Forms.Button _moveDownButton;
        private System.Windows.Forms.Label _targetLabel;
        private ConfigCraft.Controls.LargeComboBox _targetComboBox;
        private System.Windows.Forms.Label _combinationLabel;
        private System.Windows.Forms.ComboBox _combinationComboBox;
        private System.Windows.Forms.CheckBox _disablesCheckBox;
        private System.Windows.Forms.CheckBox _requiresCheckBox;
        private System.Windows.Forms.CheckBox _optionsCheckBox;
        private System.Windows.Forms.TextBox _optionsTextBox;
        private System.Windows.Forms.Label _minimumLabel;
        private System.Windows.Forms.TextBox _minimumTextBox;
        private System.Windows.Forms.Label _maximumLabel;
        private System.Windows.Forms.TextBox _maximumTextBox;
        private System.Windows.Forms.CheckBox _assignedValueCheckBox;
        private System.Windows.Forms.ComboBox _assignedValueComboBox;
        private System.Windows.Forms.CheckBox _assignedCheckedCheckBox;
        private System.Windows.Forms.ComboBox _assignedCheckedComboBox;
        private System.Windows.Forms.Label _kindLabel;
        private System.Windows.Forms.ComboBox _kindComboBox;
        private System.Windows.Forms.Label _sourceLabel;
        private ConfigCraft.Controls.LargeComboBox _sourceComboBox;
        private System.Windows.Forms.Label _comparisonLabel;
        private System.Windows.Forms.ComboBox _comparisonComboBox;
        private System.Windows.Forms.Label _valueLabel;
        private System.Windows.Forms.ComboBox _valueComboBox;
        private System.Windows.Forms.Label _checkedLabel;
        private System.Windows.Forms.ComboBox _checkedComboBox;
        private System.Windows.Forms.Button _saveButton;
        private System.Windows.Forms.Button _cancelButton;
    }
}
