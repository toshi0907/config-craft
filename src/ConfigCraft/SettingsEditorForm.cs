using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Controls;
using ConfigCraft.Definitions;

namespace ConfigCraft
{
    /// <summary>
    /// 設定定義ファイル（settings.json）を編集する画面です。
    /// 保存すると画面を閉じ、<see cref="SavedDefinitions"/> で保存した定義を取得できます。
    /// </summary>
    public partial class SettingsEditorForm : Form
    {
        // 「種類」に並べる名前。SettingType の順序に合わせる。
        internal static readonly string[] TypeNames =
        {
            "flag（0 か 1）", "number（数字）", "text（文字）", "choice（選択）", "fixed（固定値）"
        };

        private readonly string _folder;
        private readonly DefinitionDraft _draft;
        private readonly IFileDialogs _dialogs;

        // 設定の「カテゴリ」に並べた項目。カテゴリの名称、階層、順序が変わったら null にして作り直す。
        private Dictionary<CategoryDraft, LargeTreeNode> _categoryNodes;

        // 選んだ項目の内容を入力欄に表示している間は true。
        private bool _showingItem;

        // 保存していない変更があれば true。
        private bool _isModified;

        /// <param name="folder">定義ファイルを置いたフォルダー。</param>
        /// <param name="definitions">フォルダーから読み込んだ、編集する定義。</param>
        /// <param name="dialogs">確認やエラーの表示。</param>
        public SettingsEditorForm(string folder, SettingDefinitions definitions, IFileDialogs dialogs)
        {
            if (folder == null)
            {
                throw new ArgumentNullException("folder");
            }
            if (definitions == null)
            {
                throw new ArgumentNullException("definitions");
            }
            if (dialogs == null)
            {
                throw new ArgumentNullException("dialogs");
            }
            _folder = folder;
            _draft = new DefinitionDraft(definitions);
            _dialogs = dialogs;
            InitializeComponent();
            _typeComboBox.Items.AddRange(TypeNames);
            _treeView.TextSelector = n => GetNodeText(n.Tag);
            _treeView.AfterSelect += (sender, e) => ShowSelectedItem();
            _categoryTree.TextSelector = n => GetCategoryChoiceText((CategoryDraft)n.Tag);
            BindInputs();
            RebuildTree(_draft.Categories.FirstOrDefault(c => c.Parent == null) ?? (object)_draft.Settings.FirstOrDefault());
            // 一覧から操作を始められるようにする。
            ActiveControl = _treeView;
        }

        /// <summary>保存した定義。保存していなければ null。</summary>
        public SettingDefinitions SavedDefinitions { get; private set; }

        /// <summary>設定のキーの変更。</summary>
        public NameChanges KeyChanges
        {
            get { return _draft.KeyChanges; }
        }

        /// <summary>カテゴリの名称の変更。</summary>
        public NameChanges CategoryNameChanges
        {
            get { return _draft.CategoryNameChanges; }
        }

        /// <summary>保存します。誤りがあれば理由を表示し、その項目を選びます。</summary>
        /// <returns>保存できれば true。</returns>
        public bool SaveDefinitions()
        {
            try
            {
                SavedDefinitions = DefinitionFile.Save(_folder, _draft.CreateDefinitions());
            }
            catch (DefinitionDraftException ex)
            {
                SelectItem(ex.Item);
                _dialogs.ShowError(this, ex.Message);
                return false;
            }
            catch (DefinitionFileException ex)
            {
                _dialogs.ShowError(this, ex.Message);
                return false;
            }
            _isModified = false;
            return true;
        }

        /// <summary>
        /// カテゴリのない設定を、編集中の正規表現でカテゴリに振り分け、その数を表示します。
        /// 振り分けられなければ、理由を表示して原因のカテゴリを選び、何も変えません。
        /// </summary>
        public void AssignCategories()
        {
            int count;
            try
            {
                count = _draft.AssignCategories();
            }
            catch (DefinitionDraftException ex)
            {
                SelectItem(ex.Item);
                _dialogs.ShowError(this, ex.Message);
                return;
            }
            if (count > 0)
            {
                _isModified = true;
                RebuildTree(SelectedItem, SelectedCategory);
            }
            _dialogs.ShowInformation(this, count > 0
                ? string.Format("{0} 件の設定をカテゴリに振り分けました。", count)
                : "カテゴリのない設定に、正規表現と一致するものはありませんでした。");
        }

