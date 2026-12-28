using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Controls;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;

namespace ConfigCraft
{
    /// <summary>
    /// 設定定義ファイル（settings.json）を編集する画面です。
    /// 保存すると画面を閉じ、<see cref="SavedRuleSet"/> で保存した定義を取得できます。
    /// </summary>
    public partial class SettingsEditorForm : Form
    {
        // 取り除く依存関係を1度に表示する数。多すぎるとメッセージが画面に収まらない。
        private const int MaxShownDependencies = 10;

        // 「種類」に並べる名前。SettingType の順序に合わせる。
        internal static readonly string[] TypeNames =
        {
            "flag（0 か 1）", "number（数字）", "text（文字）", "choice（選択）", "fixed（固定値）"
        };

        private readonly string _folder;
        private readonly SettingDefinitions _original;
        private readonly DefinitionDraft _draft;
        private readonly IFileDialogs _dialogs;

        // 「カテゴリ」の選択肢。カテゴリの名称か階層が変わったら null にして作り直す。
        private CategoryChoice[] _categoryChoices;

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
            _original = definitions;
            _draft = new DefinitionDraft(definitions);
            _dialogs = dialogs;
            InitializeComponent();
            _typeComboBox.Items.AddRange(TypeNames);
            _treeView.TextSelector = n => GetNodeText(n.Tag);
            _treeView.AfterSelect += (sender, e) => ShowSelectedItem();
            BindInputs();
            RebuildTree(_draft.Categories.FirstOrDefault(c => c.Parent == null) ?? (object)_draft.Settings.FirstOrDefault());
            // 一覧から操作を始められるようにする。
            ActiveControl = _treeView;
        }

        /// <summary>保存した定義と依存関係。保存していなければ null。</summary>
        public DependencyRuleSet SavedRuleSet { get; private set; }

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

        /// <summary>
        /// 保存します。誤りがあれば理由を表示し、その項目を選びます。
        /// 削除した設定を使う依存関係があれば、取り除いてよいかを先に尋ねます。
        /// </summary>
        /// <returns>保存できれば true。</returns>
        public bool SaveDefinitions()
        {
            try
            {
                DefinitionUpdate update = DefinitionFiles.PrepareUpdate(
                    _folder, _original, _draft.CreateDefinitions(), _draft.KeyChanges);
                if (!ConfirmRemovingDependencies(update.RemovedDependencies))
                {
                    return false;
                }
                update.Save();
                SavedRuleSet = update.RuleSet;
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
                RebuildTree(SelectedItem);
            }
            _dialogs.ShowInformation(this, count > 0
                ? string.Format("{0} 件の設定をカテゴリに振り分けました。", count)
                : "カテゴリのない設定に、正規表現と一致するものはありませんでした。");
        }

        /// <summary>未保存の変更があれば、閉じる前に保存するかどうかを尋ねます。</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel || !_isModified)
            {
                return;
            }
            switch (_dialogs.ConfirmSave(this, DefinitionFiles.SettingsFileName))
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

        private bool ConfirmRemovingDependencies(ICollection<string> removed)
        {
            if (removed.Count == 0)
            {
                return true;
            }
            string message = string.Format(
                "削除した設定を使っているため、「{0}」から次の依存関係を取り除きます。よろしいですか？{1}{1}{2}",
                DefinitionFiles.DependenciesFileName,
                Environment.NewLine,
                string.Join(Environment.NewLine, removed.Take(MaxShownDependencies)));
            if (removed.Count > MaxShownDependencies)
            {
                message += Environment.NewLine + string.Format("ほか {0} 件", removed.Count - MaxShownDependencies);
            }
            return _dialogs.Confirm(this, message);
        }

        private void BindInputs()
        {
            _categoryNameTextBox.TextChanged += (sender, e) =>
                EditItem<CategoryDraft>(c =>
                {
                    c.Name = _categoryNameTextBox.Text;
                    _categoryChoices = null;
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
            _categoryComboBox.SelectedIndexChanged += (sender, e) => EditItem<SettingDraft>(s =>
            {
                s.Category = ((CategoryChoice)_categoryComboBox.SelectedItem).Category;
                RebuildTree(s);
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
            bool isOutdated = _categoryChoices == null;
            _categoryChoices = _categoryChoices ?? CategoryChoice.CreateAll(_draft.Categories);
            CategoryChoice choice = _categoryChoices.First(c => c.Category == setting.Category);
            if (isOutdated)
            {
                _categoryComboBox.SetChoices(_categoryChoices, choice);
            }
            else
            {
                _categoryComboBox.SelectChoice(choice);
            }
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
        private void RebuildTree(object selected)
        {
            var collapsed = new HashSet<object>(_treeView.GetAllNodes()
                .Where(n => n.Nodes.Count > 0 && !n.IsExpanded).Select(n => n.Tag));
            // カテゴリの追加、削除、並べ替えの後にも呼び出される。
            _categoryChoices = null;
            _treeView.BeginUpdate();
            _treeView.Clear();
            AddNodes();
            LargeTreeNode selectedNode = null;
            foreach (LargeTreeNode node in _treeView.GetAllNodes())
            {
                node.IsExpanded = !collapsed.Contains(node.Tag);
                selectedNode = node.Tag == selected ? node : selectedNode;
            }
            _treeView.EndUpdate();
            _treeView.SelectedNode = selectedNode;
            if (selectedNode == null)
            {
                ShowSelectedItem();
            }
        }

        // メインの画面と同じく、カテゴリには属する設定、下位のカテゴリの順に並べ、カテゴリのない設定は最後に並べる。
        private void AddNodes()
        {
            ILookup<CategoryDraft, CategoryDraft> categories = _draft.Categories.ToLookup(c => c.Parent);
            ILookup<CategoryDraft, SettingDraft> settings = _draft.Settings.ToLookup(s => s.Category);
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
            foreach (SettingDraft setting in settings[null])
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
            var setting = SelectedItem as SettingDraft;
            CategoryDraft category = _draft.AddCategory(
                setting == null ? SelectedItem as CategoryDraft : setting.Category);
            ShowAddedItem(category, _categoryNameTextBox);
        }

        private void OnAddSettingButtonClick(object sender, EventArgs e)
        {
            var previous = SelectedItem as SettingDraft;
            SettingDraft setting = _draft.AddSetting(
                previous == null ? SelectedItem as CategoryDraft : previous.Category, previous);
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
            RebuildTree(nextItem ?? _draft.Categories.FirstOrDefault() ?? (object)_draft.Settings.FirstOrDefault());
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
            if ((category != null && _draft.Move(category, forward))
                || (setting != null && _draft.Move(setting, forward)))
            {
                _isModified = true;
                RebuildTree(item);
            }
        }

        private void OnAssignCategoriesButtonClick(object sender, EventArgs e)
        {
            AssignCategories();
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
