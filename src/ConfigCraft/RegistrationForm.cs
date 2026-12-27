using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;

namespace ConfigCraft
{
    /// <summary>
    /// 開いた設定ファイルにあり、設定定義ファイル（settings.json）に定義がない設定を、まとめて登録する画面です。
    /// 登録すると画面を閉じ、<see cref="SavedRuleSet"/> で保存した定義を取得できます。
    /// </summary>
    public partial class RegistrationForm : Form
    {
        // 登録できない設定を1度に表示する数。多すぎるとメッセージが画面に収まらない。
        private const int MaxShownErrors = 10;

        // 行がこの数より多ければ、続けて起きた変化をまとめてから入力欄に反映する。
        private const int MaxImmediateRows = 500;

        private const int TypeColumn = 2;
        private const int CategoryColumn = 3;

        private readonly string _folder;
        private readonly UnregisteredSettings _settings;
        private readonly IFileDialogs _dialogs;
        private readonly CategoryChoice[] _categoryChoices;
        private readonly Dictionary<CategoryDraft, CategoryChoice> _choicesByCategory;

        // 一覧や入力欄を、ユーザーの操作によらずに変えている間は true。
        private bool _updating;

        // 選んだ行などが変わり、入力欄を後でまとめて表示し直すことにしていれば true。
        private bool _showsSelectionLater;

        /// <param name="folder">定義ファイルを置いたフォルダー。</param>
        /// <param name="settings">フォルダーから読み込んだ定義にない設定。</param>
        /// <param name="dialogs">エラーの表示。</param>
        public RegistrationForm(string folder, UnregisteredSettings settings, IFileDialogs dialogs)
        {
            if (folder == null)
            {
                throw new ArgumentNullException("folder");
            }
            if (settings == null)
            {
                throw new ArgumentNullException("settings");
            }
            if (dialogs == null)
            {
                throw new ArgumentNullException("dialogs");
            }
            _folder = folder;
            _settings = settings;
            _dialogs = dialogs;
            _categoryChoices = CategoryChoice.CreateAll(settings.Categories);
            _choicesByCategory = _categoryChoices.Where(c => c.Category != null).ToDictionary(c => c.Category);
            InitializeComponent();
            _typeComboBox.Items.AddRange(SettingsEditorForm.TypeNames);
            _categoryComboBox.SetChoices(_categoryChoices, null);
            ShowSettings();
            // 一覧から操作を始められるようにする。
            ActiveControl = _listView;
        }

        /// <summary>保存した定義と依存関係。登録していなければ null。</summary>
        public DependencyRuleSet SavedRuleSet { get; private set; }

        /// <summary>
        /// チェックを付けた設定を登録します。値が種類に合わないか、キーが重なる設定があれば、理由を表示してその行を選び、何も登録しません。
        /// </summary>
        /// <returns>登録できれば true。</returns>
        public bool Register()
        {
            List<ListViewItem> rows = GetCheckedRows().ToList();
            if (rows.Count == 0)
            {
                return false;
            }
            var errors = rows
                .Select(r => new { Row = r, Error = GetSetting(r).Validate() })
                .Where(e => e.Error != null)
                .ToList();
            if (errors.Count > 0)
            {
                string message = "値が種類に合わないため登録できません。種類を変えるか、「登録する」のチェックを外してください。"
                    + Environment.NewLine + Environment.NewLine
                    + string.Join(
                        Environment.NewLine,
                        errors.Take(MaxShownErrors).Select(e => GetSetting(e.Row).Key + ": " + e.Error));
                if (errors.Count > MaxShownErrors)
                {
                    message += Environment.NewLine + string.Format("ほか {0} 件", errors.Count - MaxShownErrors);
                }
                // 続けてまとめて直せるようにする。
                SelectRows(errors.Select(e => e.Row));
                _dialogs.ShowError(this, message);
                return false;
            }
            try
            {
                DefinitionUpdate update = DefinitionFiles.PrepareUpdate(
                    _folder,
                    _settings.Definitions,
                    _settings.CreateDefinitions(rows.Select(GetSetting)),
                    NameChanges.None);
                update.Save();
                SavedRuleSet = update.RuleSet;
            }
            catch (DefinitionDraftException ex)
            {
                SelectRows(rows.Where(r => GetSetting(r) == ex.Item));
                _dialogs.ShowError(this, ex.Message + Environment.NewLine
                    + "同じキーの設定は、種類をすべて fixed にするか、1つだけに「登録する」のチェックを付けてください。");
                return false;
            }
            catch (DefinitionFileException ex)
            {
                _dialogs.ShowError(this, ex.Message);
                return false;
            }
            return true;
        }

        private static UnregisteredSetting GetSetting(ListViewItem row)
        {
            return (UnregisteredSetting)row.Tag;
        }

        private IEnumerable<ListViewItem> Rows
        {
            // 画面を表示する時、一覧は行を1行ずつ追加し、その途中で ItemChecked を発生させる。
            // この時、まだ追加していない行は null になる。
            get { return _listView.Items.Cast<ListViewItem>().Where(r => r != null); }
        }

        private IEnumerable<ListViewItem> GetCheckedRows()
        {
            return Rows.Where(r => r.Checked);
        }

        private List<ListViewItem> GetSelectedRows()
        {
            return _listView.SelectedItems.Cast<ListViewItem>().ToList();
        }

