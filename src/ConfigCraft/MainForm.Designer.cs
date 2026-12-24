namespace ConfigCraft
{
    partial class MainForm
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
            if (disposing && (_inputGroup != null))
            {
                _inputGroup.Dispose();
            }
        }

        #region Windows フォーム デザイナーで生成されたコード

        /// <summary>
        /// デザイナー サポートに必要なメソッドです。このメソッドの内容を
        /// コード エディターで変更しないでください。
        /// </summary>
        private void InitializeComponent()
        {
            this._splitContainer = new System.Windows.Forms.SplitContainer();
            this._settingTreePanel = new ConfigCraft.Controls.SettingTreePanel();
            this._previewTextBox = new ConfigCraft.Controls.PreviewTextBox();
            ((System.ComponentModel.ISupportInitialize)(this._splitContainer)).BeginInit();
            this._splitContainer.Panel1.SuspendLayout();
            this._splitContainer.Panel2.SuspendLayout();
            this._splitContainer.SuspendLayout();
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
            this._splitContainer.Panel1.Controls.Add(this._settingTreePanel);
            this._splitContainer.Panel1MinSize = 200;
            // 
            // _splitContainer.Panel2
            // 
            this._splitContainer.Panel2.Controls.Add(this._previewTextBox);
            this._splitContainer.Panel2MinSize = 150;
            this._splitContainer.Size = new System.Drawing.Size(784, 561);
            this._splitContainer.SplitterDistance = 460;
            this._splitContainer.TabIndex = 0;
            this._splitContainer.TabStop = false;
            // 
            // _settingTreePanel
            // 
            this._settingTreePanel.Dock = System.Windows.Forms.DockStyle.Fill;
            this._settingTreePanel.Location = new System.Drawing.Point(0, 0);
            this._settingTreePanel.Name = "_settingTreePanel";
            this._settingTreePanel.Size = new System.Drawing.Size(460, 561);
            this._settingTreePanel.TabIndex = 0;
            // 
            // _previewTextBox
            // 
            this._previewTextBox.Dock = System.Windows.Forms.DockStyle.Fill;
            this._previewTextBox.Location = new System.Drawing.Point(0, 0);
            this._previewTextBox.Name = "_previewTextBox";
            this._previewTextBox.Size = new System.Drawing.Size(320, 561);
            this._previewTextBox.TabIndex = 0;
            // 
            // MainForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(784, 561);
            this.Controls.Add(this._splitContainer);
            this.MinimumSize = new System.Drawing.Size(480, 320);
            this.Name = "MainForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "ConfigCraft";
            this._splitContainer.Panel1.ResumeLayout(false);
            this._splitContainer.Panel2.ResumeLayout(false);
            this._splitContainer.Panel2.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this._splitContainer)).EndInit();
            this._splitContainer.ResumeLayout(false);
            this.ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.SplitContainer _splitContainer;
        private ConfigCraft.Controls.SettingTreePanel _settingTreePanel;
        private ConfigCraft.Controls.PreviewTextBox _previewTextBox;
    }
}
