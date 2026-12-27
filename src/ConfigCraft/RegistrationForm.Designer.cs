namespace ConfigCraft
{
    partial class RegistrationForm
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
            this._messageLabel = new System.Windows.Forms.Label();
            this._listView = new System.Windows.Forms.ListView();
            this._keyColumn = new System.Windows.Forms.ColumnHeader();
            this._valueColumn = new System.Windows.Forms.ColumnHeader();
            this._typeColumn = new System.Windows.Forms.ColumnHeader();
            this._categoryColumn = new System.Windows.Forms.ColumnHeader();
            this._selectionPanel = new System.Windows.Forms.FlowLayoutPanel();
            this._selectAllButton = new System.Windows.Forms.Button();
            this._countLabel = new System.Windows.Forms.Label();
            this._editPanel = new System.Windows.Forms.FlowLayoutPanel();
            this._editLabel = new System.Windows.Forms.Label();
            this._registerCheckBox = new System.Windows.Forms.CheckBox();
            this._typeLabel = new System.Windows.Forms.Label();
            this._typeComboBox = new System.Windows.Forms.ComboBox();
            this._categoryLabel = new System.Windows.Forms.Label();
            this._categoryComboBox = new ConfigCraft.Controls.LargeComboBox();
            this._dialogButtonPanel = new System.Windows.Forms.FlowLayoutPanel();
            this._registerButton = new System.Windows.Forms.Button();
            this._cancelButton = new System.Windows.Forms.Button();
            this._selectionPanel.SuspendLayout();
            this._editPanel.SuspendLayout();
            this._dialogButtonPanel.SuspendLayout();
            this.SuspendLayout();
            // 
            // _messageLabel
            // 
            this._messageLabel.Dock = System.Windows.Forms.DockStyle.Top;
            this._messageLabel.Location = new System.Drawing.Point(0, 0);
            this._messageLabel.Name = "_messageLabel";
            this._messageLabel.Padding = new System.Windows.Forms.Padding(6);
            this._messageLabel.Size = new System.Drawing.Size(784, 66);
            this._messageLabel.TabIndex = 0;
            this._messageLabel.Text = "開いたファイルに、settings.json に定義がない設定があります。チェックを付けた設定を settings.json に登録します。\r\nキーを書き込みます。種類が choice か fixed の設定は、値も書き込みます。同じキーで値が違う設定は、fixed にすると別々に登録できます。\r\n種類とカテゴリは、一覧で行を選んでから下で変えます。Ctrl キーか Shift キーを押しながら選ぶと、まとめて変えられます。\r\n登録しない設定はファイルに残り、次に開いた時にもう一度表示します。";
            this._messageLabel.UseMnemonic = false;
            // 
            // _listView
            // 
            this._listView.CheckBoxes = true;
            this._listView.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] {
            this._keyColumn,
            this._valueColumn,
            this._typeColumn,
            this._categoryColumn});
            this._listView.Dock = System.Windows.Forms.DockStyle.Fill;
            this._listView.FullRowSelect = true;
            this._listView.HeaderStyle = System.Windows.Forms.ColumnHeaderStyle.Nonclickable;
            this._listView.HideSelection = false;
            this._listView.Location = new System.Drawing.Point(0, 66);
            this._listView.Name = "_listView";
            this._listView.Size = new System.Drawing.Size(784, 381);
            this._listView.TabIndex = 1;
            this._listView.UseCompatibleStateImageBehavior = false;
            this._listView.View = System.Windows.Forms.View.Details;
            this._listView.ItemChecked += new System.Windows.Forms.ItemCheckedEventHandler(this.OnListViewChanged);
            this._listView.SelectedIndexChanged += new System.EventHandler(this.OnListViewChanged);
            this._listView.KeyDown += new System.Windows.Forms.KeyEventHandler(this.OnListViewKeyDown);
            // 
            // _keyColumn
            // 
            this._keyColumn.Text = "キー";
            this._keyColumn.Width = 220;
            // 
            // _valueColumn
            // 
            this._valueColumn.Text = "値";
            this._valueColumn.Width = 200;
            // 
            // _typeColumn
            // 
            this._typeColumn.Text = "種類";
            this._typeColumn.Width = 130;
            // 
            // _categoryColumn
            // 
            this._categoryColumn.Text = "カテゴリ";
            this._categoryColumn.Width = 200;
            // 
            // _selectionPanel
            // 
            this._selectionPanel.AutoSize = true;
            this._selectionPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this._selectionPanel.Controls.Add(this._selectAllButton);
            this._selectionPanel.Controls.Add(this._countLabel);
            this._selectionPanel.Dock = System.Windows.Forms.DockStyle.Bottom;
            this._selectionPanel.Location = new System.Drawing.Point(0, 447);
            this._selectionPanel.Name = "_selectionPanel";
            this._selectionPanel.Padding = new System.Windows.Forms.Padding(3);
            this._selectionPanel.Size = new System.Drawing.Size(784, 38);
            this._selectionPanel.TabIndex = 2;
            // 
            // _selectAllButton
            // 
            this._selectAllButton.AutoSize = true;
            this._selectAllButton.MinimumSize = new System.Drawing.Size(120, 26);
            this._selectAllButton.Name = "_selectAllButton";
            this._selectAllButton.TabIndex = 0;
            this._selectAllButton.Text = "すべての行を選ぶ(&A)";
            this._selectAllButton.UseVisualStyleBackColor = true;
            this._selectAllButton.Click += new System.EventHandler(this.OnSelectAllButtonClick);
            // 
            // _countLabel
            // 
            this._countLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._countLabel.AutoSize = true;
            this._countLabel.Name = "_countLabel";
            this._countLabel.TabIndex = 1;
            // 
            // _editPanel
            // 
            this._editPanel.AutoSize = true;
            this._editPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this._editPanel.Controls.Add(this._editLabel);
            this._editPanel.Controls.Add(this._registerCheckBox);
            this._editPanel.Controls.Add(this._typeLabel);
            this._editPanel.Controls.Add(this._typeComboBox);
            this._editPanel.Controls.Add(this._categoryLabel);
            this._editPanel.Controls.Add(this._categoryComboBox);
            this._editPanel.Dock = System.Windows.Forms.DockStyle.Bottom;
            this._editPanel.Location = new System.Drawing.Point(0, 485);
            this._editPanel.Name = "_editPanel";
            this._editPanel.Padding = new System.Windows.Forms.Padding(3);
            this._editPanel.Size = new System.Drawing.Size(784, 38);
            this._editPanel.TabIndex = 3;
            // 
            // _editLabel
            // 
            this._editLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._editLabel.AutoSize = true;
            this._editLabel.Name = "_editLabel";
            this._editLabel.TabIndex = 0;
            this._editLabel.Text = "選んだ行:";
            // 
            // _registerCheckBox
            // 
            this._registerCheckBox.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._registerCheckBox.AutoSize = true;
            this._registerCheckBox.Name = "_registerCheckBox";
            this._registerCheckBox.TabIndex = 1;
            this._registerCheckBox.Text = "登録する(&G)";
            this._registerCheckBox.UseVisualStyleBackColor = true;
            this._registerCheckBox.CheckStateChanged += new System.EventHandler(this.OnRegisterCheckBoxCheckStateChanged);
            // 
            // _typeLabel
            // 
            this._typeLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._typeLabel.AutoSize = true;
            this._typeLabel.Name = "_typeLabel";
            this._typeLabel.TabIndex = 2;
            this._typeLabel.Text = "種類(&T):";
            // 
            // _typeComboBox
            // 
            this._typeComboBox.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._typeComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this._typeComboBox.Name = "_typeComboBox";
            this._typeComboBox.Size = new System.Drawing.Size(140, 20);
            this._typeComboBox.TabIndex = 3;
            this._typeComboBox.SelectedIndexChanged += new System.EventHandler(this.OnTypeComboBoxSelectedIndexChanged);
            // 
            // _categoryLabel
            // 
            this._categoryLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._categoryLabel.AutoSize = true;
            this._categoryLabel.Name = "_categoryLabel";
            this._categoryLabel.TabIndex = 4;
            this._categoryLabel.Text = "カテゴリ(&C):";
            // 
            // _categoryComboBox
            // 
            this._categoryComboBox.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this._categoryComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this._categoryComboBox.Name = "_categoryComboBox";
            this._categoryComboBox.Size = new System.Drawing.Size(260, 20);
            this._categoryComboBox.TabIndex = 5;
            this._categoryComboBox.SelectedIndexChanged += new System.EventHandler(this.OnCategoryComboBoxSelectedIndexChanged);
            // 
            // _dialogButtonPanel
            // 
            this._dialogButtonPanel.AutoSize = true;
            this._dialogButtonPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this._dialogButtonPanel.Controls.Add(this._cancelButton);
            this._dialogButtonPanel.Controls.Add(this._registerButton);
            this._dialogButtonPanel.Dock = System.Windows.Forms.DockStyle.Bottom;
            this._dialogButtonPanel.FlowDirection = System.Windows.Forms.FlowDirection.RightToLeft;
            this._dialogButtonPanel.Location = new System.Drawing.Point(0, 523);
            this._dialogButtonPanel.Name = "_dialogButtonPanel";
            this._dialogButtonPanel.Padding = new System.Windows.Forms.Padding(3);
            this._dialogButtonPanel.Size = new System.Drawing.Size(784, 38);
            this._dialogButtonPanel.TabIndex = 4;
            // 
            // _registerButton
            // 
            this._registerButton.AutoSize = true;
            this._registerButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._registerButton.Name = "_registerButton";
            this._registerButton.TabIndex = 0;
            this._registerButton.Text = "登録(&R)";
            this._registerButton.UseVisualStyleBackColor = true;
            this._registerButton.Click += new System.EventHandler(this.OnRegisterButtonClick);
            // 
            // _cancelButton
            // 
            this._cancelButton.AutoSize = true;
            this._cancelButton.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this._cancelButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._cancelButton.Name = "_cancelButton";
            this._cancelButton.TabIndex = 1;
            this._cancelButton.Text = "登録しない";
            this._cancelButton.UseVisualStyleBackColor = true;
            // 
            // RegistrationForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.CancelButton = this._cancelButton;
            this.ClientSize = new System.Drawing.Size(784, 561);
            this.Controls.Add(this._listView);
            this.Controls.Add(this._selectionPanel);
            this.Controls.Add(this._editPanel);
            this.Controls.Add(this._dialogButtonPanel);
            this.Controls.Add(this._messageLabel);
            this.MinimizeBox = false;
            this.MinimumSize = new System.Drawing.Size(700, 360);
            this.Name = "RegistrationForm";
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "未登録の設定の登録 - ConfigCraft";
            this._selectionPanel.ResumeLayout(false);
            this._selectionPanel.PerformLayout();
            this._editPanel.ResumeLayout(false);
            this._editPanel.PerformLayout();
            this._dialogButtonPanel.ResumeLayout(false);
            this._dialogButtonPanel.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        #endregion

        private System.Windows.Forms.Label _messageLabel;
        private System.Windows.Forms.ListView _listView;
        private System.Windows.Forms.ColumnHeader _keyColumn;
        private System.Windows.Forms.ColumnHeader _valueColumn;
        private System.Windows.Forms.ColumnHeader _typeColumn;
        private System.Windows.Forms.ColumnHeader _categoryColumn;
        private System.Windows.Forms.FlowLayoutPanel _selectionPanel;
        private System.Windows.Forms.Button _selectAllButton;
        private System.Windows.Forms.Label _countLabel;
        private System.Windows.Forms.FlowLayoutPanel _editPanel;
        private System.Windows.Forms.Label _editLabel;
        private System.Windows.Forms.CheckBox _registerCheckBox;
        private System.Windows.Forms.Label _typeLabel;
        private System.Windows.Forms.ComboBox _typeComboBox;
        private System.Windows.Forms.Label _categoryLabel;
        private ConfigCraft.Controls.LargeComboBox _categoryComboBox;
        private System.Windows.Forms.FlowLayoutPanel _dialogButtonPanel;
        private System.Windows.Forms.Button _registerButton;
        private System.Windows.Forms.Button _cancelButton;
    }
}