        private void ShowSettings()
        {
            Change(() =>
            {
                var rows = new List<ListViewItem>();
                foreach (UnregisteredSetting setting in _settings.Items)
                {
                    var row = new ListViewItem(new[] { setting.Key, setting.Value, string.Empty, string.Empty })
                    {
                        Checked = true,
                        Tag = setting
                    };
                    UpdateRow(row);
                    rows.Add(row);
                }
                _listView.Items.AddRange(rows.ToArray());
            });
        }

        private void UpdateRow(ListViewItem row)
        {
            UnregisteredSetting setting = GetSetting(row);
            row.SubItems[TypeColumn].Text = SettingsEditorForm.TypeNames[(int)setting.Type];
            row.SubItems[CategoryColumn].Text = GetChoice(setting.Category).ToString();
        }

        private CategoryChoice GetChoice(CategoryDraft category)
        {
            // 先頭は「（なし）」。
            return category == null ? _categoryChoices[0] : _choicesByCategory[category];
        }

        private void SelectRows(IEnumerable<ListViewItem> rows)
        {
            var selected = new HashSet<ListViewItem>(rows);
            Change(() =>
            {
                foreach (ListViewItem row in Rows)
                {
                    row.Selected = selected.Contains(row);
                }
            });
            ListViewItem first = Rows.FirstOrDefault(selected.Contains);
            if (first != null)
            {
                first.EnsureVisible();
            }
        }

        /// <summary>選んでいるすべての行を変えます。入力欄を表示し直すための変更は無視します。</summary>
        private void EditSelectedRows(Action<ListViewItem> edit)
        {
            if (!_updating)
            {
                Change(() => GetSelectedRows().ForEach(edit));
            }
        }

        /// <summary>一覧をまとめて変え、終わってから入力欄に1度だけ反映します。</summary>
        private void Change(Action change)
        {
            _updating = true;
            _listView.BeginUpdate();
            try
            {
                change();
                ShowSelection();
            }
            finally
            {
                _listView.EndUpdate();
                _updating = false;
            }
        }

        /// <summary>選んでいる行に共通する内容を入力欄に表示します。行によって違えば、選んでいない状態にします。</summary>
        private void ShowSelection()
        {
            List<ListViewItem> rows = GetSelectedRows();
            List<bool> checks = rows.Select(r => r.Checked).Distinct().ToList();
            List<SettingType> types = rows.Select(r => GetSetting(r).Type).Distinct().ToList();
            List<CategoryDraft> categories = rows.Select(r => GetSetting(r).Category).Distinct().ToList();

            _editPanel.Enabled = rows.Count > 0;
            _registerCheckBox.CheckState = checks.Count > 1 ? CheckState.Indeterminate
                : checks.Count == 1 && checks[0] ? CheckState.Checked
                : CheckState.Unchecked;
            _typeComboBox.SelectedIndex = types.Count == 1 ? (int)types[0] : -1;
            _categoryComboBox.SelectChoice(categories.Count == 1 ? GetChoice(categories[0]) : null);

            int checkedCount = GetCheckedRows().Count();
            _countLabel.Text = string.Format(
                "全 {0} 件　登録する: {1} 件　選んだ行: {2} 件", _listView.Items.Count, checkedCount, rows.Count);
            _registerButton.Enabled = checkedCount > 0;
        }

        private void OnListViewChanged(object sender, EventArgs e)
        {
            if (_updating)
            {
                return;
            }
            if (_listView.Items.Count <= MaxImmediateRows || !IsHandleCreated)
            {
                ShowChangedSelection();
            }
            else if (!_showsSelectionLater)
            {
                // 複数の行を選んだ時や画面を表示する時は、1行ごとに呼び出される。
                _showsSelectionLater = true;
                BeginInvoke(new Action(() =>
                {
                    _showsSelectionLater = false;
                    if (!IsDisposed)
                    {
                        ShowChangedSelection();
                    }
                }));
            }
        }

        /// <summary>一覧は描き直さず、入力欄だけを表示し直します。</summary>
        private void ShowChangedSelection()
        {
            _updating = true;
            try
            {
                ShowSelection();
            }
            finally
            {
                _updating = false;
            }
        }

        private void OnListViewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyData == (Keys.Control | Keys.A))
            {
                SelectRows(Rows);
                e.Handled = true;
            }
        }

        private void OnSelectAllButtonClick(object sender, EventArgs e)
        {
            SelectRows(Rows);
        }

        private void OnRegisterCheckBoxCheckStateChanged(object sender, EventArgs e)
        {
            // 違いがある状態からチェックを外した時は、Checked が変わらない。
            bool isChecked = _registerCheckBox.Checked;
            EditSelectedRows(r => r.Checked = isChecked);
        }

        private void OnTypeComboBoxSelectedIndexChanged(object sender, EventArgs e)
        {
            var type = (SettingType)_typeComboBox.SelectedIndex;
            EditSelectedRows(r =>
            {
                GetSetting(r).Type = type;
                UpdateRow(r);
            });
        }

        private void OnCategoryComboBoxSelectedIndexChanged(object sender, EventArgs e)
        {
            var choice = (CategoryChoice)_categoryComboBox.SelectedItem;
            EditSelectedRows(r =>
            {
                GetSetting(r).Category = choice.Category;
                UpdateRow(r);
            });
        }

        private void OnRegisterButtonClick(object sender, EventArgs e)
        {
            if (Register())
            {
                DialogResult = DialogResult.OK;
                Close();
            }
        }
    }
}
