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
            this._menuStrip = new System.Windows.Forms.MenuStrip();
            this._fileMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this._newMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this._openMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this._saveMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this._saveAsMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this._toolMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this._editDefinitionsMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this._editDependenciesMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this._splitContainer = new System.Windows.Forms.SplitContainer();
            this._settingTreePanel = new ConfigCraft.Controls.SettingTreePanel();
            this._previewTextBox = new ConfigCraft.Controls.PreviewTextBox();
            ((System.ComponentModel.ISupportInitialize)(this._splitContainer)).BeginInit();
            this._menuStrip.SuspendLayout();
            this._splitContainer.Panel1.SuspendLayout();
            this._splitContainer.Panel2.SuspendLayout();
            this._splitContainer.SuspendLayout();
            this.SuspendLayout();
            // 
            // _menuStrip
            // 
            this._menuStrip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this._fileMenuItem,
            this._toolMenuItem});
            this._menuStrip.Location = new System.Drawing.Point(0, 0);
            this._menuStrip.Name = "_menuStrip";
            this._menuStrip.Size = new System.Drawing.Size(784, 24);
            this._menuStrip.TabIndex = 1;
            // 
            // _fileMenuItem
            // 
            this._fileMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this._newMenuItem,
            this._openMenuItem,
            this._saveMenuItem,
            this._saveAsMenuItem});
            this._fileMenuItem.Name = "_fileMenuItem";
            this._fileMenuItem.Text = "ファイル(&F)";
            // 
            // _newMenuItem
            // 
            this._newMenuItem.Name = "_newMenuItem";
            this._newMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.N)));
            this._newMenuItem.Text = "新規作成(&N)";
            this._newMenuItem.Click += new System.EventHandler(this.OnNewMenuItemClick);
            // 
            // _openMenuItem
            // 
            this._openMenuItem.Name = "_openMenuItem";
            this._openMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.O)));
            this._openMenuItem.Text = "開く(&O)...";
            this._openMenuItem.Click += new System.EventHandler(this.OnOpenMenuItemClick);
            // 
            // _saveMenuItem
            // 
            this._saveMenuItem.Name = "_saveMenuItem";
            this._saveMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.S)));
            this._saveMenuItem.Text = "上書き保存(&S)";
            this._saveMenuItem.Click += new System.EventHandler(this.OnSaveMenuItemClick);
            // 
            // _saveAsMenuItem
            // 
            this._saveAsMenuItem.Name = "_saveAsMenuItem";
            this._saveAsMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)(((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.Shift) | System.Windows.Forms.Keys.S)));
            this._saveAsMenuItem.Text = "名前を付けて保存(&A)...";
            this._saveAsMenuItem.Click += new System.EventHandler(this.OnSaveAsMenuItemClick);
            // 
            // _toolMenuItem
            // 
            this._toolMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this._editDefinitionsMenuItem,
            this._editDependenciesMenuItem});
            this._toolMenuItem.Name = "_toolMenuItem";
            this._toolMenuItem.Text = "ツール(&T)";
            // 
            // _editDefinitionsMenuItem
            // 
            this._editDefinitionsMenuItem.Name = "_editDefinitionsMenuItem";
            this._editDefinitionsMenuItem.Text = "settings.json の編集(&E)...";
            this._editDefinitionsMenuItem.Click += new System.EventHandler(this.OnEditDefinitionsMenuItemClick);
            // 
            // _editDependenciesMenuItem
            // 
            this._editDependenciesMenuItem.Name = "_editDependenciesMenuItem";
            this._editDependenciesMenuItem.Text = "dependencies.json の編集(&D)...";
            this._editDependenciesMenuItem.Click += new System.EventHandler(this.OnEditDependenciesMenuItemClick);
            // 
            // _splitContainer
            // 
            this._splitContainer.Dock = System.Windows.Forms.DockStyle.Fill;
            this._splitContainer.Location = new System.Drawing.Point(0, 24);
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
            this._splitContainer.Size = new System.Drawing.Size(784, 537);
            this._splitContainer.SplitterDistance = 460;
            this._splitContainer.TabIndex = 0;
            this._splitContainer.TabStop = false;
            // 
            // _settingTreePanel
            // 
            this._settingTreePanel.Dock = System.Windows.Forms.DockStyle.Fill;
            this._settingTreePanel.Location = new System.Drawing.Point(0, 0);
            this._settingTreePanel.Name = "_settingTreePanel";
            this._settingTreePanel.Size = new System.Drawing.Size(460, 537);
            this._settingTreePanel.TabIndex = 0;
            // 
            // _previewTextBox
            // 
            this._previewTextBox.Dock = System.Windows.Forms.DockStyle.Fill;
            this._previewTextBox.Location = new System.Drawing.Point(0, 0);
            this._previewTextBox.Name = "_previewTextBox";
            this._previewTextBox.Size = new System.Drawing.Size(320, 537);
            this._previewTextBox.TabIndex = 0;
            // 
            // MainForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(784, 561);
            this.Controls.Add(this._splitContainer);
            this.Controls.Add(this._menuStrip);
            this.MainMenuStrip = this._menuStrip;
            this.MinimumSize = new System.Drawing.Size(480, 320);
            this.Name = "MainForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "ConfigCraft";
            this._menuStrip.ResumeLayout(false);
            this._menuStrip.PerformLayout();
            this._splitContainer.Panel1.ResumeLayout(false);
            this._splitContainer.Panel2.ResumeLayout(false);
            this._splitContainer.Panel2.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this._splitContainer)).EndInit();
            this._splitContainer.ResumeLayout(false);
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        #endregion

        private System.Windows.Forms.MenuStrip _menuStrip;
        private System.Windows.Forms.ToolStripMenuItem _fileMenuItem;
        private System.Windows.Forms.ToolStripMenuItem _newMenuItem;
        private System.Windows.Forms.ToolStripMenuItem _openMenuItem;
        private System.Windows.Forms.ToolStripMenuItem _saveMenuItem;
        private System.Windows.Forms.ToolStripMenuItem _saveAsMenuItem;
        private System.Windows.Forms.ToolStripMenuItem _toolMenuItem;
        private System.Windows.Forms.ToolStripMenuItem _editDefinitionsMenuItem;
        private System.Windows.Forms.ToolStripMenuItem _editDependenciesMenuItem;
        private System.Windows.Forms.SplitContainer _splitContainer;
        private ConfigCraft.Controls.SettingTreePanel _settingTreePanel;
        private ConfigCraft.Controls.PreviewTextBox _previewTextBox;
    }
}
