using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 選んだカテゴリに属する設定の表示名と入力欄、下位のカテゴリの順に、字下げして並べます。
    /// 設定が何十万件あっても使えるように、見えている行の Control だけを作成します。
    /// ウィンドウの高さと位置には上限があるため、縦のスクロールは行を単位にします。
    /// </summary>
    public sealed class SettingListPanel : UserControl
    {
        private const int Spacing = 6;
        private const int Indent = 20;

        // 設定のチェックボックスと表示名の間隔。
        private const int CheckSpacing = 2;

        // エラーのアイコンを表示するために、入力欄の右に空ける幅。
        private const int ErrorIconSpace = 20;

        // 表示名の幅を実際に測る行の数。すべてを測ると、設定が多い時に時間がかかる。
        private const int MeasuredRows = 50;

        private readonly VScrollBar _scrollBar = new VScrollBar { Dock = DockStyle.Right, Visible = false };
        private readonly Viewport _viewport = new Viewport { Dock = DockStyle.Fill, AutoScroll = true };

        // すべての Control を並べる領域。幅が足りない時は _viewport より広くなり、横にスクロールする。
        private readonly Panel _content = new Panel { Dock = DockStyle.Fill };

        private readonly Label _emptyLabel = new Label
        {
            Padding = new Padding(Spacing), UseMnemonic = false, Visible = false
        };

        // 高さと幅を測るための、画面に表示しない Control。
        private readonly Label _measuringLabel = new Label { UseMnemonic = false };

        private readonly ToolTip _toolTip = new ToolTip { AutoPopDelay = 30000 };

        // 選んだカテゴリのすべての行と、そのうちカテゴリのチェックで隠れていない行。
        private readonly List<Row> _allRows = new List<Row>();
        private readonly List<Row> _rows = new List<Row>();

        // Control を作成した行。
        private readonly HashSet<Row> _shownRows = new HashSet<Row>();

        private SettingInputGroup _source;
        private CategoryDefinition _category;

        // 一番上に見えている行の番号。
        private int _topRow;

        // 設定のチェックボックスのために空ける幅、入力欄の左端の位置と高さ、必須の印の大きさ。
        private int _checkWidth;
        private int _inputLeft;
        private int _inputHeight;
        private Size _requiredMarkSize;

        // 並べている間は true。その間に並べ直す必要があれば、終わってからやり直す。
        private bool _arranging;
        private bool _arrangesAgain;

        public SettingListPanel()
        {
            _scrollBar.ValueChanged += OnScrollBarValueChanged;
            _viewport.Wheel += (sender, e) => ScrollByWheel(e);
            _content.SizeChanged += (sender, e) => Arrange();
            _content.Controls.Add(_emptyLabel);
            _viewport.Controls.Add(_content);
            Controls.Add(_viewport);
            Controls.Add(_scrollBar);
        }

        /// <summary>1つも行がない時に表示する文章。</summary>
        internal string EmptyText
        {
            get { return _emptyLabel.Text; }
            set { _emptyLabel.Text = value; }
        }

        /// <summary>一番上に見えている行の番号。</summary>
        internal int TopRow
        {
            get { return _topRow; }
            set
            {
                _topRow = value;
                Arrange();
            }
        }

        // 並べた Control の大きさは文字の大きさから決めているため、画面の拡大縮小を重ねて適用しない。
        protected override bool ScaleChildren
        {
            get { return false; }
        }

        /// <summary>カテゴリの設定を先頭から並べます。それまで並べていた Control は破棄します。</summary>
        /// <param name="source">並べる設定。null なら何も並べません。</param>
        /// <param name="category">並べるカテゴリ。null なら、カテゴリのない設定を並べます。</param>
        internal void ShowCategory(SettingInputGroup source, CategoryDefinition category)
        {
            if (_source != null)
            {
                // 破棄している途中で値が変わらないように、入力途中の内容を先に確定する。
                CommitPendingInputs(_shownRows);
            }
            // 破棄した入力欄の代わりにほかの入力欄が選ばれても、並べ直さない。
            _arranging = true;
            _content.SuspendLayout();
            foreach (Row row in _shownRows.ToList())
            {
                HideRow(row);
            }
            _content.ResumeLayout(false);
            _arranging = false;
            _arrangesAgain = false;
            _rows.Clear();
            _source = source;
            _category = category;
            _topRow = 0;
            _viewport.AutoScrollPosition = Point.Empty;
            _allRows.Clear();
            if (_source != null)
            {
                AddRows();
            }
            MeasureColumns();
            UpdateRows();
        }

        /// <summary>カテゴリのチェックで隠れた行を取り除いて並べ直し、必須の印とチェックを合わせます。</summary>
        internal void UpdateRows()
        {
            Row top = _topRow < _rows.Count ? _rows[_topRow] : null;
            _rows.Clear();
            // カテゴリ自身のチェックは、一覧の外で切り替える。
            int hiddenLevel = _source != null && _category != null
                && !(_source.IsCategoryVisible(_category.Name) && _source.IsCategoryChecked(_category.Name))
                ? -1
                : int.MaxValue;
            foreach (Row row in _allRows)
            {
                if (row.Level > hiddenLevel)
                {
                    continue;
                }
                hiddenLevel = row.Category != null && !_source.IsCategoryChecked(row.Category.Name)
                    ? row.Level
                    : int.MaxValue;
                row.Index = _rows.Count;
                _rows.Add(row);
            }
            if (top != null && IsListed(top))
            {
                // 上の行が増減しても、見ていた行を動かさない。
                _topRow = top.Index;
            }
            Arrange();
        }

        /// <summary>設定の行が見えるようにスクロールし、入力欄を選びます。</summary>
        /// <returns>並んでいれば true。</returns>
        internal bool SelectSetting(SettingPlace place)
        {
            Row row = _rows.FirstOrDefault(r => r.Place == place);
            if (row == null)
            {
                return false;
            }
            SelectRow(row, false);
            return true;
        }

        /// <summary>操作できる最初の入力欄を選びます。チェックを外した設定が先頭にあれば、そのチェックボックスを選びます。</summary>
        /// <returns>選べれば true。</returns>
        internal bool SelectFirstInput()
        {
            Row row = FindNextRow(-1, 1);
            if (row == null)
            {
                return false;
            }
            SelectRow(row, false);
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Row row in _shownRows.ToList())
                {
                    HideRow(row);
                }
                _toolTip.Dispose();
                _measuringLabel.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            foreach (Row row in _allRows)
            {
                row.Height = 0;
            }
            MeasureColumns();
            Arrange();
        }

        /// <summary>
        /// Control を作成していない行にも移れるように、Tab キーでの移動をここで処理します。
        /// </summary>
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if ((keyData & Keys.KeyCode) == Keys.Tab && (keyData & (Keys.Control | Keys.Alt)) == Keys.None)
            {
                Row focused = _shownRows.FirstOrDefault(r => r.ContainsFocus);
                if (focused != null && SelectNext(focused, (keyData & Keys.Shift) == Keys.None))
                {
                    return true;
                }
            }
            return base.ProcessDialogKey(keyData);
        }

        private void AddRows()
        {
            SettingDefinitions definitions = _source.Definitions;
            AddSettingRows(definitions.GetPlacesIn(_category), 0);
            if (_category == null)
            {
                return;
            }
            // 次に並べるカテゴリと階層。先に並べるものほど上に積む。階層の数に上限がないため、再帰呼び出しは使わない。
            var remaining = new Stack<KeyValuePair<CategoryDefinition, int>>();
            PushCategories(remaining, definitions.GetChildCategories(_category), 0);
            while (remaining.Count > 0)
            {
                KeyValuePair<CategoryDefinition, int> next = remaining.Pop();
                _allRows.Add(new Row { Category = next.Key, Level = next.Value });
                AddSettingRows(definitions.GetPlacesIn(next.Key), next.Value + 1);
                PushCategories(remaining, definitions.GetChildCategories(next.Key), next.Value + 1);
            }
        }

        private static void PushCategories(
            Stack<KeyValuePair<CategoryDefinition, int>> remaining, IEnumerable<CategoryDefinition> categories, int level)
        {
            foreach (CategoryDefinition category in categories.Reverse())
            {
                remaining.Push(new KeyValuePair<CategoryDefinition, int>(category, level));
            }
        }

        private void AddSettingRows(IEnumerable<SettingPlace> places, int level)
        {
            _allRows.AddRange(places.Select(p => new Row { Place = p, Level = level }));
        }

        private bool IsListed(Row row)
        {
            return row.Index < _rows.Count && _rows[row.Index] == row;
        }

        /// <summary>
        /// 入力欄の位置と、横にスクロールせずに表示する幅を決めます。
        /// カテゴリを切り替えても入力欄の位置が左右に動かないように、隠れている行も含めます。
        /// </summary>
        private void MeasureColumns()
        {
            _inputHeight = MeasureInputHeight();
            _requiredMarkSize = MeasureText("*", 0);
            using (var checkBox = new CheckBox { AutoSize = true, Font = Font })
            {
                _checkWidth = checkBox.PreferredSize.Width + CheckSpacing;
            }
            int nameWidth = GetWidestRows(_allRows.Where(r => r.Setting != null), Font.Height * 16)
                .Select(r => r.Level * Indent + MeasureText(r.Setting.Label, Font.Height * 16).Width)
                .DefaultIfEmpty().Max();
            _inputLeft = Spacing * 2 + _checkWidth + nameWidth + _requiredMarkSize.Width;
            // 幅が足りない時は、入力欄をつぶさずに横にスクロールさせる。チェックボックスの四角と余白の幅も加える。
            int categoryWidth = GetWidestRows(_allRows.Where(r => r.Category != null), int.MaxValue)
                .Select(r => r.Level * Indent + MeasureText(r.Category.Name, 0).Width + Font.Height * 2 + Spacing * 2)
                .DefaultIfEmpty().Max();
            _viewport.AutoScrollMinSize = new Size(
                Math.Max(categoryWidth, _inputLeft + Font.Height * 8 + ErrorIconSpace), 0);
        }

        /// <summary>文字の数から見積もった幅が、特に広い行を返します。</summary>
        private List<Row> GetWidestRows(IEnumerable<Row> rows, int maximumTextWidth)
        {
            List<KeyValuePair<Row, int>> estimates = rows.Select(r => new KeyValuePair<Row, int>(
                r, r.Level * Indent + Math.Min(maximumTextWidth, EstimateWidth(r)))).ToList();
            int limit = estimates.Select(e => e.Value).DefaultIfEmpty().Max() / 10 * 8;
            // 似た幅の行が多い時は、特に広いものを優先する。
            List<KeyValuePair<Row, int>> candidates = estimates.Where(e => e.Value >= limit).ToList();
            return candidates.OrderByDescending(e => e.Value).Take(MeasuredRows).Select(e => e.Key).ToList();
        }

        private int EstimateWidth(Row row)
        {
            string text = row.Category != null ? row.Category.Name : row.Setting.Label;
            // 半角の文字の幅は、全角の半分とする。
            return text.Sum(c => c < 0x100 ? 1 : 2) * Font.Height / 2;
        }

        private int MeasureInputHeight()
        {
            // 種類によって高さが少し違うため、最も高いものにそろえる。
            using (var textBox = new TextBox { Font = Font })
            using (var comboBox = new ComboBox { Font = Font, DropDownStyle = ComboBoxStyle.DropDownList })
            using (var number = new NumericUpDown { Font = Font })
            {
                return new[] { textBox.Height, comboBox.Height, number.Height }.Max();
            }
        }

        private Size MeasureText(string text, int maximumWidth)
        {
            _measuringLabel.Font = Font;
            _measuringLabel.Text = text;
            return _measuringLabel.GetPreferredSize(new Size(maximumWidth, 0));
        }

        private Size MeasureName(Row row)
        {
            int available = _inputLeft - Spacing * 2 - row.Level * Indent - _checkWidth - _requiredMarkSize.Width;
            return MeasureText(row.Setting.Label, Math.Max(Font.Height, available));
        }

        private int GetHeight(Row row)
        {
            if (row.Height == 0)
            {
                row.Height = row.Setting == null ? _inputHeight : Math.Max(_inputHeight, MeasureName(row).Height);
            }
            return row.Height;
        }

        /// <summary>最後の行まで見せる時に、一番上になる行の番号を返します。</summary>
        private int GetLastTopRow(int height)
        {
            int row = _rows.Count;
            int remaining = height - Spacing;
            while (row > 0 && remaining >= GetHeight(_rows[row - 1]) + Spacing)
            {
                row--;
                remaining -= GetHeight(_rows[row]) + Spacing;
            }
            // 1行も入らないほど低くても、最後の行は見せる。
            return Math.Min(row, Math.Max(0, _rows.Count - 1));
        }

        /// <summary>見えている行だけに Control を作成し、上から並べます。見えなくなった行の Control は破棄します。</summary>
        private void Arrange()
        {
            if (_arranging)
            {
                _arrangesAgain = true;
                return;
            }
            _arranging = true;
            _content.SuspendLayout();
            try
            {
                do
                {
                    _arrangesAgain = false;
                    ArrangeOnce();
                }
                while (_arrangesAgain);
            }
            finally
            {
                _content.ResumeLayout(false);
                _arranging = false;
            }
        }

        private void ArrangeOnce()
        {
            int height = _content.Height;
            int lastTopRow = GetLastTopRow(height);
            _topRow = Math.Max(0, Math.Min(lastTopRow, _topRow));

            int bottom = _topRow;
            int fullRows = 0;
            for (int top = Spacing; bottom < _rows.Count && top < height; bottom++)
            {
                top += GetHeight(_rows[bottom]) + Spacing;
                fullRows += top <= height ? 1 : 0;
            }

            // 入力の途中でスクロールしても続けられるように、操作している入力欄は残し、見えない所に置く。
            List<Row> hiddenRows = _shownRows
                .Where(r => !IsListed(r) || r.Index < _topRow || r.Index >= bottom).ToList();
            Row focused = hiddenRows.FirstOrDefault(r => IsListed(r) && r.ContainsFocus);
            hiddenRows.Remove(focused);
            CommitPendingInputs(hiddenRows);
            if (_arrangesAgain)
            {
                // 確定した値によって、並べる行が変わったかもしれない。
                return;
            }
            hiddenRows.ForEach(HideRow);
            if (focused != null)
            {
                PlaceRow(focused, -GetHeight(focused) - Spacing * 10);
            }

            int y = Spacing;
            for (int i = _topRow; i < bottom; i++)
            {
                Row row = _rows[i];
                if (_shownRows.Add(row))
                {
                    CreateControls(row);
                }
                UpdateMarks(row);
                PlaceRow(row, y);
                y += GetHeight(row) + Spacing;
            }
            if (focused != null)
            {
                UpdateMarks(focused);
            }
            // 幅が狭くて折り返しても、すべて見えるようにする。
            _emptyLabel.SetBounds(0, 0, _content.Width, Font.Height * 5);
            _emptyLabel.Visible = _rows.Count == 0 && _emptyLabel.Text.Length > 0;
            UpdateScrollBar(lastTopRow, Math.Max(1, fullRows));
        }

        private void UpdateScrollBar(int lastTopRow, int page)
        {
            _scrollBar.ValueChanged -= OnScrollBarValueChanged;
            _scrollBar.Maximum = Math.Max(0, lastTopRow + page - 1);
            _scrollBar.LargeChange = page;
            _scrollBar.Value = _topRow;
            _scrollBar.ValueChanged += OnScrollBarValueChanged;
            // 表示が変わると幅が変わるため、_content の SizeChanged で並べ直す。
            _scrollBar.Visible = lastTopRow > 0;
        }

        private void PlaceRow(Row row, int top)
        {
            int height = GetHeight(row);
            int left = Spacing + row.Level * Indent;
            // 表示名が画面に収まらないほど高い行では、入力欄が隠れないように、中央ではなく上にそろえる。
            bool isOversized = height > _content.Height - Spacing * 2;
            int inputTop = isOversized ? top : top + (height - row.Input.Height) / 2;
            int tabIndex = Math.Max(0, row.Index - _topRow) * 2;
            row.Input.TabIndex = tabIndex + 1;
            if (row.Name == null)
            {
                row.Input.Location = new Point(left, inputTop);
                return;
            }
            if (row.Check != null)
            {
                row.Check.TabIndex = tabIndex;
                row.Check.Location = new Point(left, isOversized ? top : top + (height - row.Check.Height) / 2);
            }
            // チェックボックスのない固定値の設定も、表示名の位置をそろえる。
            row.Name.Location = new Point(left + _checkWidth, top + (height - row.Name.Height) / 2);
            row.RequiredMark.Location = new Point(row.Name.Right, row.Name.Top);
            // CheckBox は文字がなく、幅を広げると余白のクリックでも切り替わるため、広げない。
            int width = row.Input is CheckBox
                ? row.Input.Width
                : Math.Max(1, _content.Width - _inputLeft - ErrorIconSpace);
            row.Input.SetBounds(_inputLeft, inputTop, width, row.Input.Height);
        }

        private void CreateControls(Row row)
        {
            if (row.Category != null)
            {
                CreateCategoryCheckBox(row);
                return;
            }
            SettingDefinition definition = row.Setting;
            string name = GetControlName(row.Place);
            row.Name = new Label
            {
                Name = name + ".Label",
                Size = MeasureName(row),
                Text = definition.Label,
                // 表示名の「&」をアクセスキーの指定にせず、そのまま表示する。
                UseMnemonic = false
            };
            row.RequiredMark = new Label
            {
                ForeColor = Color.Red,
                Name = name + ".RequiredMark",
                Size = _requiredMarkSize,
                Text = "*"
            };
            SettingInput input = _source.Find(row.Place);
            row.SettingInput = input;
            row.Input = input.Control;
            row.Input.AccessibleName = definition.Label;
            row.Input.Enter += OnInputEnter;
            if (row.Input is ComboBox)
            {
                row.Input.MouseWheel += OnComboBoxMouseWheel;
            }
            _content.Controls.AddRange(new[] { row.Name, row.RequiredMark, row.Input });
            FitCheckBox(row.Input as CheckBox);
            if (!(definition is FixedDefinition))
            {
                CreateSettingCheckBox(row);
            }
            if (definition.Description != null)
            {
                SetToolTip(row, definition.Description);
            }
        }

        private void CreateSettingCheckBox(Row row)
        {
            SettingPlace place = row.Place;
            var checkBox = new CheckBox
            {
                AccessibleName = row.Setting.Label + "を書く",
                AutoSize = true,
                Checked = _source.IsSettingChecked(place),
                Name = GetControlName(place) + ".Check"
            };
            SettingInputGroup source = _source;
            checkBox.CheckedChanged += (sender, e) => source.SetSettingChecked(place, checkBox.Checked);
            checkBox.Enter += OnInputEnter;
            row.Check = checkBox;
            _content.Controls.Add(checkBox);
            FitCheckBox(checkBox);
            _toolTip.SetToolTip(checkBox, "チェックを外すと、この設定をファイルに書きません。");
        }

        /// <summary>上位と下位のカテゴリの両方に登録した設定も区別できる、Control の名前の先頭を返します。</summary>
        private static string GetControlName(SettingPlace place)
        {
            return place.IsShared ? place.Key + "@" + place.Category.Name : place.Key;
        }

        private void CreateCategoryCheckBox(Row row)
        {
            string name = row.Category.Name;
            var checkBox = new CheckBox
            {
                AutoSize = true,
                Checked = _source.IsCategoryChecked(name),
                Name = name + ".Category",
                Text = name,
                // 名称の「&」をアクセスキーの指定にせず、そのまま表示する。
                UseMnemonic = false
            };
            SettingInputGroup source = _source;
            checkBox.CheckedChanged += (sender, e) => source.SetCategoryChecked(name, checkBox.Checked);
            checkBox.Enter += OnInputEnter;
            row.Input = checkBox;
            _content.Controls.Add(checkBox);
            FitCheckBox(checkBox);
        }

        // 大きさは配置を計算し直した時に自動で決まるが、並べる位置を決めるために先に合わせる。
        private static void FitCheckBox(CheckBox checkBox)
        {
            if (checkBox != null)
            {
                checkBox.Size = checkBox.PreferredSize;
            }
        }

        private void HideRow(Row row)
        {
            _shownRows.Remove(row);
            row.Input.Enter -= OnInputEnter;
            if (row.Setting != null && row.Setting.Description != null)
            {
                SetToolTip(row, null);
            }
            if (row.SettingInput != null)
            {
                _source.Release(row.SettingInput);
                row.Name.Dispose();
                row.RequiredMark.Dispose();
            }
            if (row.Check != null)
            {
                row.Check.Enter -= OnInputEnter;
                _toolTip.SetToolTip(row.Check, null);
                _content.Controls.Remove(row.Check);
                row.Check.Dispose();
            }
            // 設定の入力欄がすでに破棄されていても、画面からは取り除く。
            _content.Controls.Remove(row.Input);
            row.Input.Dispose();
            row.SettingInput = null;
            row.Input = null;
            row.Check = null;
            row.Name = null;
            row.RequiredMark = null;
        }

        private void CommitPendingInputs(IEnumerable<Row> rows)
        {
            foreach (SettingInput input in rows.Select(r => r.SettingInput).Where(i => i != null).ToList())
            {
                _source.CommitPendingInput(input);
            }
        }

        private void UpdateMarks(Row row)
        {
            if (row.Setting != null)
            {
                SettingState state = _source.GetState(row.Place);
                // 無効な設定は未入力でもエラーにならないため、必須として見せない。
                row.RequiredMark.Visible = state.IsEnabled && state.IsRequired;
                if (row.Check != null)
                {
                    row.Check.Checked = _source.IsSettingChecked(row.Place);
                    row.Check.Enabled = state.IsEnabled;
                }
            }
            else
            {
                ((CheckBox)row.Input).Checked = _source.IsCategoryChecked(row.Category.Name);
            }
        }

        private void SetToolTip(Row row, string text)
        {
            _toolTip.SetToolTip(row.Name, text);
            _toolTip.SetToolTip(row.RequiredMark, text);
            SetToolTip(row.Input, text);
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

        private void EnsureVisible(Row row)
        {
            if (row.Index < _topRow)
            {
                TopRow = row.Index;
                return;
            }
            int top = row.Index;
            int remaining = _content.Height - Spacing * 2 - GetHeight(row);
            while (top > _topRow && remaining >= GetHeight(_rows[top - 1]) + Spacing)
            {
                top--;
                remaining -= GetHeight(_rows[top]) + Spacing;
            }
            if (top > _topRow)
            {
                TopRow = top;
            }
        }

        /// <summary>行が見えるようにスクロールし、その入力欄かチェックボックスを選びます。</summary>
        /// <param name="row">選ぶ行。</param>
        /// <param name="prefersCheck">チェックボックスを優先するなら true。値を入力できない設定では、常にチェックボックスを選びます。</param>
        private void SelectRow(Row row, bool prefersCheck)
        {
            EnsureVisible(row);
            if (row.Input != null)
            {
                bool selectsCheck = row.Check != null && (prefersCheck || !CanInput(row));
                (selectsCheck ? row.Check : row.Input).Select();
            }
        }

        private bool CanInput(Row row)
        {
            return row.Setting == null || _source.GetState(row.Place).CanInput;
        }

        /// <summary>操作できる次の行を返します。なければ null を返します。</summary>
        private Row FindNextRow(int index, int step)
        {
            for (int i = index + step; i >= 0 && i < _rows.Count; i += step)
            {
                Row row = _rows[i];
                if (row.Setting == null || _source.GetState(row.Place).IsEnabled)
                {
                    return row;
                }
            }
            return null;
        }

        /// <summary>設定の行ではチェックボックス、入力欄の順に、次に操作できるものを選びます。</summary>
        private bool SelectNext(Row focused, bool forward)
        {
            // 同じ行の中で移る。
            bool isCheckFocused = focused.Check != null && focused.Check.ContainsFocus;
            if (focused.Check != null && isCheckFocused == forward && (!forward || CanInput(focused)))
            {
                SelectRow(focused, !forward);
                return true;
            }
            Row row = FindNextRow(focused.Index, forward ? 1 : -1);
            if (row == null)
            {
                return false;
            }
            SelectRow(row, forward);
            return true;
        }

        private void OnInputEnter(object sender, EventArgs e)
        {
            // 一部だけ見えている行を操作し始めたら、すべて見えるようにする。
            Row row = _shownRows.FirstOrDefault(r => r.Input == sender || r.Check == sender);
            if (row != null && !_arranging && IsListed(row))
            {
                EnsureVisible(row);
            }
        }

        private void OnScrollBarValueChanged(object sender, EventArgs e)
        {
            TopRow = _scrollBar.Value;
        }

        // ComboBox はホイールで選択が変わるため、一覧をスクロールするつもりの操作で
        // 値を変えてしまわないように、代わりに一覧をスクロールする。
        private void OnComboBoxMouseWheel(object sender, MouseEventArgs e)
        {
            // 開いている選択肢のスクロールは妨げない。
            if (!((ComboBox)sender).DroppedDown)
            {
                ScrollByWheel(e);
            }
        }

        private void ScrollByWheel(MouseEventArgs e)
        {
            // 1行が文字の行より高いため、ほかのアプリで動く量より少なめにする。
            int lines = SystemInformation.MouseWheelScrollLines;
            int rows = lines < 0 ? _scrollBar.LargeChange : Math.Max(1, lines * 2 / 3);
            TopRow = _topRow - Math.Sign(e.Delta) * rows;
            var handled = e as HandledMouseEventArgs;
            if (handled != null)
            {
                handled.Handled = true;
            }
        }

        /// <summary>カテゴリか設定の1行。Control は、見えている間だけ持ちます。</summary>
        private sealed class Row
        {
            /// <summary>設定の行では null。</summary>
            public CategoryDefinition Category { get; set; }

            /// <summary>設定を登録した箇所。カテゴリの行では null。</summary>
            public SettingPlace Place { get; set; }

            /// <summary>カテゴリの行では null。</summary>
            public SettingDefinition Setting
            {
                get { return Place == null ? null : Place.Definition; }
            }

            /// <summary>字下げの段数。</summary>
            public int Level { get; set; }

            /// <summary>並んでいる中での番号。</summary>
            public int Index { get; set; }

            /// <summary>測った高さ。まだ測っていなければ 0。</summary>
            public int Height { get; set; }

            public Label Name { get; set; }

            public Label RequiredMark { get; set; }

            /// <summary>カテゴリの行では null。</summary>
            public SettingInput SettingInput { get; set; }

            /// <summary>設定の入力欄か、カテゴリの CheckBox。</summary>
            public Control Input { get; set; }

            /// <summary>設定のチェックボックス。カテゴリの行と、固定値の設定では null。</summary>
            public CheckBox Check { get; set; }

            public bool ContainsFocus
            {
                get { return Input.ContainsFocus || (Check != null && Check.ContainsFocus); }
            }
        }

        /// <summary>横だけをスクロールする領域。縦のホイールの操作は、一覧のスクロールに使います。</summary>
        private sealed class Viewport : Panel
        {
            public event EventHandler<MouseEventArgs> Wheel;

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                if (Wheel != null)
                {
                    Wheel(this, e);
                }
            }
        }
    }
}
