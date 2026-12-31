namespace ConfigCraft
{
    partial class SettingsEditorForm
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
            this._categoryPanel = new System.Windows.Forms.TableLayoutPanel();
            this._settingPanel = new System.Windows.Forms.TableLayoutPanel();
            this._addCategoryButton = new System.Windows.Forms.Button();
            this._addSettingButton = new System.Windows.Forms.Button();
            this._removeButton = new System.Windows.Forms.Button();
            this._moveUpButton = new System.Windows.Forms.Button();
            this._moveDownButton = new System.Windows.Forms.Button();
            this._assignCategoriesButton = new System.Windows.Forms.Button();
            this._importCategoriesButton = new System.Windows.Forms.Button();
            this._categoryNameLabel = new System.Windows.Forms.Label();
            this._categoryNameTextBox = new System.Windows.Forms.TextBox();
            this._parentLabel = new System.Windows.Forms.Label();
            this._parentComboBox = new ConfigCraft.Controls.LargeComboBox();
            this._checkedCheckBox = new System.Windows.Forms.CheckBox();
            this._patternsLabel = new System.Windows.Forms.Label();
            this._patternsTextBox = new System.Windows.Forms.TextBox();
            this._keyLabel = new System.Windows.Forms.Label();
            this._keyTextBox = new System.Windows.Forms.TextBox();
            this._typeLabel = new System.Windows.Forms.Label();
            this._typeComboBox = new System.Windows.Forms.ComboBox();
            this._categoryLabel = new System.Windows.Forms.Label();
            this._categoryTree = new ConfigCraft.Controls.LargeTreeView();
            this._labelLabel = new System.Windows.Forms.Label();
            this._labelTextBox = new System.Windows.Forms.TextBox();
            this._descriptionLabel = new System.Windows.Forms.Label();
            this._descriptionTextBox = new System.Windows.Forms.TextBox();
            this._minimumLabel = new System.Windows.Forms.Label();
            this._minimumTextBox = new System.Windows.Forms.TextBox();
            this._maximumLabel = new System.Windows.Forms.Label();
            this._maximumTextBox = new System.Windows.Forms.TextBox();
            this._stepLabel = new System.Windows.Forms.Label();
            this._stepTextBox = new System.Windows.Forms.TextBox();
            this._decimalPlacesLabel = new System.Windows.Forms.Label();
            this._decimalPlacesTextBox = new System.Windows.Forms.TextBox();
            this._maxLengthLabel = new System.Windows.Forms.Label();
            this._maxLengthTextBox = new System.Windows.Forms.TextBox();
            this._optionsLabel = new System.Windows.Forms.Label();
            this._optionsTextBox = new System.Windows.Forms.TextBox();
            this._fixedValueLabel = new System.Windows.Forms.Label();
            this._fixedValueTextBox = new System.Windows.Forms.TextBox();
            this._initialValueCheckBox = new System.Windows.Forms.CheckBox();
            this._initialValueTextBox = new System.Windows.Forms.TextBox();
            this._requiredCheckBox = new System.Windows.Forms.CheckBox();
            this._settingCheckedCheckBox = new System.Windows.Forms.CheckBox();
            this._saveButton = new System.Windows.Forms.Button();
            this._cancelButton = new System.Windows.Forms.Button();
            ((System.ComponentModel.ISupportInitialize)(this._splitContainer)).BeginInit();
            this._splitContainer.Panel1.SuspendLayout();
            this._splitContainer.Panel2.SuspendLayout();
            this._splitContainer.SuspendLayout();
            this._categoryPanel.SuspendLayout();
            this._settingPanel.SuspendLayout();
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
            this._splitContainer.Panel2.Controls.Add(this._settingPanel);
            this._splitContainer.Panel2.Controls.Add(this._categoryPanel);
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
            this._treeButtonPanel.Controls.Add(this._addCategoryButton);
            this._treeButtonPanel.Controls.Add(this._addSettingButton);
            this._treeButtonPanel.Controls.Add(this._removeButton);
            this._treeButtonPanel.Controls.Add(this._moveUpButton);
            this._treeButtonPanel.Controls.Add(this._moveDownButton);
            this._treeButtonPanel.Controls.Add(this._assignCategoriesButton);
            this._treeButtonPanel.Controls.Add(this._importCategoriesButton);
            this._treeButtonPanel.Dock = System.Windows.Forms.DockStyle.Bottom;
            this._treeButtonPanel.Location = new System.Drawing.Point(0, 459);
            this._treeButtonPanel.Name = "_treeButtonPanel";
            this._treeButtonPanel.Size = new System.Drawing.Size(330, 64);
            this._treeButtonPanel.TabIndex = 1;
            // 
            // _addCategoryButton
            // 
            this._addCategoryButton.AutoSize = true;
            this._addCategoryButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._addCategoryButton.Name = "_addCategoryButton";
            this._addCategoryButton.TabIndex = 0;
            this._addCategoryButton.Text = "カテゴリを追加(&C)";
            this._addCategoryButton.UseVisualStyleBackColor = true;
            this._addCategoryButton.Click += new System.EventHandler(this.OnAddCategoryButtonClick);
            // 
            // _addSettingButton
            // 
            this._addSettingButton.AutoSize = true;
            this._addSettingButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._addSettingButton.Name = "_addSettingButton";
            this._addSettingButton.TabIndex = 1;
            this._addSettingButton.Text = "設定を追加(&A)";
            this._addSettingButton.UseVisualStyleBackColor = true;
            this._addSettingButton.Click += new System.EventHandler(this.OnAddSettingButtonClick);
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
            // _assignCategoriesButton
            // 
            this._assignCategoriesButton.AutoSize = true;
            this._assignCategoriesButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._assignCategoriesButton.Name = "_assignCategoriesButton";
            this._assignCategoriesButton.TabIndex = 5;
            this._assignCategoriesButton.Text = "カテゴリを自動で振り分ける(&G)";
            this._assignCategoriesButton.UseVisualStyleBackColor = true;
            this._assignCategoriesButton.Click += new System.EventHandler(this.OnAssignCategoriesButtonClick);
            // 
            // _importCategoriesButton
            // 
            this._importCategoriesButton.AutoSize = true;
            this._importCategoriesButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._importCategoriesButton.Name = "_importCategoriesButton";
            this._importCategoriesButton.TabIndex = 6;
            this._importCategoriesButton.Text = "カテゴリを読み込む(&F)";
            this._importCategoriesButton.UseVisualStyleBackColor = true;
            this._importCategoriesButton.Click += new System.EventHandler(this.OnImportCategoriesButtonClick);
            // 
            // _categoryPanel
            // 
            this._categoryPanel.AutoSize = true;
            this._categoryPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this._categoryPanel.ColumnCount = 2;
            this._categoryPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this._categoryPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this._categoryPanel.Controls.Add(this._categoryNameLabel, 0, 0);
            this._categoryPanel.Controls.Add(this._categoryNameTextBox, 1, 0);
            this._categoryPanel.Controls.Add(this._parentLabel, 0, 1);
            this._categoryPanel.Controls.Add(this._parentComboBox, 1, 1);
            this._categoryPanel.Controls.Add(this._checkedCheckBox, 1, 2);
            this._categoryPanel.Controls.Add(this._patternsLabel, 0, 3);
            this._categoryPanel.Controls.Add(this._patternsTextBox, 1, 3);
            this._categoryPanel.Dock = System.Windows.Forms.DockStyle.Top;
            this._categoryPanel.Location = new System.Drawing.Point(0, 0);
            this._categoryPanel.Name = "_categoryPanel";
            this._categoryPanel.Padding = new System.Windows.Forms.Padding(6);
            this._categoryPanel.RowCount = 4;
            this._categoryPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._categoryPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._categoryPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._categoryPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._categoryPanel.TabIndex = 0;
            // 
            // _categoryNameLabel
            // 
            this._categoryNameLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._categoryNameLabel.AutoSize = true;
            this._categoryNameLabel.Name = "_categoryNameLabel";
            this._categoryNameLabel.TabIndex = 0;
            this._categoryNameLabel.Text = "名称";
            // 
            // _categoryNameTextBox
            // 
            this._categoryNameTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._categoryNameTextBox.Name = "_categoryNameTextBox";
            this._categoryNameTextBox.Size = new System.Drawing.Size(300, 19);
            this._categoryNameTextBox.TabIndex = 1;
            // 
            // _parentLabel
            // 
            this._parentLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._parentLabel.AutoSize = true;
            this._parentLabel.Name = "_parentLabel";
            this._parentLabel.TabIndex = 2;
            this._parentLabel.Text = "上位カテゴリ";
            // 
            // _parentComboBox
            // 
            this._parentComboBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._parentComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this._parentComboBox.FormattingEnabled = true;
            this._parentComboBox.Name = "_parentComboBox";
            this._parentComboBox.Size = new System.Drawing.Size(300, 20);
            this._parentComboBox.TabIndex = 3;
            // 
            // _checkedCheckBox
            // 
            this._checkedCheckBox.AutoSize = true;
            this._checkedCheckBox.Name = "_checkedCheckBox";
            this._checkedCheckBox.TabIndex = 4;
            this._checkedCheckBox.Text = "新しいファイルでは、最初からチェックを付ける";
            this._checkedCheckBox.UseVisualStyleBackColor = true;
            // 
            // _patternsLabel
            // 
            this._patternsLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._patternsLabel.AutoSize = true;
            this._patternsLabel.Name = "_patternsLabel";
            this._patternsLabel.TabIndex = 5;
            this._patternsLabel.Text = "自動で振り分けるキーの\r\n正規表現（1行に1つ）";
            // 
            // _patternsTextBox
            // 
            this._patternsTextBox.AcceptsReturn = true;
            this._patternsTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._patternsTextBox.Multiline = true;
            this._patternsTextBox.Name = "_patternsTextBox";
            this._patternsTextBox.ScrollBars = System.Windows.Forms.ScrollBars.Both;
            this._patternsTextBox.Size = new System.Drawing.Size(300, 90);
            this._patternsTextBox.TabIndex = 6;
            this._patternsTextBox.WordWrap = false;
            // 
            // _settingPanel
            // 
            this._settingPanel.AutoSize = true;
            this._settingPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this._settingPanel.ColumnCount = 2;
            this._settingPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this._settingPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this._settingPanel.Controls.Add(this._keyLabel, 0, 0);
            this._settingPanel.Controls.Add(this._keyTextBox, 1, 0);
            this._settingPanel.Controls.Add(this._typeLabel, 0, 1);
            this._settingPanel.Controls.Add(this._typeComboBox, 1, 1);
            this._settingPanel.Controls.Add(this._categoryLabel, 0, 2);
            this._settingPanel.Controls.Add(this._categoryTree, 1, 2);
            this._settingPanel.Controls.Add(this._labelLabel, 0, 3);
            this._settingPanel.Controls.Add(this._labelTextBox, 1, 3);
            this._settingPanel.Controls.Add(this._descriptionLabel, 0, 4);
            this._settingPanel.Controls.Add(this._descriptionTextBox, 1, 4);
            this._settingPanel.Controls.Add(this._minimumLabel, 0, 5);
            this._settingPanel.Controls.Add(this._minimumTextBox, 1, 5);
            this._settingPanel.Controls.Add(this._maximumLabel, 0, 6);
            this._settingPanel.Controls.Add(this._maximumTextBox, 1, 6);
            this._settingPanel.Controls.Add(this._stepLabel, 0, 7);
            this._settingPanel.Controls.Add(this._stepTextBox, 1, 7);
            this._settingPanel.Controls.Add(this._decimalPlacesLabel, 0, 8);
            this._settingPanel.Controls.Add(this._decimalPlacesTextBox, 1, 8);
            this._settingPanel.Controls.Add(this._maxLengthLabel, 0, 9);
            this._settingPanel.Controls.Add(this._maxLengthTextBox, 1, 9);
            this._settingPanel.Controls.Add(this._optionsLabel, 0, 10);
            this._settingPanel.Controls.Add(this._optionsTextBox, 1, 10);
            this._settingPanel.Controls.Add(this._fixedValueLabel, 0, 11);
            this._settingPanel.Controls.Add(this._fixedValueTextBox, 1, 11);
            this._settingPanel.Controls.Add(this._initialValueCheckBox, 0, 12);
            this._settingPanel.Controls.Add(this._initialValueTextBox, 1, 12);
            this._settingPanel.Controls.Add(this._requiredCheckBox, 1, 13);
            this._settingPanel.Controls.Add(this._settingCheckedCheckBox, 1, 14);
            this._settingPanel.Dock = System.Windows.Forms.DockStyle.Top;
            this._settingPanel.Location = new System.Drawing.Point(0, 0);
            this._settingPanel.Name = "_settingPanel";
            this._settingPanel.Padding = new System.Windows.Forms.Padding(6);
            this._settingPanel.RowCount = 15;
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._settingPanel.TabIndex = 1;
            // 
            // _keyLabel
            // 
            this._keyLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._keyLabel.AutoSize = true;
            this._keyLabel.Name = "_keyLabel";
            this._keyLabel.TabIndex = 0;
            this._keyLabel.Text = "キー";
            // 
            // _keyTextBox
            // 
            this._keyTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._keyTextBox.Name = "_keyTextBox";
            this._keyTextBox.Size = new System.Drawing.Size(300, 19);
            this._keyTextBox.TabIndex = 1;
            // 
            // _typeLabel
            // 
            this._typeLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._typeLabel.AutoSize = true;
            this._typeLabel.Name = "_typeLabel";
            this._typeLabel.TabIndex = 2;
            this._typeLabel.Text = "種類";
            // 
            // _typeComboBox
            // 
            this._typeComboBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._typeComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this._typeComboBox.FormattingEnabled = true;
            this._typeComboBox.Name = "_typeComboBox";
            this._typeComboBox.Size = new System.Drawing.Size(300, 20);
            this._typeComboBox.TabIndex = 3;
            // 
            // _categoryLabel
            // 
            this._categoryLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._categoryLabel.AutoSize = true;
            this._categoryLabel.Name = "_categoryLabel";
            this._categoryLabel.TabIndex = 4;
            this._categoryLabel.Text = "カテゴリ（複数選択可）";
            // 
            // _categoryTree
            // 
            this._categoryTree.AccessibleName = "カテゴリ";
            this._categoryTree.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._categoryTree.Name = "_categoryTree";
            this._categoryTree.Size = new System.Drawing.Size(300, 90);
            this._categoryTree.TabIndex = 5;
            // 
            // _labelLabel
            // 
            this._labelLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._labelLabel.AutoSize = true;
            this._labelLabel.Name = "_labelLabel";
            this._labelLabel.TabIndex = 6;
            this._labelLabel.Text = "表示名（空ならキー）";
            // 
            // _labelTextBox
            // 
            this._labelTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._labelTextBox.Name = "_labelTextBox";
            this._labelTextBox.Size = new System.Drawing.Size(300, 19);
            this._labelTextBox.TabIndex = 7;
            // 
            // _descriptionLabel
            // 
            this._descriptionLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._descriptionLabel.AutoSize = true;
            this._descriptionLabel.Name = "_descriptionLabel";
            this._descriptionLabel.TabIndex = 8;
            this._descriptionLabel.Text = "説明（省略可）";
            // 
            // _descriptionTextBox
            // 
            this._descriptionTextBox.AcceptsReturn = true;
            this._descriptionTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._descriptionTextBox.Multiline = true;
            this._descriptionTextBox.Name = "_descriptionTextBox";
            this._descriptionTextBox.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this._descriptionTextBox.Size = new System.Drawing.Size(300, 60);
            this._descriptionTextBox.TabIndex = 9;
            // 
            // _minimumLabel
            // 
            this._minimumLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._minimumLabel.AutoSize = true;
            this._minimumLabel.Name = "_minimumLabel";
            this._minimumLabel.TabIndex = 10;
            this._minimumLabel.Text = "最小値（空なら制限なし）";
            // 
            // _minimumTextBox
            // 
            this._minimumTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._minimumTextBox.Name = "_minimumTextBox";
            this._minimumTextBox.Size = new System.Drawing.Size(300, 19);
            this._minimumTextBox.TabIndex = 11;
            // 
            // _maximumLabel
            // 
            this._maximumLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._maximumLabel.AutoSize = true;
            this._maximumLabel.Name = "_maximumLabel";
            this._maximumLabel.TabIndex = 12;
            this._maximumLabel.Text = "最大値（空なら制限なし）";
            // 
            // _maximumTextBox
            // 
            this._maximumTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._maximumTextBox.Name = "_maximumTextBox";
            this._maximumTextBox.Size = new System.Drawing.Size(300, 19);
            this._maximumTextBox.TabIndex = 13;
            // 
            // _stepLabel
            // 
            this._stepLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._stepLabel.AutoSize = true;
            this._stepLabel.Name = "_stepLabel";
            this._stepLabel.TabIndex = 14;
            this._stepLabel.Text = "刻み幅（空なら 1）";
            // 
            // _stepTextBox
            // 
            this._stepTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._stepTextBox.Name = "_stepTextBox";
            this._stepTextBox.Size = new System.Drawing.Size(300, 19);
            this._stepTextBox.TabIndex = 15;
            // 
            // _decimalPlacesLabel
            // 
            this._decimalPlacesLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._decimalPlacesLabel.AutoSize = true;
            this._decimalPlacesLabel.Name = "_decimalPlacesLabel";
            this._decimalPlacesLabel.TabIndex = 16;
            this._decimalPlacesLabel.Text = "小数桁数（空なら 0）";
            // 
            // _decimalPlacesTextBox
            // 
            this._decimalPlacesTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._decimalPlacesTextBox.Name = "_decimalPlacesTextBox";
            this._decimalPlacesTextBox.Size = new System.Drawing.Size(300, 19);
            this._decimalPlacesTextBox.TabIndex = 17;
            // 
            // _maxLengthLabel
            // 
            this._maxLengthLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._maxLengthLabel.AutoSize = true;
            this._maxLengthLabel.Name = "_maxLengthLabel";
            this._maxLengthLabel.TabIndex = 18;
            this._maxLengthLabel.Text = "最大文字数（空なら制限なし）";
            // 
            // _maxLengthTextBox
            // 
            this._maxLengthTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._maxLengthTextBox.Name = "_maxLengthTextBox";
            this._maxLengthTextBox.Size = new System.Drawing.Size(300, 19);
            this._maxLengthTextBox.TabIndex = 19;
            // 
            // _optionsLabel
            // 
            this._optionsLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._optionsLabel.AutoSize = true;
            this._optionsLabel.Name = "_optionsLabel";
            this._optionsLabel.TabIndex = 20;
            this._optionsLabel.Text = "選択肢（1行に1つ）";
            // 
            // _optionsTextBox
            // 
            this._optionsTextBox.AcceptsReturn = true;
            this._optionsTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._optionsTextBox.Multiline = true;
            this._optionsTextBox.Name = "_optionsTextBox";
            this._optionsTextBox.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this._optionsTextBox.Size = new System.Drawing.Size(300, 90);
            this._optionsTextBox.TabIndex = 21;
            // 
            // _fixedValueLabel
            // 
            this._fixedValueLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._fixedValueLabel.AutoSize = true;
            this._fixedValueLabel.Name = "_fixedValueLabel";
            this._fixedValueLabel.TabIndex = 22;
            this._fixedValueLabel.Text = "固定値";
            // 
            // _fixedValueTextBox
            // 
            this._fixedValueTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._fixedValueTextBox.Name = "_fixedValueTextBox";
            this._fixedValueTextBox.Size = new System.Drawing.Size(300, 19);
            this._fixedValueTextBox.TabIndex = 23;
            // 
            // _initialValueCheckBox
            // 
            this._initialValueCheckBox.AutoSize = true;
            this._initialValueCheckBox.Name = "_initialValueCheckBox";
            this._initialValueCheckBox.TabIndex = 24;
            this._initialValueCheckBox.Text = "初期値を指定する";
            this._initialValueCheckBox.UseVisualStyleBackColor = true;
            // 
            // _initialValueTextBox
            // 
            this._initialValueTextBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this._initialValueTextBox.Name = "_initialValueTextBox";
            this._initialValueTextBox.Size = new System.Drawing.Size(300, 19);
            this._initialValueTextBox.TabIndex = 25;
            // 
            // _requiredCheckBox
            // 
            this._requiredCheckBox.AutoSize = true;
            this._requiredCheckBox.Name = "_requiredCheckBox";
            this._requiredCheckBox.TabIndex = 26;
            this._requiredCheckBox.Text = "必須にする";
            this._requiredCheckBox.UseVisualStyleBackColor = true;
            // 
            // _settingCheckedCheckBox
            // 
            this._settingCheckedCheckBox.AutoSize = true;
            this._settingCheckedCheckBox.Name = "_settingCheckedCheckBox";
            this._settingCheckedCheckBox.TabIndex = 27;
            this._settingCheckedCheckBox.Text = "新しいファイルでは、最初からチェックを付ける";
            this._settingCheckedCheckBox.UseVisualStyleBackColor = true;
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
            // SettingsEditorForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.CancelButton = this._cancelButton;
            this.ClientSize = new System.Drawing.Size(784, 561);
            this.Controls.Add(this._splitContainer);
            this.Controls.Add(this._dialogButtonPanel);
            this.MinimizeBox = false;
            this.MinimumSize = new System.Drawing.Size(600, 360);
            this.Name = "SettingsEditorForm";
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "settings.json の編集 - ConfigCraft";
            this._categoryPanel.ResumeLayout(false);
            this._categoryPanel.PerformLayout();
            this._settingPanel.ResumeLayout(false);
            this._settingPanel.PerformLayout();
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
        private System.Windows.Forms.TableLayoutPanel _categoryPanel;
        private System.Windows.Forms.TableLayoutPanel _settingPanel;
        private System.Windows.Forms.Button _addCategoryButton;
        private System.Windows.Forms.Button _addSettingButton;
        private System.Windows.Forms.Button _removeButton;
        private System.Windows.Forms.Button _moveUpButton;
        private System.Windows.Forms.Button _moveDownButton;
        private System.Windows.Forms.Button _assignCategoriesButton;
        private System.Windows.Forms.Button _importCategoriesButton;
        private System.Windows.Forms.Label _categoryNameLabel;
        private System.Windows.Forms.TextBox _categoryNameTextBox;
        private System.Windows.Forms.Label _parentLabel;
        private ConfigCraft.Controls.LargeComboBox _parentComboBox;
        private System.Windows.Forms.CheckBox _checkedCheckBox;
        private System.Windows.Forms.Label _patternsLabel;
        private System.Windows.Forms.TextBox _patternsTextBox;
        private System.Windows.Forms.Label _keyLabel;
        private System.Windows.Forms.TextBox _keyTextBox;
        private System.Windows.Forms.Label _typeLabel;
        private System.Windows.Forms.ComboBox _typeComboBox;
        private System.Windows.Forms.Label _categoryLabel;
        private ConfigCraft.Controls.LargeTreeView _categoryTree;
        private System.Windows.Forms.Label _labelLabel;
        private System.Windows.Forms.TextBox _labelTextBox;
        private System.Windows.Forms.Label _descriptionLabel;
        private System.Windows.Forms.TextBox _descriptionTextBox;
        private System.Windows.Forms.Label _minimumLabel;
        private System.Windows.Forms.TextBox _minimumTextBox;
        private System.Windows.Forms.Label _maximumLabel;
        private System.Windows.Forms.TextBox _maximumTextBox;
        private System.Windows.Forms.Label _stepLabel;
        private System.Windows.Forms.TextBox _stepTextBox;
        private System.Windows.Forms.Label _decimalPlacesLabel;
        private System.Windows.Forms.TextBox _decimalPlacesTextBox;
        private System.Windows.Forms.Label _maxLengthLabel;
        private System.Windows.Forms.TextBox _maxLengthTextBox;
        private System.Windows.Forms.Label _optionsLabel;
        private System.Windows.Forms.TextBox _optionsTextBox;
        private System.Windows.Forms.Label _fixedValueLabel;
        private System.Windows.Forms.TextBox _fixedValueTextBox;
        private System.Windows.Forms.CheckBox _initialValueCheckBox;
        private System.Windows.Forms.TextBox _initialValueTextBox;
        private System.Windows.Forms.CheckBox _requiredCheckBox;
        private System.Windows.Forms.CheckBox _settingCheckedCheckBox;
        private System.Windows.Forms.Button _saveButton;
        private System.Windows.Forms.Button _cancelButton;
    }
}
