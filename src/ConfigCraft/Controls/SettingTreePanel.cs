using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 最上位のカテゴリの CheckBox をルートとして、属する設定の表示名と入力欄、下位のカテゴリの順に、
    /// その下に字下げして並べます。下位のカテゴリの下にも、同じように並べます。
    /// カテゴリのない設定は、すべてのカテゴリの下にカテゴリと同じ階層で並べます。
    /// 並びきらない場合はスクロールできます。
    /// </summary>
    public sealed class SettingTreePanel : Panel
    {
        private const int Spacing = 6;
        private const int Indent = 20;

        // エラーのアイコンを表示するために、入力欄の右に空ける幅。
        private const int ErrorIconSpace = 20;

        private readonly ToolTip _toolTip = new ToolTip { AutoPopDelay = 30000 };
        private readonly List<Row> _rows = new List<Row>();
        private SettingInputGroup _source;

        // すべての Control を並べる領域。設定がなければ null。
        private Panel _content;

        // 入力欄の左端の位置。
        private int _inputLeft;

        // 最後に並べた時の _content の幅。
        private int _arrangedWidth;

        public SettingTreePanel()
        {
            AutoScroll = true;
        }

        /// <summary>
        /// 並べる設定。null なら何も並べません。
        /// 別のものを代入すると並べ直し、それまで並べていた Control を破棄します。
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
                SuspendLayout();
                try
                {
                    Clear();
                    _source = value;
                    if (_source != null)
                    {
                        AddContent();
                        ShowStates();
                        _source.PreviewOutdated += OnPreviewOutdated;
                    }
                }
                finally
                {
                    ResumeLayout(true);
                }
            }
        }

        // 並べた Control の大きさは文字の大きさから決めているため、画面の拡大縮小を重ねて適用しない。
        protected override bool ScaleChildren
        {
            get { return false; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Clear();
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }

        private void Clear()
        {
            if (_source != null)
            {
                _source.PreviewOutdated -= OnPreviewOutdated;
                _source = null;
            }
            _rows.Clear();
            _toolTip.RemoveAll();
            if (_content != null)
            {
                // 次に並べる内容を先頭から見せる。
                AutoScrollPosition = Point.Empty;
                Panel content = _content;
                _content = null;
                // 並べた Control も一緒に破棄される。
                content.Dispose();
            }
        }

        private void AddContent()
        {
            _content = new Panel { Dock = DockStyle.Top };
            _content.SuspendLayout();
            SettingDefinitions definitions = _source.Definitions;
            AddCategories(definitions);
            AddSettings(definitions.Items.Where(d => definitions.FindCategory(d.Key) == null), 0);
            _content.ResumeLayout(false);

            // カテゴリを切り替えても入力欄の位置が左右に動かないように、非表示の設定も幅に含める。
            _inputLeft = Spacing * 2 + _rows
                .Select(r => r.Name == null ? 0 : r.Indent + r.Name.Width + r.RequiredMarkWidth).DefaultIfEmpty().Max();
            // 幅が足りない時は、入力欄をつぶさずに横にスクロールさせる。
            int minimumWidth = _rows.Where(r => r.Name == null)
                .Select(r => r.Indent + r.Input.PreferredSize.Width + Spacing * 2)
                .Concat(new[] { _inputLeft + Font.Height * 8 + ErrorIconSpace })
                .Max();
            AutoScrollMinSize = new Size(minimumWidth, 0);

            _content.SizeChanged += OnContentSizeChanged;
            Controls.Add(_content);
        }

        // 階層の数に上限がないため、再帰呼び出しは使わない。
        private void AddCategories(SettingDefinitions definitions)
        {
            Dictionary<CategoryDefinition, CheckBox> checkBoxes = definitions.Categories
                .Zip(_source.CategoryCheckBoxes, (category, checkBox) => new { category, checkBox })
                .ToDictionary(p => p.category, p => p.checkBox);
            // 次に並べるカテゴリと、その字下げの幅。先に並べるものほど上に積む。
            var remaining = new Stack<KeyValuePair<CategoryDefinition, int>>();
            PushCategories(remaining, definitions.GetChildCategories(null), 0);
            while (remaining.Count > 0)
            {
                KeyValuePair<CategoryDefinition, int> next = remaining.Pop();
                CategoryDefinition category = next.Key;
                CheckBox checkBox = checkBoxes[category];
                _content.Controls.Add(checkBox);
                AddRow(new Row { CategoryName = category.Name, Indent = next.Value, Input = checkBox });

                int childIndent = next.Value + Indent;
                AddSettings(definitions.Items.Where(d => definitions.FindCategory(d.Key) == category), childIndent);
                PushCategories(remaining, definitions.GetChildCategories(category), childIndent);
            }
        }

        private static void PushCategories(
            Stack<KeyValuePair<CategoryDefinition, int>> remaining,
            IEnumerable<CategoryDefinition> categories,
            int indent)
        {
            foreach (CategoryDefinition category in categories.Reverse())
            {
                remaining.Push(new KeyValuePair<CategoryDefinition, int>(category, indent));
            }
        }

        private void AddSettings(IEnumerable<SettingDefinition> definitions, int indent)
        {
            foreach (SettingDefinition definition in definitions)
            {
                AddSetting(definition, indent);
            }
        }

        private void AddSetting(SettingDefinition definition, int indent)
        {
            var name = new Label
            {
                Name = definition.Key + ".Label",
                Text = definition.Label,
                // 表示名の「&」をアクセスキーの指定にせず、そのまま表示する。
                UseMnemonic = false
            };
            // 長い表示名は折り返し、入力欄の幅を残す。
            name.Size = name.GetPreferredSize(new Size(Font.Height * 16, 0));
            var requiredMark = new Label
            {
                AutoSize = true,
                ForeColor = Color.Red,
                Name = definition.Key + ".RequiredMark",
                Text = "*"
            };
            Control input = _source.Find(definition.Key).Control;
            input.AccessibleName = definition.Label;
            var comboBox = input as ComboBox;
            if (comboBox != null)
            {
                comboBox.MouseWheel += OnComboBoxMouseWheel;
            }
            _content.Controls.AddRange(new[] { name, requiredMark, input });

            AddRow(new Row
            {
                Key = definition.Key,
                Indent = indent,
                Name = name,
                RequiredMark = requiredMark,
                RequiredMarkWidth = requiredMark.PreferredSize.Width,
                Input = input
            });

            if (definition.Description != null)
            {
                SetToolTip(name, definition.Description);
                SetToolTip(requiredMark, definition.Description);
                SetToolTip(input, definition.Description);
            }
        }

        private void AddRow(Row row)
        {
            _rows.Add(row);
            // 画面に表示した時などに、文字に合わせて高さが変わることがある。
            row.Input.SizeChanged += (sender, e) =>
            {
                if (!row.IsHidden && row.Input.Height != row.InputHeight)
                {
                    Arrange();
                }
            };
        }

        // NumericUpDown などは、内側の Control がマウスの操作を受け取る。
        private void SetToolTip(Control control, string text)
        {
            _toolTip.SetToolTip(control, text);
            foreach (Control child in control.Controls)
            {
                SetToolTip(child, text);
            }
        }

        // ComboBox はホイールで選択が変わるため、一覧をスクロールするつもりの操作で
        // 値を変えてしまわないように、代わりに一覧をスクロールする。
        private void OnComboBoxMouseWheel(object sender, MouseEventArgs e)
        {
            // 開いている選択肢のスクロールは妨げない。
            var handled = e as HandledMouseEventArgs;
            if (handled != null && !((ComboBox)sender).DroppedDown)
            {
                OnMouseWheel(e);
                handled.Handled = true;
            }
        }

        private void OnPreviewOutdated(object sender, EventArgs e)
        {
            // プレビューの内容と設定の状態は、同じきっかけで変わる。
            ShowStates();
        }

        private void OnContentSizeChanged(object sender, EventArgs e)
        {
            if (_content != null && _content.Width != _arrangedWidth)
            {
                Arrange();
            }
        }

        // 入力欄とカテゴリの CheckBox の表示は SettingInputGroup が切り替えるため、表示名を合わせる。
        private void ShowStates()
        {
            foreach (Row row in _rows)
            {
                if (row.CategoryName != null)
                {
                    row.IsHidden = !_source.IsCategoryVisible(row.CategoryName);
                    continue;
                }
                SettingState state = _source.GetState(row.Key);
                row.IsHidden = !state.IsVisible;
                row.Name.Visible = state.IsVisible;
                // 無効な設定は未入力でもエラーにならないため、必須として見せない。
                row.RequiredMark.Visible = state.IsVisible && state.IsEnabled && state.IsRequired;
            }
            Arrange();
        }

        /// <summary>
        /// 表示する行を上から並べます。設定が多くても遅くならないように、
        /// TableLayoutPanel などは使わず、変更がすべて終わってからまとめて位置を決めます。
        /// </summary>
        private void Arrange()
        {
            if (_content == null)
            {
                return;
            }
            _arrangedWidth = _content.Width;

            int inputWidth = Math.Max(1, _arrangedWidth - _inputLeft - ErrorIconSpace);
            int top = Spacing;
            foreach (Row row in _rows.Where(r => !r.IsHidden))
            {
                row.InputHeight = row.Input.Height;
                int height = Math.Max(row.Name == null ? 0 : row.Name.Height, row.InputHeight);
                int inputTop = top + (height - row.InputHeight) / 2;
                if (row.Name == null)
                {
                    row.Input.Location = new Point(Spacing + row.Indent, inputTop);
                }
                else
                {
                    var nameLocation = new Point(Spacing + row.Indent, top + (height - row.Name.Height) / 2);
                    row.Name.Location = nameLocation;
                    row.RequiredMark.Location = new Point(nameLocation.X + row.Name.Width, nameLocation.Y);
                    // CheckBox は文字がなく、幅を広げると余白のクリックでも切り替わるため、広げない。
                    row.Input.SetBounds(
                        _inputLeft, inputTop, row.Input is CheckBox ? row.Input.Width : inputWidth, row.InputHeight);
                }
                top += height + Spacing;
            }
            // スクロールバーの表示が変わって幅が変わると、OnContentSizeChanged で並べ直すため、最後に代入する。
            _content.Height = top;
        }

        /// <summary>カテゴリか設定の1行。カテゴリの行は、CheckBox を Input とし、Key と Name などは null。</summary>
        private sealed class Row
        {
            /// <summary>カテゴリの名称。設定の行では null。</summary>
            public string CategoryName { get; set; }

            public string Key { get; set; }

            public int Indent { get; set; }

            public Label Name { get; set; }

            public Label RequiredMark { get; set; }

            public int RequiredMarkWidth { get; set; }

            public Control Input { get; set; }

            /// <summary>最後に並べた時の Input の高さ。</summary>
            public int InputHeight { get; set; }

            public bool IsHidden { get; set; }
        }
    }
}