        /// <summary>
        /// 選んだファイルのカテゴリの一覧を、編集中の内容に反映し、その結果を表示します。
        /// 反映できなければ、理由を表示して何も変えません。
        /// </summary>
        public void ImportCategories()
        {
            string path = _dialogs.SelectCategoryFile(this);
            if (path == null)
            {
                return;
            }
            CategoryImportResult result;
            try
            {
                result = _draft.ImportCategories(CategoryImport.Load(path));
            }
            catch (CategoryImportException ex)
            {
                ShowImportError(path, ex.Message);
                return;
            }
            catch (DefinitionDraftException ex)
            {
                SelectItem(ex.Item);
                ShowImportError(path, ex.Message);
                return;
            }
            if (result.IsChanged)
            {
                _isModified = true;
                RebuildTree(SelectedItem ?? _draft.Categories.First(c => c.Parent == null), SelectedCategory);
            }
            _dialogs.ShowInformation(this, result.IsChanged
                ? string.Format(
                    "{0} 件の設定のカテゴリを読み込みました。{1}（新しく追加した設定: {2} 件、カテゴリ: {3} 件）",
                    result.SettingCount, Environment.NewLine, result.AddedSettingCount, result.AddedCategoryCount)
                : "編集中の内容と同じため、何も変わりませんでした。");
        }

        private void ShowImportError(string path, string reason)
        {
            _dialogs.ShowError(this, string.Format(
                "「{0}」を読み込めません。{1}{1}{2}", Path.GetFileName(path), Environment.NewLine, reason));
        }

        /// <summary>未保存の変更があれば、閉じる前に保存するかどうかを尋ねます。</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel || !_isModified)
            {
                return;
            }
            switch (_dialogs.ConfirmSave(this, DefinitionFile.FileName))
            {
                case DialogResult.Yes:
                    e.Cancel = !SaveDefinitions();
                    break;
                case DialogResult.No:
                    break;
                default:
                    e.Cancel = true;
                    break;
            }
        }

        private object SelectedItem
        {
            get { return _treeView.SelectedNode == null ? null : _treeView.SelectedNode.Tag; }
        }

        /// <summary>選んだ項目を並べているカテゴリ。最上位にあれば null。</summary>
        private CategoryDraft SelectedCategory
        {
            get
            {
                LargeTreeNode node = _treeView.SelectedNode;
                return node == null || node.Parent == null ? null : (CategoryDraft)node.Parent.Tag;
            }
        }

        private void BindInputs()
        {
            _categoryNameTextBox.TextChanged += (sender, e) =>
                EditItem<CategoryDraft>(c =>
                {
                    c.Name = _categoryNameTextBox.Text;
                    _categoryNodes = null;
                });
            _checkedCheckBox.CheckedChanged += (sender, e) =>
                EditItem<CategoryDraft>(c => c.IsCheckedInitially = _checkedCheckBox.Checked);
            _patternsTextBox.TextChanged += (sender, e) =>
                EditItem<CategoryDraft>(c => c.Patterns = _patternsTextBox.Text);
            _parentComboBox.SelectedIndexChanged += (sender, e) => EditItem<CategoryDraft>(c =>
            {
                c.Parent = ((CategoryChoice)_parentComboBox.SelectedItem).Category;
                RebuildTree(c);
            });

            BindSetting(_keyTextBox, (s, text) => s.Key = text);
            BindSetting(_labelTextBox, (s, text) => s.Label = text);
            BindSetting(_descriptionTextBox, (s, text) => s.Description = text);
            BindSetting(_initialValueTextBox, (s, text) => s.InitialValue = text);
            BindSetting(_minimumTextBox, (s, text) => s.Minimum = text);
            BindSetting(_maximumTextBox, (s, text) => s.Maximum = text);
            BindSetting(_stepTextBox, (s, text) => s.Step = text);
            BindSetting(_decimalPlacesTextBox, (s, text) => s.DecimalPlaces = text);
            BindSetting(_maxLengthTextBox, (s, text) => s.MaxLength = text);
            BindSetting(_optionsTextBox, (s, text) => s.Options = text);
            BindSetting(_fixedValueTextBox, (s, text) => s.FixedValue = text);
            _requiredCheckBox.CheckedChanged += (sender, e) =>
                EditItem<SettingDraft>(s => s.IsRequired = _requiredCheckBox.Checked);
            _settingCheckedCheckBox.CheckedChanged += (sender, e) =>
                EditItem<SettingDraft>(s => s.IsCheckedInitially = _settingCheckedCheckBox.Checked);
            _initialValueCheckBox.CheckedChanged += (sender, e) => EditItem<SettingDraft>(s =>
            {
                s.HasInitialValue = _initialValueCheckBox.Checked;
                UpdateInputStates(s);
            });
            _typeComboBox.SelectedIndexChanged += (sender, e) => EditItem<SettingDraft>(s =>
            {
                s.Type = (SettingType)_typeComboBox.SelectedIndex;
                UpdateInputStates(s);
            });
            _categoryTree.CheckBoxClick += (sender, e) => EditItem<SettingDraft>(s =>
            {
                var category = (CategoryDraft)e.Node.Tag;
                CategoryDraft shown = SelectedCategory;
                if (!s.Categories.Remove(category))
                {
                    s.Categories.Add(category);
                    // カテゴリのない設定の場所から消えるため、加えた場所を選ぶ。
                    shown = shown ?? category;
                }
                RebuildTree(s, shown, false);
            });
        }

