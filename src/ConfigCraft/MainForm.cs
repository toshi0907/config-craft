using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Config;
using ConfigCraft.Controls;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;

namespace ConfigCraft
{
    public partial class MainForm : Form
    {
        // 保存できない理由を1度に表示する設定の数。多すぎるとメッセージが画面に収まらない。
        private const int MaxShownErrors = 10;

        // 起動時に読み込んだ設定の定義と依存関係。入力欄の作成に使う。
        private readonly DependencyRuleSet _ruleSet;

        private readonly IFileDialogs _dialogs;

        // 表示している設定ファイルの入力欄。
        private SettingInputGroup _inputGroup;

        // 開いているファイル。まだ保存していない新しい設定ファイルなら null。
        private string _filePath;

        public MainForm(DependencyRuleSet ruleSet)
            : this(ruleSet, new FileDialogs())
        {
        }

        public MainForm(DependencyRuleSet ruleSet, IFileDialogs dialogs)
        {
            if (ruleSet == null)
            {
                throw new ArgumentNullException("ruleSet");
            }
            if (dialogs == null)
            {
                throw new ArgumentNullException("dialogs");
            }
            _ruleSet = ruleSet;
            _dialogs = dialogs;
            InitializeComponent();
            ShowNewFile();
        }

        /// <summary>
        /// すべての設定が初期値の、新しい設定ファイルを表示します。
        /// 未保存の変更があれば、先に保存するかどうかを尋ねます。
        /// </summary>
        public void CreateNewFile()
        {
            if (ConfirmLosingChanges())
            {
                ShowNewFile();
            }
        }

        /// <summary>
        /// ファイルを選んで開きます。開けない場合は理由を表示し、編集中の内容を残します。
        /// 未保存の変更があれば、先に保存するかどうかを尋ねます。
        /// </summary>
        public void OpenFile()
        {
            if (!ConfirmLosingChanges())
            {
                return;
            }
            string path = _dialogs.SelectFileToOpen(this);
            if (path == null)
            {
                return;
            }
            ConfigDocument document;
            try
            {
                document = ConfigFile.Load(path);
            }
            catch (ConfigFileException ex)
            {
                _dialogs.ShowError(this, ex.Message);
                return;
            }
            ShowDocument(document);
            SetFilePath(path);
        }

        /// <summary>
        /// 開いているファイルに上書き保存します。まだファイルがなければ、保存先を選びます。
        /// 保存できない場合は理由を表示し、編集中の内容を残します。
        /// </summary>
        /// <returns>保存できれば true。保存できないか、保存先の選択が取り消されれば false。</returns>
        public bool SaveFile()
        {
            return _filePath == null ? SaveFileAs() : ConfirmSavable() && SaveTo(_filePath);
        }

        /// <summary>保存先を選んで保存し、以後はそのファイルを開いているものとして扱います。</summary>
        /// <returns><see cref="SaveFile"/> と同じです。</returns>
        public bool SaveFileAs()
        {
            // 保存先を選んだ後で保存できないと分かることがないように、先に確かめる。
            if (!ConfirmSavable())
            {
                return false;
            }
            string path = _dialogs.SelectFileToSave(this, _filePath);
            return path != null && SaveTo(path);
        }

        /// <summary>
        /// 未保存の変更があれば、閉じる前に保存するかどうかを尋ねます。Windows の終了で閉じる場合も同じです。
        /// </summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel && !ConfirmLosingChanges())
            {
                e.Cancel = true;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            SelectFirstInput();
        }

        private void ShowNewFile()
        {
            ShowDocument(new ConfigDocument());
            SetFilePath(null);
        }

        /// <summary>未保存の変更があれば、保存するかどうかを尋ね、選ばれたら保存します。</summary>
        /// <returns>元の操作を続けてよければ true。取り消されたか、保存できなければ false。</returns>
        private bool ConfirmLosingChanges()
        {
            // 入力途中の内容も、変更として扱う。
            _inputGroup.CommitPendingInputs();
            if (!_inputGroup.IsModified)
            {
                return true;
            }
            switch (_dialogs.ConfirmSave(this, GetFileName()))
            {
                case DialogResult.Yes:
                    return SaveFile();
                case DialogResult.No:
                    return true;
                default:
                    return false;
            }
        }

