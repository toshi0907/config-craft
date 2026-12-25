using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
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
        private static readonly string[] TypeNames =
        {
            "flag（0 か 1）", "number（数字）", "text（文字）", "choice（選択）"
        };

        private readonly string _folder;
        private readonly SettingDefinitions _original;
        private readonly DefinitionDraft _draft;
        private readonly IFileDialogs _dialogs;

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
                EditItem<CategoryDraft>(c => c.Name = _categoryNameTextBox.Text);
            _checkedCheckBox.CheckedChanged += (sender, e) =>
                EditItem<CategoryDraft>(c => c.IsCheckedInitially = _checkedCheckBox.Checked);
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
            _requiredCheckBox.CheckedChanged += (sender, e) =>
                EditItem<SettingDraft>(s => s.IsRequired = _requiredCheckBox.Checked);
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
            _treeView.SelectedNode.Text = GetNodeText(item);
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
            ShowChoices(_parentComboBox, _draft.GetPossibleParents(category), category.Parent);
        }

        private void ShowSetting(SettingDraft setting)
        {
            _keyTextBox.Text = setting.Key;
            _typeComboBox.SelectedIndex = (int)setting.Type;
            ShowChoices(_categoryComboBox, _draft.Categories, setting.Category);
            _labelTextBox.Text = setting.Label;
            // 「\n」だけの改行は、そのままでは改行して表示されない。
            _descriptionTextBox.Text = setting.Description.Replace("\r\n", "\n").Replace("\n", "\r\n");
            _requiredCheckBox.Checked = setting.IsRequired;
            _initialValueCheckBox.Checked = setting.HasInitialValue;
            _initialValueTextBox.Text = setting.InitialValue;
            _minimumTextBox.Text = setting.Minimum;
            _maximumTextBox.Text = setting.Maximum;
            _stepTextBox.Text = setting.Step;
            _decimalPlacesTextBox.Text = setting.DecimalPlaces;
            _maxLengthTextBox.Text = setting.MaxLength;
            _optionsTextBox.Text = setting.Options;
            UpdateInputStates(setting);
        }

        private static void ShowChoices(
            ComboBox comboBox, IEnumerable<CategoryDraft> categories, CategoryDraft selected)
        {
            CategoryChoice[] choices = new CategoryDraft[] { null }.Concat(categories)
                .Select(c => new CategoryChoice(c)).ToArray();
            comboBox.BeginUpdate();
            comboBox.Items.Clear();
            comboBox.Items.AddRange(choices);
            comboBox.SelectedItem = choices.First(c => c.Category == selected);
            comboBox.EndUpdate();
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
            _initialValueTextBox.Enabled = setting.HasInitialValue;
            _settingPanel.ResumeLayout();
        }

        private void UpdateButtons()
        {
            TreeNode node = _treeView.SelectedNode;
            _removeButton.Enabled = node != null;
            _moveUpButton.Enabled = node != null && IsSameKind(node, node.PrevNode);
            _moveDownButton.Enabled = node != null && IsSameKind(node, node.NextNode);
        }

        private static bool IsSameKind(TreeNode node, TreeNode other)
        {
            return other != null && node.Tag.GetType() == other.Tag.GetType();
        }

        /// <summary>一覧を作り直し、指定した項目を選びます。折りたたみの状態は残します。</summary>
        private void RebuildTree(object selected)
        {
            var collapsed = new HashSet<object>(GetNodes(_treeView.Nodes)
                .Where(n => n.Nodes.Count > 0 && !n.IsExpanded).Select(n => n.Tag));
            _treeView.BeginUpdate();
            // 途中の選択の変化では、入力欄を表示し直さない。
            _treeView.AfterSelect -= OnTreeViewAfterSelect;
            _treeView.Nodes.Clear();
            AddNodes(_treeView.Nodes, null);
            _treeView.ExpandAll();
            foreach (TreeNode node in GetNodes(_treeView.Nodes).Where(n => collapsed.Contains(n.Tag)).ToList())
            {
                node.Collapse(true);
            }
            _treeView.SelectedNode = GetNodes(_treeView.Nodes).FirstOrDefault(n => n.Tag == selected);
            _treeView.AfterSelect += OnTreeViewAfterSelect;
            _treeView.EndUpdate();
            if (_treeView.SelectedNode != null)
            {
                _treeView.SelectedNode.EnsureVisible();
            }
            ShowSelectedItem();
        }

        // メインの画面と同じく、カテゴリには属する設定、下位のカテゴリの順に並べ、カテゴリのない設定は最後に並べる。
        private void AddNodes(TreeNodeCollection nodes, CategoryDraft parent)
        {
            if (parent != null)
            {
                AddSettingNodes(nodes, parent);
            }
            foreach (CategoryDraft category in _draft.Categories.Where(c => c.Parent == parent))
            {
                AddNodes(nodes.Add(GetNodeText(category)).Nodes, category);
                nodes[nodes.Count - 1].Tag = category;
            }
            if (parent == null)
            {
                AddSettingNodes(nodes, null);
            }
        }

        private void AddSettingNodes(TreeNodeCollection nodes, CategoryDraft category)
        {
            foreach (SettingDraft setting in _draft.Settings.Where(s => s.Category == category))
            {
                nodes.Add(GetNodeText(setting)).Tag = setting;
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
            return string.IsNullOrWhiteSpace(setting.Label) || setting.Label.Trim() == setting.Key.Trim()
                ? setting.Key
                : string.Format("{0}（{1}）", setting.Label.Trim(), setting.Key);
        }

        private static IEnumerable<TreeNode> GetNodes(TreeNodeCollection nodes)
        {
            return nodes.Cast<TreeNode>().SelectMany(n => new[] { n }.Concat(GetNodes(n.Nodes)));
        }

        private void SelectItem(object item)
        {
            _treeView.SelectedNode = GetNodes(_treeView.Nodes).First(n => n.Tag == item);
        }

        private void OnTreeViewAfterSelect(object sender, TreeViewEventArgs e)
        {
            ShowSelectedItem();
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
            TreeNode node = _treeView.SelectedNode;
            if (node == null)
            {
                return;
            }
            TreeNode next = node.NextNode ?? node.PrevNode ?? node.Parent;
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

        private void OnSaveButtonClick(object sender, EventArgs e)
        {
            if (SaveDefinitions())
            {
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        /// <summary>カテゴリを選ぶ入力欄の項目。</summary>
        private sealed class CategoryChoice
        {
            private readonly string _text;

            public CategoryChoice(CategoryDraft category)
            {
                Category = category;
                // 同じような名称でも区別できるように、上位のカテゴリから並べる。
                _text = category == null
                    ? "（なし）"
                    : string.Join(" > ", DefinitionDraft.GetSelfAndAncestors(category).Reverse().Select(c => c.Name));
            }

            public CategoryDraft Category { get; private set; }

            public override string ToString()
            {
                return _text;
            }
        }
    }
}
