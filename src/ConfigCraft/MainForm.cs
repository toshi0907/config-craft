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

        // 定義ファイルを置いたフォルダー。
        private readonly string _definitionFolder;

        private readonly IFileDialogs _dialogs;

        // 設定の定義と依存関係。入力欄の作成に使う。
        private DependencyRuleSet _ruleSet;

        // 表示している設定ファイルの入力欄。
        private SettingInputGroup _inputGroup;

        // 開いているファイル。まだ保存していない新しい設定ファイルなら null。
        private string _filePath;

        /// <param name="ruleSet">設定の定義と依存関係。</param>
        /// <param name="definitionFolder">定義ファイルを置いたフォルダー。</param>
        public MainForm(DependencyRuleSet ruleSet, string definitionFolder)
            : this(ruleSet, definitionFolder, new FileDialogs())
        {
        }

        public MainForm(DependencyRuleSet ruleSet, string definitionFolder, IFileDialogs dialogs)
        {
            if (ruleSet == null)
            {
                throw new ArgumentNullException("ruleSet");
            }
            if (definitionFolder == null)
            {
                throw new ArgumentNullException("definitionFolder");
            }
            if (dialogs == null)
            {
                throw new ArgumentNullException("dialogs");
            }
            _ruleSet = ruleSet;
            _definitionFolder = definitionFolder;
            _dialogs = dialogs;
            InitializeComponent();
            _previewPanel.EditingChanged += OnPreviewEditingChanged;
            _previewPanel.ApplyRequested += (sender, e) => ApplyPreviewEdit();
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
        /// 開いたファイルに、設定定義ファイルに定義がない設定があれば、登録する画面を表示します。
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
            RegisterUnregisteredSettings(document);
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
        /// プレビューを直接編集していれば、その内容を設定に反映して編集を終えます。
        /// 形式の誤りか、同じ設定の行の重複があれば、行の番号と理由を表示し、編集を続けられるようにします。
        /// 加えた行に、設定定義ファイルに定義がない設定があれば、登録する画面を表示します。
        /// </summary>
        /// <returns>反映できたか、編集していなければ true。</returns>
        public bool ApplyPreviewEdit()
        {
            if (!_previewPanel.HasEdits)
            {
                _previewPanel.EndEdit();
                return true;
            }
            ConfigDocument previous = _inputGroup.CreateDocument();
            ConfigDocument document;
            try
            {
                document = ConfigDocument.Parse(_previewPanel.EditedText, previous.Encoding);
            }
            catch (ConfigFormatException ex)
            {
                ShowPreviewError(ex.LineNumber, ex.Message);
                return false;
            }
            IList<DuplicateEntry> duplicates = DuplicateEntry.Find(document, _ruleSet.Definitions);
            if (duplicates.Count > 0)
            {
                string message = "同じ設定の行が重複しています。使わない方の行を削除してください。"
                    + Environment.NewLine + Environment.NewLine
                    + string.Join(Environment.NewLine, duplicates.Take(MaxShownErrors).Select(
                        d => string.Format("{0}行目と{1}行目: {2}", d.FirstLineNumber, d.LineNumber, d.Key)));
                if (duplicates.Count > MaxShownErrors)
                {
                    message += Environment.NewLine
                        + string.Format("ほか {0} 件", duplicates.Count - MaxShownErrors);
                }
                ShowPreviewError(duplicates[0].LineNumber, message);
                return false;
            }
            ShowInputGroup(_inputGroup.Edit(document));
            UpdateTitle();
            RegisterUnregisteredSettings(GetAddedUnregisteredEntries(previous, document));
            return true;
        }

        /// <summary>
        /// 設定定義ファイルを編集する画面を表示し、保存されたら、編集中の値を残したまま入力欄に反映します。
        /// </summary>
        public void EditDefinitions()
        {
            SettingDefinitions definitions = LoadDefinitions();
            if (definitions == null)
            {
                return;
            }
            using (var editor = new SettingsEditorForm(_definitionFolder, definitions, _dialogs))
            {
                _dialogs.ShowSettingsEditor(this, editor);
                if (editor.SavedRuleSet != null)
                {
                    Redefine(editor.SavedRuleSet, editor.KeyChanges, editor.CategoryNameChanges);
                }
            }
        }

        /// <summary>
        /// 依存関係ファイルを編集する画面を表示し、保存されたら、編集中の値を残したまま入力欄に反映します。
        /// </summary>
        public void EditDependencies()
        {
            SettingDefinitions definitions = LoadDefinitions();
            if (definitions == null)
            {
                return;
            }
            if (!ConfirmLosingRemovedSettings(definitions))
            {
                return;
            }
            DependencyDraft draft;
            try
            {
                draft = DefinitionFiles.LoadDependencyDraft(_definitionFolder, definitions);
            }
            catch (DefinitionFileException ex)
            {
                _dialogs.ShowError(this, ex.Message);
                return;
            }
            using (var editor = new DependencyEditorForm(_definitionFolder, draft, _dialogs))
            {
                _dialogs.ShowDependencyEditor(this, editor);
                if (editor.SavedRuleSet != null)
                {
                    Redefine(editor.SavedRuleSet, NameChanges.None, NameChanges.None);
                }
            }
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

        /// <summary>
        /// 設定ファイルの内容に、設定定義ファイルに定義がない設定があれば、登録する画面を表示し、登録した設定を入力欄に加えます。
        /// </summary>
        private void RegisterUnregisteredSettings(ConfigDocument document)
        {
            if (document.Entries.All(e => _ruleSet.Definitions.FindForEntry(e) != null))
            {
                return;
            }
            SettingDefinitions definitions = LoadDefinitions();
            if (definitions == null)
            {
                return;
            }
            var settings = new UnregisteredSettings(definitions, document);
            // 起動した後に、ほかのアプリで定義に加えられていることもある。
            if (settings.Items.Count == 0)
            {
                return;
            }
            try
            {
                settings.AssignCategories();
            }
            catch (DefinitionDraftException ex)
            {
                // 振り分けられなくても、カテゴリを選んで登録できる。
                _dialogs.ShowError(this, ex.Message + Environment.NewLine
                    + "カテゴリを自動で振り分けずに、登録する画面を表示します。");
            }
            using (var form = new RegistrationForm(_definitionFolder, settings, _dialogs))
            {
                _dialogs.ShowRegistration(this, form);
                if (form.SavedRuleSet != null)
                {
                    Redefine(form.SavedRuleSet, NameChanges.None, NameChanges.None);
                }
            }
        }

        /// <summary>
        /// 直接の編集で加わった、定義がない設定の行を返します。登録しないことを選んだ設定を、編集のたびに尋ねないようにします。
        /// 同じキーの行は、値の違いから種類を推測できるように、前からあるものも含めます。
        /// </summary>
        private ConfigDocument GetAddedUnregisteredEntries(ConfigDocument previous, ConfigDocument document)
        {
            var previousTexts = new HashSet<string>(previous.Entries.Select(e => e.Key + "=" + e.Value));
            List<EntryLine> entries = document.Entries
                .Where(e => _ruleSet.Definitions.FindForEntry(e) == null).ToList();
            var addedKeys = new HashSet<string>(
                entries.Where(e => !previousTexts.Contains(e.Key + "=" + e.Value)).Select(e => e.Key));
            var added = new ConfigDocument();
            foreach (EntryLine entry in entries.Where(e => addedKeys.Contains(e.Key)))
            {
                added.Lines.Add(entry);
            }
            return added;
        }

        private void ShowPreviewError(int lineNumber, string message)
        {
            _previewPanel.SelectLine(lineNumber);
            _dialogs.ShowError(this, message);
        }

        /// <summary>
        /// 設定定義ファイルを、起動した後にほかのアプリで変えられた内容を失わないように、読み込み直します。
        /// 読み込めない場合は理由を表示し、null を返します。
        /// </summary>
        private SettingDefinitions LoadDefinitions()
        {
            try
            {
                return DefinitionFiles.LoadSettings(_definitionFolder);
            }
            catch (DefinitionFileException ex)
            {
                _dialogs.ShowError(this, ex.Message);
                return null;
            }
        }

        /// <summary>
        /// 編集中の設定が、ほかで設定定義ファイルから取り除かれたか、キーが変えられていれば、続けてよいかを尋ねます。
        /// 変更後のキーが分からず、保存していない入力を引き継げないためです。
        /// </summary>
        /// <returns>続けてよければ true。</returns>
        private bool ConfirmLosingRemovedSettings(SettingDefinitions definitions)
        {
            _inputGroup.CommitPendingInputs();
            List<string> removed = _ruleSet.Definitions.Items
                .Where(d => definitions.Find(d.Key) == null).Select(GetDisplayName).ToList();
            if (removed.Count == 0 || !_inputGroup.IsModified)
            {
                return true;
            }
            string message = string.Format(
                "起動した後に、次の設定が「{0}」からなくなりました。続けて依存関係を保存すると、"
                    + "これらの設定に入力した、保存していない値を失うことがあります。続けますか？{1}{1}{2}",
                DefinitionFiles.SettingsFileName,
                Environment.NewLine,
                string.Join(Environment.NewLine, removed.Take(MaxShownErrors)));
            if (removed.Count > MaxShownErrors)
            {
                message += Environment.NewLine + string.Format("ほか {0} 件", removed.Count - MaxShownErrors);
            }
            return _dialogs.Confirm(this, message);
        }

        /// <summary>保存した新しい定義を、編集中の値を残したまま入力欄に反映します。</summary>
        private void Redefine(DependencyRuleSet ruleSet, NameChanges keyChanges, NameChanges categoryNameChanges)
        {
            ShowInputGroup(_inputGroup.Redefine(ruleSet, keyChanges, categoryNameChanges));
            _ruleSet = ruleSet;
            UpdateTitle();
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
            if (!IsModified)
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
            _settingTreePanel.SelectFirstInput();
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

        /// <summary>保存できない値があれば、対象の設定と理由を表示します。プレビューを直接編集していれば、先に反映します。</summary>
        /// <returns>保存できれば true。</returns>
        private bool ConfirmSavable()
        {
            if (!ApplyPreviewEdit())
            {
                return false;
            }
            // 入力途中の内容も、ここで確定する。
            if (_inputGroup.CanSave)
            {
                return true;
            }
            List<string> errors = _inputGroup.Definitions.Places
                .Select(p => new { Place = p, State = _inputGroup.GetState(p) })
                .Where(e => e.State.PreventsSaving)
                .Select(e => e.Place.AddCategoryName(GetDisplayName(e.Place.Definition)) + ": " + e.State.Error)
                .ToList();
            string message = errors.Count == 0
                ? "設定の値を反映できなかったため保存できません。"
                : "次の設定を直すまで保存できません。" + Environment.NewLine + Environment.NewLine
                    + string.Join(Environment.NewLine, errors.Take(MaxShownErrors));
            if (errors.Count > MaxShownErrors)
            {
                message += Environment.NewLine + string.Format("ほか {0} 件", errors.Count - MaxShownErrors);
            }
            // 選んでいないカテゴリの設定も、続けて直せるようにする。
            SettingPlace place = _inputGroup.FindFirstBlockingPlace();
            if (place != null)
            {
                _settingTreePanel.SelectSetting(place);
            }
            _dialogs.ShowError(this, message);
            return false;
        }

        // 入力欄には表示名、プレビューにはキーを表示しているため、どちらからも探せるようにする。
        internal static string GetDisplayName(SettingDefinition definition)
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

        /// <summary>未保存の変更があるかどうか。プレビューの、まだ反映していない編集も含めます。</summary>
        private bool IsModified
        {
            get { return _inputGroup.IsModified || _previewPanel.HasEdits; }
        }

        private void UpdateTitle()
        {
            Text = GetFileName() + (IsModified ? "*" : string.Empty) + " - ConfigCraft";
        }

        private string GetFileName()
        {
            return _filePath == null ? "無題" : Path.GetFileName(_filePath);
        }

        private void OnPreviewOutdated(object sender, EventArgs e)
        {
            UpdateTitle();
        }

        private void OnPreviewEditingChanged(object sender, EventArgs e)
        {
            // 編集している内容と食い違わないように、終えるまで、ほかで設定を変えられないようにする。
            bool isEditing = _previewPanel.IsEditing;
            _settingTreePanel.Enabled = !isEditing;
            _editDefinitionsMenuItem.Enabled = !isEditing;
            _editDependenciesMenuItem.Enabled = !isEditing;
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

        private void OnEditDefinitionsMenuItemClick(object sender, EventArgs e)
        {
            EditDefinitions();
        }

        private void OnEditDependenciesMenuItemClick(object sender, EventArgs e)
        {
            EditDependencies();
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
            ShowInputGroup(new SettingInputGroup(_ruleSet, document));
        }

        /// <summary>表示している入力欄を破棄し、新しい入力欄に置き換えます。</summary>
        private void ShowInputGroup(SettingInputGroup inputGroup)
        {
            SettingInputGroup previous = _inputGroup;
            if (previous != null)
            {
                previous.PreviewOutdated -= OnPreviewOutdated;
            }
            _inputGroup = inputGroup;
            _inputGroup.PreviewOutdated += OnPreviewOutdated;
            _previewPanel.Source = inputGroup;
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