        private void SelectFirstInput()
        {
            // プレビューではなく、先頭の入力欄から操作を始められるようにする。
            _settingTreePanel.SelectNextControl(null, true, true, true, false);
        }

        private bool SaveTo(string path)
        {
            try
            {
                ConfigFile.Save(path, _inputGroup.CreateDocument());
            }
            catch (ConfigFileException ex)
            {
                _dialogs.ShowError(this, ex.Message);
                return false;
            }
            _inputGroup.MarkAsSaved();
            SetFilePath(path);
            return true;
        }

        /// <summary>保存できない値があれば、対象の設定と理由を表示します。</summary>
        /// <returns>保存できれば true。</returns>
        private bool ConfirmSavable()
        {
            // 入力途中の内容も、ここで確定する。
            if (_inputGroup.CanSave)
            {
                return true;
            }
            List<string> errors = _inputGroup.Definitions.Items
                .Where(d => _inputGroup.GetState(d.Key).PreventsSaving)
                .Select(d => GetDisplayName(d) + ": " + _inputGroup.GetError(d.Key))
                .ToList();
            string message = errors.Count == 0
                ? "設定の値を反映できなかったため保存できません。"
                : "次の設定を直すまで保存できません。" + Environment.NewLine + Environment.NewLine
                    + string.Join(Environment.NewLine, errors.Take(MaxShownErrors));
            if (errors.Count > MaxShownErrors)
            {
                message += Environment.NewLine + string.Format("ほか {0} 件", errors.Count - MaxShownErrors);
            }
            _dialogs.ShowError(this, message);
            return false;
        }

        // 入力欄には表示名、プレビューにはキーを表示しているため、どちらからも探せるようにする。
        private static string GetDisplayName(SettingDefinition definition)
        {
            return definition.Label == definition.Key
                ? definition.Key
                : string.Format("{0}（{1}）", definition.Label, definition.Key);
        }

        private void SetFilePath(string path)
        {
            _filePath = path;
            UpdateTitle();
        }

        private void UpdateTitle()
        {
            Text = GetFileName() + (_inputGroup.IsModified ? "*" : string.Empty) + " - ConfigCraft";
        }

        private string GetFileName()
        {
            return _filePath == null ? "無題" : Path.GetFileName(_filePath);
        }

        private void OnPreviewOutdated(object sender, EventArgs e)
        {
            UpdateTitle();
        }

        private void OnNewMenuItemClick(object sender, EventArgs e)
        {
            CreateNewFile();
        }

        private void OnOpenMenuItemClick(object sender, EventArgs e)
        {
            OpenFile();
        }

        private void OnSaveMenuItemClick(object sender, EventArgs e)
        {
            SaveFile();
        }

        private void OnSaveAsMenuItemClick(object sender, EventArgs e)
        {
            SaveFileAs();
        }

        /// <summary>
        /// 設定ファイルの内容を表示します。入力欄はすべて作り直します。
        /// <paramref name="document"/> は保存する内容の元として使い続けるため、渡した後は変更しないでください。
        /// </summary>
        private void ShowDocument(ConfigDocument document)
        {
            if (_inputGroup != null)
            {
                // 入力途中のまま破棄すると、破棄している途中で確定して反映の処理が動くため、先に確定する。
                _inputGroup.CommitPendingInputs();
            }
            // 作成に失敗した時に、表示中の内容を失わないように先に作成する。
            var inputGroup = new SettingInputGroup(_ruleSet, document);
            SettingInputGroup previous = _inputGroup;
            if (previous != null)
            {
                previous.PreviewOutdated -= OnPreviewOutdated;
            }
            _inputGroup = inputGroup;
            _inputGroup.PreviewOutdated += OnPreviewOutdated;
            _previewTextBox.Source = inputGroup;
            _settingTreePanel.Source = inputGroup;
            if (previous != null)
            {
                previous.Dispose();
            }
            // 操作していた入力欄は破棄したため、新しい入力欄に移す。
            SelectFirstInput();
        }
    }
}
