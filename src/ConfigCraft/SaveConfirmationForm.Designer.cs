namespace ConfigCraft
{
    partial class SaveConfirmationForm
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
            this._layoutPanel = new System.Windows.Forms.TableLayoutPanel();
            this._messageLabel = new System.Windows.Forms.Label();
            this._buttonPanel = new System.Windows.Forms.FlowLayoutPanel();
            this._saveButton = new System.Windows.Forms.Button();
            this._discardButton = new System.Windows.Forms.Button();
            this._cancelButton = new System.Windows.Forms.Button();
            this._layoutPanel.SuspendLayout();
            this._buttonPanel.SuspendLayout();
            this.SuspendLayout();
            // 
            // _layoutPanel
            // 
            this._layoutPanel.AutoSize = true;
            this._layoutPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this._layoutPanel.ColumnCount = 1;
            this._layoutPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this._layoutPanel.Controls.Add(this._messageLabel, 0, 0);
            this._layoutPanel.Controls.Add(this._buttonPanel, 0, 1);
            this._layoutPanel.Location = new System.Drawing.Point(0, 0);
            this._layoutPanel.Name = "_layoutPanel";
            this._layoutPanel.Padding = new System.Windows.Forms.Padding(12);
            this._layoutPanel.RowCount = 2;
            this._layoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._layoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this._layoutPanel.TabIndex = 0;
            // 
            // _messageLabel
            // 
            this._messageLabel.AutoSize = true;
            this._messageLabel.Margin = new System.Windows.Forms.Padding(3, 6, 3, 18);
            this._messageLabel.MaximumSize = new System.Drawing.Size(400, 0);
            this._messageLabel.Name = "_messageLabel";
            this._messageLabel.TabIndex = 0;
            this._messageLabel.UseMnemonic = false;
            // 
            // _buttonPanel
            // 
            this._buttonPanel.Anchor = System.Windows.Forms.AnchorStyles.Right;
            this._buttonPanel.AutoSize = true;
            this._buttonPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this._buttonPanel.Controls.Add(this._saveButton);
            this._buttonPanel.Controls.Add(this._discardButton);
            this._buttonPanel.Controls.Add(this._cancelButton);
            this._buttonPanel.Margin = new System.Windows.Forms.Padding(0);
            this._buttonPanel.Name = "_buttonPanel";
            this._buttonPanel.TabIndex = 1;
            this._buttonPanel.WrapContents = false;
            // 
            // _saveButton
            // 
            this._saveButton.AutoSize = true;
            this._saveButton.DialogResult = System.Windows.Forms.DialogResult.Yes;
            this._saveButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._saveButton.Name = "_saveButton";
            this._saveButton.TabIndex = 0;
            this._saveButton.Text = "保存する(&S)";
            this._saveButton.UseVisualStyleBackColor = true;
            // 
            // _discardButton
            // 
            this._discardButton.AutoSize = true;
            this._discardButton.DialogResult = System.Windows.Forms.DialogResult.No;
            this._discardButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._discardButton.Name = "_discardButton";
            this._discardButton.TabIndex = 1;
            this._discardButton.Text = "保存しない(&N)";
            this._discardButton.UseVisualStyleBackColor = true;
            // 
            // _cancelButton
            // 
            this._cancelButton.AutoSize = true;
            this._cancelButton.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this._cancelButton.MinimumSize = new System.Drawing.Size(96, 26);
            this._cancelButton.Name = "_cancelButton";
            this._cancelButton.TabIndex = 2;
            this._cancelButton.Text = "キャンセル";
            this._cancelButton.UseVisualStyleBackColor = true;
            // 
            // SaveConfirmationForm
            // 
            this.AcceptButton = this._saveButton;
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.AutoSize = true;
            this.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.CancelButton = this._cancelButton;
            this.ClientSize = new System.Drawing.Size(330, 92);
            this.Controls.Add(this._layoutPanel);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "SaveConfirmationForm";
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "ConfigCraft";
            this._layoutPanel.ResumeLayout(false);
            this._layoutPanel.PerformLayout();
            this._buttonPanel.ResumeLayout(false);
            this._buttonPanel.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel _layoutPanel;
        private System.Windows.Forms.Label _messageLabel;
        private System.Windows.Forms.FlowLayoutPanel _buttonPanel;
        private System.Windows.Forms.Button _saveButton;
        private System.Windows.Forms.Button _discardButton;
        private System.Windows.Forms.Button _cancelButton;
    }
}
