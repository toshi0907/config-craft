using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Definitions;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 左にチェックの付いたカテゴリの一覧、右に、選んだカテゴリの設定の入力欄を並べます。
    /// カテゴリのない設定は、一覧の最後の「カテゴリなし」を選ぶと並べます。
    /// </summary>
    public sealed class SettingTreePanel : Panel
    {
        private readonly SplitContainer _splitContainer = new SplitContainer
        {
            Dock = DockStyle.Fill,
            FixedPanel = FixedPanel.Panel1,
            Size = new Size(640, 400),
            Panel1MinSize = 80,
            Panel2MinSize = 120,
            SplitterDistance = 200,
            TabStop = false
        };

        private readonly LargeTreeView _categoryTree = new LargeTreeView
        {
            AccessibleName = "カテゴリ", Dock = DockStyle.Fill, Name = "_categoryTree", TabIndex = 0
        };

        private readonly SettingListPanel _settingList = new SettingListPanel
        {
            Dock = DockStyle.Fill, Name = "_settingList", TabIndex = 0
        };

        // 項目ごとの、下位のカテゴリも含めた、値に問題がある設定の数。0 なら含めない。
        private readonly Dictionary<LargeTreeNode, int> _errorCounts = new Dictionary<LargeTreeNode, int>();

        // カテゴリの一覧のすべての項目。上位が必ず先になるように並ぶ。
        private List<LargeTreeNode> _nodes = new List<LargeTreeNode>();

        private SettingInputGroup _source;

        public SettingTreePanel()
        {
            _categoryTree.TextSelector = GetText;
            _categoryTree.ColorSelector = n => _errorCounts.ContainsKey(n) ? Color.Red : _categoryTree.ForeColor;
            _categoryTree.AfterSelect += (sender, e) => ShowSelectedCategory();
            _categoryTree.CheckBoxClick += (sender, e) =>
            {
                string name = GetCategory(e.Node).Name;
                _source.SetCategoryChecked(name, !_source.IsCategoryChecked(name));
            };
            _splitContainer.Panel1.Controls.Add(_categoryTree);
            _splitContainer.Panel2.Controls.Add(_settingList);
            Controls.Add(_splitContainer);
        }

        /// <summary>
        /// 並べる設定。null なら何も並べません。別のものを代入すると、それまで並べていた Control を破棄して並べ直します。
        /// 同じ名称のカテゴリがあれば、選択と開閉の状態を引き継ぎます。
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SettingInputGroup Source
        {
            get { return _source; }
            set
            {
                if (_source == value)
                {
                    return;
                }
                string selectedName = GetCategoryName(_categoryTree.SelectedNode);
                var collapsedNames = new HashSet<string>(
                    _nodes.Where(n => !n.IsExpanded).Select(GetCategoryName));
                if (_source != null)
                {
                    // 前の設定の Control は、前の設定があるうちに破棄する。
                    _settingList.ShowCategory(null, null);
                    _source.PreviewOutdated -= OnPreviewOutdated;
                }
                _source = value;
                _categoryTree.BeginUpdate();
                _categoryTree.Clear();
                _errorCounts.Clear();
                if (_source != null)
                {
                    AddNodes(collapsedNames);
                }
                _nodes = _categoryTree.GetAllNodes().ToList();
                if (_source != null)
                {
                    _source.PreviewOutdated += OnPreviewOutdated;
                    UpdateNodes();
                }
                _categoryTree.EndUpdate();
                LargeTreeNode selected = selectedName == null
                    ? null
                    : _nodes.FirstOrDefault(n => GetCategoryName(n) == selectedName && IsShown(n));
                _categoryTree.SelectedNode = selected ?? _nodes.FirstOrDefault();
                if (_categoryTree.SelectedNode == null)
                {
                    ShowSelectedCategory();
                }
            }
        }

        /// <summary>設定が属するカテゴリを選び、その設定の入力欄を選びます。表示していない設定なら何もしません。</summary>
        public void SelectSetting(string key)
        {
            if (_source == null || !_source.GetState(key).IsVisible)
            {
                return;
            }
            CategoryDefinition category = _source.Definitions.FindCategory(key);
            _categoryTree.SelectedNode = _nodes.First(n => GetCategory(n) == category);
            _settingList.SelectSetting(key);
        }

        /// <summary>選んでいるカテゴリの、操作できる最初の入力欄を選びます。なければカテゴリの一覧を選びます。</summary>
        public void SelectFirstInput()
        {
            if (!_settingList.SelectFirstInput())
            {
                _categoryTree.Select();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _source != null)
            {
                _settingList.ShowCategory(null, null);
                _source.PreviewOutdated -= OnPreviewOutdated;
                _source = null;
            }
            base.Dispose(disposing);
        }

        /// <summary>項目が表すカテゴリを返します。「カテゴリなし」なら null を返します。</summary>
        private static CategoryDefinition GetCategory(LargeTreeNode node)
        {
            return node.Tag as CategoryDefinition;
        }

        /// <summary>項目が表すカテゴリの名称を返します。「カテゴリなし」なら空、項目がなければ null を返します。</summary>
        private static string GetCategoryName(LargeTreeNode node)
        {
            return node == null ? null
                : GetCategory(node) == null ? string.Empty
                : GetCategory(node).Name;
        }

        private static bool IsShown(LargeTreeNode node)
        {
            for (LargeTreeNode parent = node.Parent; parent != null; parent = parent.Parent)
            {
                if (parent.HidesNodes)
                {
                    return false;
                }
            }
            return true;
        }

        private string GetText(LargeTreeNode node)
        {
            CategoryDefinition category = GetCategory(node);
            string name = category == null ? "（カテゴリなし）" : category.Name;
            int errorCount;
            return _errorCounts.TryGetValue(node, out errorCount)
                ? string.Format("{0}（エラー {1} 件）", name, errorCount)
                : name;
        }

        // 階層の数に上限がないため、再帰呼び出しは使わない。
        private void AddNodes(HashSet<string> collapsedNames)
        {
            SettingDefinitions definitions = _source.Definitions;
            var remaining = new Queue<LargeTreeNode>(
                definitions.GetChildCategories(null).Select(c => _categoryTree.Add(c)));
            while (remaining.Count > 0)
            {
                LargeTreeNode node = remaining.Dequeue();
                node.IsExpanded = !collapsedNames.Contains(GetCategoryName(node));
                foreach (CategoryDefinition child in definitions.GetChildCategories(GetCategory(node)))
                {
                    remaining.Enqueue(node.Add(child));
                }
            }
            if (definitions.GetSettings(null).Any())
            {
                _categoryTree.Add(null);
            }
        }

        /// <summary>カテゴリのチェックと、エラーの数を一覧に反映します。</summary>
        /// <returns>チェックが変わっていれば true。</returns>
        private bool UpdateNodes()
        {
            bool changed = false;
            _errorCounts.Clear();
            // 下位の数を上位に加えられるように、後ろから数える。
            for (int i = _nodes.Count - 1; i >= 0; i--)
            {
                LargeTreeNode node = _nodes[i];
                CategoryDefinition category = GetCategory(node);
                int errorCount;
                _errorCounts.TryGetValue(node, out errorCount);
                errorCount += _source.GetErrorCount(category == null ? null : category.Name);
                if (errorCount > 0)
                {
                    _errorCounts[node] = errorCount;
                    if (node.Parent != null)
                    {
                        int parentCount;
                        _errorCounts.TryGetValue(node.Parent, out parentCount);
                        _errorCounts[node.Parent] = parentCount + errorCount;
                    }
                }
                if (category != null)
                {
                    bool isChecked = _source.IsCategoryChecked(category.Name);
                    changed |= node.IsChecked != isChecked;
                    node.IsChecked = isChecked;
                    node.HidesNodes = !isChecked;
                }
            }
            _categoryTree.Invalidate();
            return changed;
        }

        private void OnPreviewOutdated(object sender, EventArgs e)
        {
            // プレビューの内容と設定の状態は、同じきっかけで変わる。
            bool changed;
            _categoryTree.BeginUpdate();
            try
            {
                changed = UpdateNodes();
            }
            finally
            {
                _categoryTree.EndUpdate();
            }
            _categoryTree.RefreshTexts();
            if (changed)
            {
                LargeTreeNode selected = _categoryTree.SelectedNode;
                while (selected != null && !IsShown(selected))
                {
                    selected = selected.Parent;
                }
                if (selected != _categoryTree.SelectedNode)
                {
                    // 上位のチェックが外れて隠れたカテゴリの代わりに、見えている上位のカテゴリを選ぶ。
                    _categoryTree.SelectedNode = selected;
                    return;
                }
            }
            UpdateEmptyText();
            _settingList.UpdateRows();
        }

        private void ShowSelectedCategory()
        {
            LargeTreeNode node = _categoryTree.SelectedNode;
            UpdateEmptyText();
            _settingList.ShowCategory(node == null ? null : _source, node == null ? null : GetCategory(node));
        }

        private void UpdateEmptyText()
        {
            LargeTreeNode node = _categoryTree.SelectedNode;
            _settingList.EmptyText = _source == null ? string.Empty
                : node == null ? "設定がありません。"
                : node.IsChecked == false ? "カテゴリのチェックが外れているため、設定を表示していません。"
                : "このカテゴリに設定はありません。";
        }
    }
}