        private void BindSetting(TextBox textBox, Action<SettingDraft, string> setText)
        {
            textBox.TextChanged += (sender, e) => EditItem<SettingDraft>(s => setText(s, textBox.Text));
        }

        /// <summary>入力欄の変更を、選んでいる項目に反映します。項目を表示するための変更は無視します。</summary>
        private void EditItem<T>(Action<T> edit) where T : class
        {
            var item = SelectedItem as T;
            if (_showingItem || item == null)
            {
                return;
            }
            edit(item);
            _isModified = true;
            _treeView.RefreshTexts();
        }

        private void ShowSelectedItem()
        {
            var category = SelectedItem as CategoryDraft;
            var setting = SelectedItem as SettingDraft;
            _showingItem = true;
            try
            {
                _categoryPanel.Visible = category != null;
                _settingPanel.Visible = setting != null;
                if (category != null)
                {
                    ShowCategory(category);
                }
                if (setting != null)
                {
                    ShowSetting(setting);
                }
            }
            finally
            {
                _showingItem = false;
            }
            UpdateButtons();
        }

        private void ShowCategory(CategoryDraft category)
        {
            _categoryNameTextBox.Text = category.Name;
            _checkedCheckBox.Checked = category.IsCheckedInitially;
            _patternsTextBox.Text = category.Patterns;
            CategoryChoice[] choices = CategoryChoice.CreateAll(_draft.GetPossibleParents(category));
            _parentComboBox.SetChoices(choices, choices.First(c => c.Category == category.Parent));
        }

        private void ShowSetting(SettingDraft setting)
        {
            _keyTextBox.Text = setting.Key;
            _typeComboBox.SelectedIndex = (int)setting.Type;
            ShowCategoryChoices(setting);
            _labelTextBox.Text = setting.Label;
            // 「\n」だけの改行は、そのままでは改行して表示されない。
            _descriptionTextBox.Text = setting.Description.Replace("\r\n", "\n").Replace("\n", "\r\n");
            _requiredCheckBox.Checked = setting.IsRequired;
            _settingCheckedCheckBox.Checked = setting.IsCheckedInitially;
            _initialValueCheckBox.Checked = setting.HasInitialValue;
            _initialValueTextBox.Text = setting.InitialValue;
            _minimumTextBox.Text = setting.Minimum;
            _maximumTextBox.Text = setting.Maximum;
            _stepTextBox.Text = setting.Step;
            _decimalPlacesTextBox.Text = setting.DecimalPlaces;
            _maxLengthTextBox.Text = setting.MaxLength;
            _optionsTextBox.Text = setting.Options;
            _fixedValueTextBox.Text = setting.FixedValue;
            UpdateInputStates(setting);
        }

        /// <summary>すべてのカテゴリを階層で並べ、設定が属するものにチェックを付けます。</summary>
        private void ShowCategoryChoices(SettingDraft setting)
        {
            _categoryTree.BeginUpdate();
            if (_categoryNodes == null)
            {
                _categoryNodes = new Dictionary<CategoryDraft, LargeTreeNode>();
                _categoryTree.Clear();
                ILookup<CategoryDraft, CategoryDraft> categories = _draft.Categories.ToLookup(c => c.Parent);
                // 階層の数に上限がないため、再帰呼び出しは使わない。
                var remaining = new Queue<LargeTreeNode>(categories[null].Select(c => _categoryTree.Add(c)));
                while (remaining.Count > 0)
                {
                    LargeTreeNode node = remaining.Dequeue();
                    var category = (CategoryDraft)node.Tag;
                    node.IsChecked = false;
                    node.IsExpanded = true;
                    _categoryNodes.Add(category, node);
                    foreach (CategoryDraft child in categories[category])
                    {
                        remaining.Enqueue(node.Add(child));
                    }
                }
            }
            foreach (LargeTreeNode node in _categoryNodes.Values)
            {
                node.IsChecked = false;
            }
            foreach (CategoryDraft category in setting.Categories)
            {
                _categoryNodes[category].IsChecked = true;
            }
            _categoryTree.EndUpdate();
            _categoryTree.RefreshTexts();
            if (_categoryTree.SelectedNode == null || !_categoryTree.ContainsFocus)
            {
                // 設定が属するカテゴリが見えるようにする。
                _categoryTree.SelectedNode = setting.Categories.Count > 0
                    ? _categoryNodes[setting.Categories[0]]
                    : _categoryTree.Nodes.FirstOrDefault();
            }
        }

