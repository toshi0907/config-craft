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
    /// 依存関係ファイル（dependencies.json）を編集する画面です。
    /// 保存すると画面を閉じ、<see cref="SavedRuleSet"/> で保存した依存関係を取得できます。
    /// </summary>
    public partial class DependencyEditorForm : Form
    {
        // 「いつ変えるか」に並べる名前。All、Any の順に並べる。
        private static readonly string[] CombinationNames =
        {
            "すべての条件を満たす間", "いずれかの条件を満たす間"
        };

        // 「種類」に並べる名前。ConditionKind の順序に合わせる。
        private static readonly string[] KindNames =
        {
            "設定の値を比べる", "中の条件をすべて満たす", "中の条件のいずれかを満たす", "設定ファイルに書くかどうかを調べる"
        };

        // 条件の「状態」に並べる名前。書く、書かないの順に並べる。
        private static readonly string[] CheckedNames = { "書く", "書かない" };

        // 「チェックを1度だけ変える」に並べる名前。付ける、外すの順に並べる。
        private static readonly string[] AssignedCheckedNames = { "付ける", "外す" };

        // 「比べ方」に並べる名前。ComparisonOperator の順序に合わせる。
        private static readonly string[] ComparisonNames =
        {
            "一致する", "一致しない", "以上（number のみ）", "以下（number のみ）"
        };

        // 一覧で比べ方を表す記号。ComparisonOperator の順序に合わせる。
        private static readonly string[] ComparisonSymbols = { "＝", "≠", "≧", "≦" };

        private readonly string _folder;
        private readonly DependencyDraft _draft;
        private readonly IFileDialogs _dialogs;

        // 「対象」と条件の「設定」の選択肢と、キーごとの選択肢。
        private readonly SettingChoice[] _settingChoices;
        private readonly Dictionary<string, SettingChoice> _settingChoicesByKey;

        // 選んだ項目の内容を入力欄に表示している間は true。
        private bool _showingItem;

        // 保存していない変更があれば true。
        private bool _isModified;

        /// <param name="folder">定義ファイルを置いたフォルダー。</param>
        /// <param name="draft">フォルダーから読み込んだ、編集する依存関係。</param>
        /// <param name="dialogs">確認やエラーの表示。</param>
        public DependencyEditorForm(string folder, DependencyDraft draft, IFileDialogs dialogs)
        {
            if (folder == null)
            {
                throw new ArgumentNullException("folder");
            }
            if (draft == null)
            {
                throw new ArgumentNullException("draft");
            }
            if (dialogs == null)
            {
                throw new ArgumentNullException("dialogs");
            }
            _folder = folder;
            _draft = draft;
            _dialogs = dialogs;
            InitializeComponent();
            _settingChoices = SettingChoice.CreateAll(_draft.Definitions);
            _settingChoicesByKey = _settingChoices.ToDictionary(c => c.Key);
            _targetComboBox.SetChoices(_settingChoices, null);
            _sourceComboBox.SetChoices(_settingChoices, null);
            _combinationComboBox.Items.AddRange(CombinationNames);
            _kindComboBox.Items.AddRange(KindNames);
            _comparisonComboBox.Items.AddRange(ComparisonNames);
            _checkedComboBox.Items.AddRange(CheckedNames);
            _assignedCheckedComboBox.Items.AddRange(AssignedCheckedNames);
            _treeView.TextSelector = GetNodeText;
            _treeView.AfterSelect += (sender, e) => ShowSelectedItem();
            BindInputs();
            RebuildTree(_draft.Rules.FirstOrDefault());
            // 一覧から操作を始められるようにする。
            ActiveControl = _treeView;
        }

        /// <summary>保存した依存関係と、その前提の定義。保存していなければ null。</summary>
        public DependencyRuleSet SavedRuleSet { get; private set; }

        /// <summary>保存します。誤りがあれば理由を表示し、その項目を選びます。</summary>
        /// <returns>保存できれば true。</returns>
        public bool SaveDependencies()
        {
            try
            {
                SavedRuleSet = DefinitionFiles.SaveDependencies(_folder, _draft);
            }
            catch (DefinitionDraftException ex)
            {
                _treeView.SelectedNode = _treeView.GetAllNodes().First(n => n.Tag == ex.Item);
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
            switch (_dialogs.ConfirmSave(this, DefinitionFiles.DependenciesFileName))
            {
                case DialogResult.Yes:
                    e.Cancel = !SaveDependencies();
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

        /// <summary>選んでいる依存関係か、選んでいる条件が属する依存関係。</summary>
        private DependencyRuleDraft SelectedRule
        {
            get
            {
                LargeTreeNode node = _treeView.SelectedNode;
                while (node != null && node.Parent != null)
                {
                    node = node.Parent;
                }
                return node == null ? null : (DependencyRuleDraft)node.Tag;
            }
        }

        private void BindInputs()
        {
            _targetComboBox.SelectedIndexChanged += (sender, e) => EditItem<DependencyRuleDraft>(r =>
            {
                r.TargetKey = GetSelectedKey(_targetComboBox);
                UpdateRuleInputs(r);
            });
            _combinationComboBox.SelectedIndexChanged += (sender, e) => EditItem<DependencyRuleDraft>(r =>
                r.Condition.Kind = _combinationComboBox.SelectedIndex == 0 ? ConditionKind.All : ConditionKind.Any);
            _disablesCheckBox.CheckedChanged += (sender, e) =>
                EditItem<DependencyRuleDraft>(r => r.Disables = _disablesCheckBox.Checked);
            _requiresCheckBox.CheckedChanged += (sender, e) =>
                EditItem<DependencyRuleDraft>(r => r.Requires = _requiresCheckBox.Checked);
            _optionsCheckBox.CheckedChanged += (sender, e) => EditItem<DependencyRuleDraft>(r =>
            {
                r.HasOptions = _optionsCheckBox.Checked;
                var target = FindDefinition(r.TargetKey) as ChoiceDefinition;
                if (r.HasOptions && r.Options.Length == 0 && target != null)
                {
                    // 元の選択肢から、使わないものを消すだけで済むようにする。
                    r.Options = SettingDraft.JoinOptions(target.Options);
                }
                UpdateRuleInputs(r);
            });
            _optionsTextBox.TextChanged += (sender, e) =>
                EditItem<DependencyRuleDraft>(r => r.Options = _optionsTextBox.Text);
            _minimumTextBox.TextChanged += (sender, e) =>
                EditItem<DependencyRuleDraft>(r => r.Minimum = _minimumTextBox.Text);
            _maximumTextBox.TextChanged += (sender, e) =>
                EditItem<DependencyRuleDraft>(r => r.Maximum = _maximumTextBox.Text);
            _assignedValueCheckBox.CheckedChanged += (sender, e) => EditItem<DependencyRuleDraft>(r =>
            {
                r.HasAssignedValue = _assignedValueCheckBox.Checked;
                UpdateRuleInputs(r);
            });
            _assignedValueComboBox.TextChanged += (sender, e) =>
                EditItem<DependencyRuleDraft>(r => r.AssignedValue = _assignedValueComboBox.Text);
            _assignedCheckedCheckBox.CheckedChanged += (sender, e) => EditItem<DependencyRuleDraft>(r =>
            {
                r.HasAssignedChecked = _assignedCheckedCheckBox.Checked;
                UpdateRuleInputs(r);
            });
            _assignedCheckedComboBox.SelectedIndexChanged += (sender, e) =>
                EditItem<DependencyRuleDraft>(r => r.AssignedChecked = _assignedCheckedComboBox.SelectedIndex == 0);

            _kindComboBox.SelectedIndexChanged += (sender, e) => EditItem<ConditionDraft>(c =>
            {
                c.Kind = (ConditionKind)_kindComboBox.SelectedIndex;
                RebuildTree(c);
            });
            _sourceComboBox.SelectedIndexChanged += (sender, e) => EditItem<ConditionDraft>(c =>
            {
                c.Key = GetSelectedKey(_sourceComboBox);
                UpdateConditionInputs(c);
            });
            _comparisonComboBox.SelectedIndexChanged += (sender, e) => EditItem<ConditionDraft>(c =>
                c.Comparison = (ComparisonOperator)_comparisonComboBox.SelectedIndex);
            _valueComboBox.TextChanged += (sender, e) =>
                EditItem<ConditionDraft>(c => c.Value = _valueComboBox.Text);
            _checkedComboBox.SelectedIndexChanged += (sender, e) =>
                EditItem<ConditionDraft>(c => c.IsChecked = _checkedComboBox.SelectedIndex == 0);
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
            var rule = SelectedItem as DependencyRuleDraft;
            var condition = SelectedItem as ConditionDraft;
            _rulePanel.Visible = rule != null;
            _conditionPanel.Visible = condition != null;
            if (rule != null)
            {
                UpdateRuleInputs(rule);
            }
            if (condition != null)
            {
                UpdateConditionInputs(condition);
            }
            UpdateButtons();
        }

        /// <summary>依存関係の内容を入力欄に表示し、対象の種類に合わない入力欄を隠します。</summary>
        private void UpdateRuleInputs(DependencyRuleDraft rule)
        {
            SettingDefinition target = FindDefinition(rule.TargetKey);
            ShowItem(_rulePanel, () =>
            {
                SelectKey(_targetComboBox, rule.TargetKey);
                _combinationComboBox.SelectedIndex = rule.Condition.Kind == ConditionKind.All ? 0 : 1;
                _disablesCheckBox.Checked = rule.Disables;
                _requiresCheckBox.Checked = rule.Requires;
                _optionsCheckBox.Checked = rule.HasOptions;
                _optionsTextBox.Text = rule.Options;
                _minimumTextBox.Text = rule.Minimum;
                _maximumTextBox.Text = rule.Maximum;
                _assignedValueCheckBox.Checked = rule.HasAssignedValue;
                ShowValue(_assignedValueComboBox, target, rule.AssignedValue);
                _assignedCheckedCheckBox.Checked = rule.HasAssignedChecked;
                _assignedCheckedComboBox.SelectedIndex = rule.AssignedChecked ? 0 : 1;

                // 行を書くかどうかだけの設定に、未入力と、値とは別のチェックはない。
                _assignedCheckedCheckBox.Visible = _assignedCheckedComboBox.Visible = !(target is FixedDefinition);
                _requiresCheckBox.Visible = !(target is FixedDefinition);
                _optionsCheckBox.Visible = _optionsTextBox.Visible = target is ChoiceDefinition;
                _minimumLabel.Visible = _minimumTextBox.Visible = target is NumberDefinition;
                _maximumLabel.Visible = _maximumTextBox.Visible = target is NumberDefinition;
                _optionsTextBox.Enabled = rule.HasOptions;
                _assignedValueComboBox.Enabled = rule.HasAssignedValue;
                _assignedCheckedComboBox.Enabled = rule.HasAssignedChecked;
            });
        }

        /// <summary>条件の内容を入力欄に表示し、種類に合わない入力欄を隠します。</summary>
        private void UpdateConditionInputs(ConditionDraft condition)
        {
            ShowItem(_conditionPanel, () =>
            {
                _kindComboBox.SelectedIndex = (int)condition.Kind;
                SelectKey(_sourceComboBox, condition.Key);
                _comparisonComboBox.SelectedIndex = (int)condition.Comparison;
                ShowValue(_valueComboBox, FindDefinition(condition.Key), condition.Value);
                _checkedComboBox.SelectedIndex = condition.IsChecked ? 0 : 1;
                _sourceLabel.Visible = _sourceComboBox.Visible = !condition.IsGroup;
                _checkedLabel.Visible = _checkedComboBox.Visible = condition.Kind == ConditionKind.Checked;
                foreach (Control control in new Control[]
                {
                    _comparisonLabel, _comparisonComboBox, _valueLabel, _valueComboBox
                })
                {
                    control.Visible = condition.Kind == ConditionKind.Comparison;
                }
            });
        }

        private void ShowItem(Control panel, Action show)
        {
            _showingItem = true;
            panel.SuspendLayout();
            try
            {
                show();
            }
            finally
            {
                panel.ResumeLayout();
                _showingItem = false;
            }
        }

        /// <summary>値の入力欄に、設定の種類で決まる値の候補と、今の値を表示します。</summary>
        private static void ShowValue(ComboBox comboBox, SettingDefinition definition, string value)
        {
            var choice = definition as ChoiceDefinition;
            IEnumerable<string> candidates = choice != null ? choice.Options
                : definition is FlagDefinition || definition is FixedDefinition
                    ? new[] { FlagDefinition.Off, FlagDefinition.On }
                    : Enumerable.Empty<string>();
            comboBox.Items.Clear();
            comboBox.Items.AddRange(candidates.ToArray<object>());
            comboBox.Text = value;
        }

        private void SelectKey(LargeComboBox comboBox, string key)
        {
            SettingChoice choice = null;
            if (key != null)
            {
                _settingChoicesByKey.TryGetValue(key, out choice);
            }
            comboBox.SelectChoice(choice);
        }

        private static string GetSelectedKey(ComboBox comboBox)
        {
            var choice = (SettingChoice)comboBox.SelectedItem;
            return choice == null ? null : choice.Key;
        }

        private SettingDefinition FindDefinition(string key)
        {
            return key == null ? null : _draft.Definitions.Find(key);
        }

        private void UpdateButtons()
        {
            LargeTreeNode node = _treeView.SelectedNode;
            _addConditionButton.Enabled = node != null;
            _removeButton.Enabled = node != null;
            _moveUpButton.Enabled = node != null && node.PrevNode != null;
            _moveDownButton.Enabled = node != null && node.NextNode != null;
        }

        /// <summary>一覧を作り直し、指定した項目を選びます。折りたたみの状態は残します。</summary>
        private void RebuildTree(object selected)
        {
            var collapsed = new HashSet<object>(_treeView.GetAllNodes()
                .Where(n => n.Nodes.Count > 0 && !n.IsExpanded).Select(n => n.Tag));
            _treeView.BeginUpdate();
            _treeView.Clear();
            foreach (DependencyRuleDraft rule in _draft.Rules)
            {
                AddConditionNodes(_treeView.Add(rule), rule.Condition);
            }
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

        private static void AddConditionNodes(LargeTreeNode parentNode, ConditionDraft parent)
        {
            foreach (ConditionDraft condition in parent.Children)
            {
                LargeTreeNode node = parentNode.Add(condition);
                if (condition.IsGroup)
                {
                    AddConditionNodes(node, condition);
                }
            }
        }

        private string GetNodeText(LargeTreeNode node)
        {
            var rule = node.Tag as DependencyRuleDraft;
            if (rule != null)
            {
                // エラーの表示の「1番目の依存関係」などと見比べられるように、番号を付ける。
                return string.Format(
                    "{0}. {1}：{2}",
                    node.Index + 1,
                    GetSettingName(rule.TargetKey),
                    string.Join("、", GetEffectNames(rule).DefaultIfEmpty("（未指定）")));
            }
            var condition = (ConditionDraft)node.Tag;
            if (condition.IsGroup)
            {
                return condition.Kind == ConditionKind.All ? "【すべて満たす】" : "【いずれかを満たす】";
            }
            if (condition.Kind == ConditionKind.Checked)
            {
                return GetSettingName(condition.Key) + (condition.IsChecked ? " を書く" : " を書かない");
            }
            return string.Format(
                "{0} {1} {2}",
                GetSettingName(condition.Key),
                ComparisonSymbols[(int)condition.Comparison],
                condition.Value.Trim().Length == 0 ? "（空）" : condition.Value.Trim());
        }

        private string GetSettingName(string key)
        {
            SettingDefinition definition = FindDefinition(key);
            return definition == null ? "（設定を選んでください）" : MainForm.GetDisplayName(definition);
        }

        /// <summary>保存する効果の名前を返します。対象の種類に合わない効果は含めません。</summary>
        private IEnumerable<string> GetEffectNames(DependencyRuleDraft rule)
        {
            SettingDefinition target = FindDefinition(rule.TargetKey);
            if (rule.Disables)
            {
                yield return "無効";
            }
            if (rule.Requires && !(target is FixedDefinition))
            {
                yield return "必須";
            }
            if (rule.HasOptions && target is ChoiceDefinition)
            {
                yield return "選択肢";
            }
            if (target is NumberDefinition && (rule.Minimum.Trim().Length > 0 || rule.Maximum.Trim().Length > 0))
            {
                yield return "範囲";
            }
            if (rule.HasAssignedValue)
            {
                yield return "値";
            }
            if (rule.HasAssignedChecked && !(target is FixedDefinition))
            {
                yield return "チェック";
            }
        }

        private void OnAddRuleButtonClick(object sender, EventArgs e)
        {
            ShowChangedItem(_draft.AddRule(SelectedRule));
            _targetComboBox.Select();
        }

        private void OnAddConditionButtonClick(object sender, EventArgs e)
        {
            var condition = SelectedItem as ConditionDraft;
            if (condition != null && !condition.IsGroup)
            {
                ShowChangedItem(_draft.AddCondition(condition.Parent, condition));
            }
            else if (SelectedRule != null)
            {
                ShowChangedItem(_draft.AddCondition(condition ?? SelectedRule.Condition, null));
            }
            _sourceComboBox.Select();
        }

        private void OnRemoveButtonClick(object sender, EventArgs e)
        {
            LargeTreeNode node = _treeView.SelectedNode;
            if (node == null)
            {
                return;
            }
            LargeTreeNode next = node.NextNode ?? node.PrevNode ?? node.Parent;
            var condition = node.Tag as ConditionDraft;
            if (condition != null)
            {
                _draft.Remove(condition);
            }
            else
            {
                _draft.Remove((DependencyRuleDraft)node.Tag);
            }
            ShowChangedItem(next == null ? null : next.Tag);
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
            var rule = item as DependencyRuleDraft;
            var condition = item as ConditionDraft;
            if ((rule != null && _draft.Move(rule, forward))
                || (condition != null && _draft.Move(condition, forward)))
            {
                ShowChangedItem(item);
            }
        }

        /// <summary>項目の追加、削除、並べ替えの後で、一覧を作り直して項目を選びます。</summary>
        private void ShowChangedItem(object item)
        {
            _isModified = true;
            RebuildTree(item);
        }

        private void OnSaveButtonClick(object sender, EventArgs e)
        {
            if (SaveDependencies())
            {
                DialogResult = DialogResult.OK;
                Close();
            }
        }
    }
}