        /// <summary>カテゴリの名称を返します。設定が複数のカテゴリに属していれば、何番目かも加えます。</summary>
        private string GetCategoryChoiceText(CategoryDraft category)
        {
            var setting = SelectedItem as SettingDraft;
            int index = setting == null || setting.Categories.Count < 2 ? -1 : setting.Categories.IndexOf(category);
            return index < 0 ? category.Name : string.Format("{0}（{1}番目）", category.Name, index + 1);
        }

        /// <summary>種類に合わない入力欄を隠します。</summary>
        private void UpdateInputStates(SettingDraft setting)
        {
            _settingPanel.SuspendLayout();
            foreach (Control control in new Control[]
            {
                _minimumLabel, _minimumTextBox, _maximumLabel, _maximumTextBox,
                _stepLabel, _stepTextBox, _decimalPlacesLabel, _decimalPlacesTextBox
            })
            {
                control.Visible = setting.Type == SettingType.Number;
            }
            _maxLengthLabel.Visible = _maxLengthTextBox.Visible = setting.Type == SettingType.Text;
            _optionsLabel.Visible = _optionsTextBox.Visible = setting.Type == SettingType.Choice;
            _fixedValueLabel.Visible = _fixedValueTextBox.Visible = setting.Type == SettingType.Fixed;
            // 行を書くかどうかだけの設定に、未入力と、値とは別のチェックはない。
            _requiredCheckBox.Visible = _settingCheckedCheckBox.Visible = setting.Type != SettingType.Fixed;
            _initialValueTextBox.Enabled = setting.HasInitialValue;
            _settingPanel.ResumeLayout();
        }

        private void UpdateButtons()
        {
            LargeTreeNode node = _treeView.SelectedNode;
            _removeButton.Enabled = node != null;
            _moveUpButton.Enabled = node != null && IsSameKind(node, node.PrevNode);
            _moveDownButton.Enabled = node != null && IsSameKind(node, node.NextNode);
        }

        private static bool IsSameKind(LargeTreeNode node, LargeTreeNode other)
        {
            return other != null && node.Tag.GetType() == other.Tag.GetType();
        }

        /// <summary>一覧を作り直し、指定した項目を選びます。折りたたみの状態は残します。</summary>
        /// <param name="selected">選ぶ項目。</param>
        /// <param name="selectedCategory">
        /// 複数のカテゴリに並ぶ設定の、どれを選ぶか。指定したカテゴリになければ、最初に並ぶものを選びます。
        /// </param>
        /// <param name="categoriesChanged">
        /// カテゴリの追加、削除、並べ替えなどをしたかどうか。設定が属するカテゴリを変えただけなら、操作している一覧を作り直さないように false にします。
        /// </param>
        private void RebuildTree(object selected, CategoryDraft selectedCategory = null, bool categoriesChanged = true)
        {
            var collapsed = new HashSet<object>(_treeView.GetAllNodes()
                .Where(n => n.Nodes.Count > 0 && !n.IsExpanded).Select(n => n.Tag));
            if (categoriesChanged)
            {
                _categoryNodes = null;
            }
            _treeView.BeginUpdate();
            _treeView.Clear();
            AddNodes();
            LargeTreeNode selectedNode = null;
            foreach (LargeTreeNode node in _treeView.GetAllNodes())
            {
                node.IsExpanded = !collapsed.Contains(node.Tag);
                if (node.Tag == selected && (selectedNode == null
                    || (node.Parent != null && node.Parent.Tag == selectedCategory)))
                {
                    selectedNode = node;
                }
            }
            _treeView.EndUpdate();
            _treeView.SelectedNode = selectedNode;
            if (selectedNode == null)
            {
                ShowSelectedItem();
            }
        }

        // メインの画面と同じく、カテゴリには属する設定、下位のカテゴリの順に並べ、カテゴリのない設定は最後に並べる。
        // 複数のカテゴリに属する設定は、そのすべてに並べる。
        private void AddNodes()
        {
            ILookup<CategoryDraft, CategoryDraft> categories = _draft.Categories.ToLookup(c => c.Parent);
            ILookup<CategoryDraft, SettingDraft> settings = _draft.Settings
                .SelectMany(s => s.Categories, (s, c) => new { Setting = s, Category = c })
                .ToLookup(r => r.Category, r => r.Setting);
            // 階層の数に上限がないため、再帰呼び出しは使わない。
            var remaining = new Queue<LargeTreeNode>(categories[null].Select(c => _treeView.Add(c)));
            while (remaining.Count > 0)
            {
                LargeTreeNode node = remaining.Dequeue();
                var category = (CategoryDraft)node.Tag;
                foreach (SettingDraft setting in settings[category])
                {
                    node.Add(setting);
                }
                foreach (CategoryDraft child in categories[category])
                {
                    remaining.Enqueue(node.Add(child));
                }
            }
            foreach (SettingDraft setting in _draft.Settings.Where(s => s.Categories.Count == 0))
            {
                _treeView.Add(setting);
            }
        }

        private static string GetNodeText(object item)
        {
            var category = item as CategoryDraft;
            if (category != null)
            {
                return "【" + category.Name + "】";
            }
            var setting = (SettingDraft)item;
            // 同じキーの設定を見分けられるように、固定値も表示する。
            string key = setting.Type == SettingType.Fixed ? setting.CurrentKey : setting.Key;
            return string.IsNullOrWhiteSpace(setting.Label) || setting.Label.Trim() == key.Trim()
                ? key
                : string.Format("{0}（{1}）", setting.Label.Trim(), key);
        }

        private void SelectItem(object item)
        {
            _treeView.SelectedNode = _treeView.GetAllNodes().First(n => n.Tag == item);
        }

        private void OnAddCategoryButtonClick(object sender, EventArgs e)
        {
            CategoryDraft category = _draft.AddCategory(SelectedItem as CategoryDraft ?? SelectedCategory);
            ShowAddedItem(category, _categoryNameTextBox);
        }

        private void OnAddSettingButtonClick(object sender, EventArgs e)
        {
            SettingDraft setting = _draft.AddSetting(
                SelectedItem as CategoryDraft ?? SelectedCategory, SelectedItem as SettingDraft);
            ShowAddedItem(setting, _keyTextBox);
        }

        private void ShowAddedItem(object item, TextBox nameTextBox)
        {
            _isModified = true;
            RebuildTree(item);
            // すぐに名前を入力できるようにする。
            nameTextBox.Select();
            nameTextBox.SelectAll();
        }

        private void OnRemoveButtonClick(object sender, EventArgs e)
        {
            LargeTreeNode node = _treeView.SelectedNode;
            if (node == null)
            {
                return;
            }
            LargeTreeNode next = node.NextNode ?? node.PrevNode ?? node.Parent;
            object nextItem = next == null ? null : next.Tag;
            CategoryDraft nextCategory = SelectedCategory;
            var category = node.Tag as CategoryDraft;
            if (category != null)
            {
                _draft.Remove(category);
            }
            else
            {
                _draft.Remove((SettingDraft)node.Tag);
            }
            _isModified = true;
            // 削除したカテゴリしかなくても、その中にあった項目が残っていれば選ぶ。
            RebuildTree(
                nextItem ?? _draft.Categories.FirstOrDefault() ?? (object)_draft.Settings.FirstOrDefault(), nextCategory);
        }

        private void OnMoveUpButtonClick(object sender, EventArgs e)
        {
            MoveSelectedItem(false);
        }

        private void OnMoveDownButtonClick(object sender, EventArgs e)
        {
            MoveSelectedItem(true);
        }

        private void MoveSelectedItem(bool forward)
        {
            object item = SelectedItem;
            var category = item as CategoryDraft;
            var setting = item as SettingDraft;
            CategoryDraft parent = SelectedCategory;
            if ((category != null && _draft.Move(category, forward))
                || (setting != null && _draft.Move(setting, parent, forward)))
            {
                _isModified = true;
                RebuildTree(item, parent);
            }
        }

        private void OnAssignCategoriesButtonClick(object sender, EventArgs e)
        {
            AssignCategories();
        }

        private void OnImportCategoriesButtonClick(object sender, EventArgs e)
        {
            ImportCategories();
        }

        private void OnSaveButtonClick(object sender, EventArgs e)
        {
            if (SaveDefinitions())
            {
                DialogResult = DialogResult.OK;
                Close();
            }
        }
    }
}
