using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Config;
using ConfigCraft.Controls;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class SettingInputGroupTests
    {
        private SettingInputGroup _group;

        // CreateUnsettled で作った状態で、値を変え続ける代入を行うかどうか。
        private bool _reassigns;

        [TestCleanup]
        public void Cleanup()
        {
            _group.Dispose();
        }

        [TestMethod]
        public void 値を変えると別のControlの有効と無効が切り替わる()
        {
            Create("host=x,\ntls=0,", @"{""target"":""host"",""disable"":true,""when"":{""key"":""tls"",""equals"":1}}");
            Control host = _group.Find("host").Control;
            Assert.IsTrue(host.Enabled);

            CheckTls(true);
            Assert.IsFalse(host.Enabled);
            Assert.AreEqual("x", host.Text);
            Assert.IsFalse(_group.CreateDocument().Entries.Any(e => e.Key == "host"));

            CheckTls(false);
            Assert.IsTrue(host.Enabled);
            Assert.AreEqual("x", host.Text);
        }

        [TestMethod]
        public void 値の反映中に別のControlを破棄しても反映を続ける()
        {
            Create("host=x,\ntls=0,", @"{""target"":""host"",""value"":""auto"",""when"":{""key"":""tls"",""equals"":1}}");
            SettingInput host = _group.Find("host");
            SettingInput mode = _group.Find("mode");
            host.ValueChanged += (sender, e) =>
            {
                _group.Release(mode);
                _group.Release(host);
            };

            CheckTls(true);

            Assert.IsTrue(_group.CanSave);
            Assert.AreNotSame(mode, _group.Find("mode"));
            Assert.AreNotSame(host, _group.Find("host"));
            Assert.AreEqual("auto", _group.Find("host").Value);
        }

        [TestMethod]
        public void 値を変えると別のControlが必須になる()
        {
            Create("", @"{""target"":""host"",""require"":true,""when"":{""key"":""tls"",""equals"":1}}");
            Assert.IsNull(_group.GetError("host"));

            CheckTls(true);
            Assert.IsNotNull(_group.GetError("host"));
            Assert.IsTrue(_group.CanSave);

            _group.Find("host").Control.Text = "x";
            Assert.IsNull(_group.GetError("host"));
        }

        [TestMethod]
        public void 値を変えると別のControlの選択肢が変わる()
        {
            Create("", @"{""target"":""mode"",""options"":[""safe"",""off""],""when"":{""key"":""tls"",""equals"":1}}");
            var mode = (ComboBox)_group.Find("mode").Control;

            CheckTls(true);
            CollectionAssert.AreEqual(new[] { "safe", "off" }, mode.Items);
            Assert.AreEqual("fast", _group.Find("mode").Value);
            Assert.IsNotNull(_group.GetError("mode"));
            Assert.IsFalse(_group.CanSave);

            mode.SelectedItem = "off";
            Assert.IsNull(_group.GetError("mode"));
            Assert.IsTrue(_group.CanSave);

            mode.SelectedItem = "safe";
            CheckTls(false);
            CollectionAssert.AreEqual(new[] { "fast", "safe" }, mode.Items);
            Assert.AreEqual("safe", mode.SelectedItem);
        }

        [TestMethod]
        public void 値を変えると別のControlの範囲と値が変わる()
        {
            Create("", @"{""target"":""level"",""min"":3,""value"":4,""when"":{""key"":""tls"",""equals"":1}}");
            var level = (NumericUpDown)_group.Find("level").Control;

            CheckTls(true);

            Assert.AreEqual(3m, level.Minimum);
            Assert.AreEqual(4m, level.Value);
            Assert.AreEqual("4", _group.Find("level").Value);
        }

        [TestMethod]
        public void 開いた時の値に依存関係を反映する()
        {
            Create(
                "tls=1,\nlevel=2,",
                @"{""target"":""host"",""disable"":true,""when"":{""key"":""tls"",""equals"":1}},
                  {""target"":""level"",""value"":4,""when"":{""key"":""tls"",""equals"":1}}");

            Assert.IsFalse(_group.Find("host").Control.Enabled);
            Assert.AreEqual("2", _group.Find("level").Value);
        }

        [TestMethod]
        public void 入力途中の数字を失わず自動設定を優先する()
        {
            Create("", @"{""target"":""level"",""value"":4,""when"":{""key"":""tls"",""equals"":1}}");
            Control levelText = _group.Find("level").Control.Controls.OfType<TextBox>().Single();
            Control sizeText = _group.Find("size").Control.Controls.OfType<TextBox>().Single();

            levelText.Text = "7";
            sizeText.Text = "8";
            CheckTls(true);
            Assert.AreEqual("4", _group.Find("level").Value);
            Assert.AreEqual("8", _group.Find("size").Value);

            sizeText.Text = "9";
            Assert.AreEqual("9", _group.CreateDocument().Entries.Single(e => e.Key == "size").Value);
        }

        [TestMethod]
        public void 保存時に確定した数字による自動設定を失わない()
        {
            Create("", @"{""target"":""size"",""value"":4,""when"":{""key"":""level"",""equals"":7}}");
            _group.Find("level").Control.Controls.OfType<TextBox>().Single().Text = "7";

            ConfigDocument document = _group.CreateDocument();

            Assert.AreEqual("7", document.Entries.Single(e => e.Key == "level").Value);
            Assert.AreEqual("4", document.Entries.Single(e => e.Key == "size").Value);
            Assert.AreEqual("4", _group.Find("size").Value);
        }

        [TestMethod]
        public void 自動設定の反映中に保存可否を調べても値が戻らない()
        {
            Create("", @"{""target"":""level"",""value"":4,""when"":{""key"":""tls"",""equals"":1}},
                  {""target"":""size"",""value"":5,""when"":{""key"":""tls"",""equals"":1}}");
            string savedSize = null;
            _group.Find("level").ValueChanged += (sender, e) =>
            {
                Assert.IsTrue(_group.CanSave);
                savedSize = _group.CreateDocument().Entries.Single(entry => entry.Key == "size").Value;
            };

            CheckTls(true);

            Assert.AreEqual("5", savedSize);
            Assert.AreEqual("5", _group.Find("size").Value);
        }

        [TestMethod]
        public void 入力途中の数字が確定した通知の中でも新しい値を保存する()
        {
            Create("", @"{""target"":""size"",""value"":4,""when"":{""key"":""level"",""equals"":7}}");
            ConfigDocument saved = null;
            _group.Find("level").ValueChanged += (sender, e) => saved = _group.CreateDocument();
            _group.Find("level").Control.Controls.OfType<TextBox>().Single().Text = "7";

            Assert.IsTrue(_group.CanSave);

            Assert.AreEqual("7", saved.Entries.Single(e => e.Key == "level").Value);
            Assert.AreEqual("4", saved.Entries.Single(e => e.Key == "size").Value);
        }

        [TestMethod]
        public void 自動設定の反映中に代入された値を失わない()
        {
            Create("", @"{""target"":""level"",""value"":4,""when"":{""key"":""tls"",""equals"":1}},
                  {""target"":""host"",""disable"":true,""when"":{""key"":""size"",""equals"":9}}");
            _group.Find("level").ValueChanged += (sender, e) => _group.Find("size").Value = "9";

            CheckTls(true);

            Assert.AreEqual("4", _group.Find("level").Value);
            Assert.AreEqual("9", _group.Find("size").Value);
            Assert.AreEqual("9", _group.CreateDocument().Entries.Single(e => e.Key == "size").Value);
            Assert.IsFalse(_group.Find("host").Control.Enabled);
        }

        [TestMethod]
        public void 自動設定の反映中に入力途中になった数字を失わない()
        {
            Create("", @"{""target"":""level"",""value"":4,""when"":{""key"":""tls"",""equals"":1}}");
            Control sizeText = _group.Find("size").Control.Controls.OfType<TextBox>().Single();
            _group.Find("level").ValueChanged += (sender, e) => sizeText.Text = "9";

            CheckTls(true);

            Assert.AreEqual("9", _group.Find("size").Value);
            Assert.AreEqual("9", _group.CreateDocument().Entries.Single(e => e.Key == "size").Value);
        }

        [TestMethod]
        public void 自動設定の反映中に入力途中になった数字も保存する()
        {
            Create("", @"{""target"":""level"",""value"":4,""when"":{""key"":""tls"",""equals"":1}}");
            Control sizeText = _group.Find("size").Control.Controls.OfType<TextBox>().Single();
            ConfigDocument saved = null;
            _group.Find("level").ValueChanged += (sender, e) =>
            {
                sizeText.Text = "9";
                saved = _group.CreateDocument();
            };

            CheckTls(true);

            Assert.AreEqual("9", saved.Entries.Single(e => e.Key == "size").Value);
        }

        [TestMethod]
        public void 自動設定と代入が変え合う場合は例外にする()
        {
            CreateUnsettled();

            using (var preview = new PreviewPanel { Source = _group })
            {
                try
                {
                    CheckTls(true);
                }
                catch (InvalidOperationException)
                {
                    // 値が決まっていないので、プレビューに保存する内容は表示しない。
                    StringAssert.StartsWith(preview.Text, "設定の値を反映できなかった");
                    return;
                }
            }
            Assert.Fail("InvalidOperationException が発生しませんでした。");
        }

        [TestMethod]
        public void プレビューの更新で例外が出ても値が決まらない例外を伝える()
        {
            CreateUnsettled();

            using (var preview = new PreviewPanel { Source = _group })
            using (var otherPreview = new PreviewPanel { Source = _group })
            {
                bool notified = false;
                preview.TextChanged += (sender, e) =>
                {
                    notified = true;
                    throw new NotSupportedException();
                };
                try
                {
                    CheckTls(true);
                }
                catch (InvalidOperationException)
                {
                    Assert.IsTrue(notified);
                    StringAssert.StartsWith(otherPreview.Text, "設定の値を反映できなかった");
                    return;
                }
            }
            Assert.Fail("InvalidOperationException が発生しませんでした。");
        }

        [TestMethod]
        public void 値が決まらない例外の通知の中で変えた値をプレビューに反映する()
        {
            CreateUnsettled();

            using (var preview = new PreviewPanel { Source = _group })
            {
                bool edited = false;
                preview.TextChanged += (sender, e) =>
                {
                    if (!edited)
                    {
                        edited = true;
                        _reassigns = false;
                        _group.Find("host").Value = "x";
                    }
                };
                try
                {
                    CheckTls(true);
                }
                catch (InvalidOperationException)
                {
                    StringAssert.Contains(preview.Text, "host=x,");
                    Assert.AreEqual(_group.CreatePreviewText(), preview.Text);
                    return;
                }
            }
            Assert.Fail("InvalidOperationException が発生しませんでした。");
        }

        [TestMethod]
        public void 値が変わらないまま反映し直せた時もプレビューを戻す()
        {
            Create("host=x,", "");
            Control host = _group.Find("host").Control;
            host.Enabled = false;
            bool failed = false;
            host.EnabledChanged += (sender, e) =>
            {
                if (!failed)
                {
                    failed = true;
                    throw new NotSupportedException();
                }
            };

            using (var throwingPreview = new PreviewPanel { Source = _group })
            using (var preview = new PreviewPanel { Source = _group })
            {
                throwingPreview.TextChanged += (sender, e) => { throw new NotSupportedException(); };
                string before = preview.Text;
                try
                {
                    bool canSave = _group.CanSave;
                    Assert.Fail("NotSupportedException が発生しませんでした。");
                }
                catch (NotSupportedException)
                {
                    StringAssert.StartsWith(preview.Text, "設定の値を反映できなかった");
                }

                Assert.IsTrue(_group.CanSave);
                Assert.AreEqual(before, preview.Text);
            }
        }

        [TestMethod]
        public void 値が変わった後に反映し直せた時もすべてのプレビューを戻す()
        {
            CreateUnsettled();

            using (var throwingPreview = new PreviewPanel { Source = _group })
            using (var preview = new PreviewPanel { Source = _group })
            {
                throwingPreview.TextChanged += (sender, e) => { throw new NotSupportedException(); };
                try
                {
                    CheckTls(true);
                    Assert.Fail("InvalidOperationException が発生しませんでした。");
                }
                catch (InvalidOperationException)
                {
                    StringAssert.StartsWith(preview.Text, "設定の値を反映できなかった");
                }

                _reassigns = false;
                Assert.IsTrue(_group.CanSave);
                Assert.AreEqual(_group.CreateDocument().ToText(), preview.Text);
            }
        }

        [TestMethod]
        public void 反映の途中で例外が出ても自動設定した値を失わない()
        {
            Create("size=2,\nlevel=0,", @"{""target"":""size"",""value"":4,""when"":{""key"":""level"",""equals"":7}}");
            Control level = _group.Find("level").Control;
            bool fails = true;
            level.EnabledChanged += (sender, e) =>
            {
                if (level.Enabled && fails)
                {
                    fails = false;
                    throw new NotSupportedException();
                }
            };
            level.Enabled = false;

            try
            {
                _group.Find("level").Value = "7";
                Assert.Fail("NotSupportedException が発生しませんでした。");
            }
            catch (NotSupportedException)
            {
            }

            ConfigDocument document = _group.CreateDocument();
            Assert.AreEqual("7", document.Entries.Single(e => e.Key == "level").Value);
            Assert.AreEqual("4", document.Entries.Single(e => e.Key == "size").Value);
        }

        [TestMethod]
        public void 定義の反映で例外が出ても自動設定した値を失わない()
        {
            Create("tls=0,\nmode=fast,", @"{""target"":""mode"",""options"":[""off"",""fast""],""value"":""off"",
                                     ""when"":{""key"":""tls"",""equals"":1}}");
            var mode = (ComboBox)_group.Find("mode").Control;
            // 選択肢の並びが変わるため、値の自動設定より前の、定義の反映で発生する。
            ThrowOnce(handler => mode.SelectedIndexChanged += handler);

            AssertCheckTlsFails();

            Assert.AreEqual("off", _group.CreateDocument().Entries.Single(e => e.Key == "mode").Value);
        }

        [TestMethod]
        public void 値が決まらずに終わっても最後に決まった値を保つ()
        {
            CreateUnsettled();
            try
            {
                CheckTls(true);
                Assert.Fail("InvalidOperationException が発生しませんでした。");
            }
            catch (InvalidOperationException)
            {
            }
            _reassigns = false;

            // level に 7 を代入した後、依存関係が最後に 4 を設定している。
            Assert.AreEqual("4", _group.Find("level").Value);
            Assert.AreEqual("4", _group.CreateDocument().Entries.Single(e => e.Key == "level").Value);
        }

        [TestMethod]
        public void 途中で終わった値の表示をやり直す()
        {
            Create("tls=0,\nmode=fast,", @"{""target"":""mode"",""value"":""safe"",""when"":{""key"":""tls"",""equals"":1}}");
            var mode = (ComboBox)_group.Find("mode").Control;
            bool interrupted = false;
            mode.SelectedIndexChanged += (sender, e) =>
            {
                if (!interrupted)
                {
                    interrupted = true;
                    mode.Items.Clear();
                    throw new NotSupportedException();
                }
            };

            AssertCheckTlsFails();
            Assert.IsTrue(_group.CanSave);

            CollectionAssert.AreEqual(new[] { "fast", "safe" }, mode.Items);
            Assert.AreEqual("safe", mode.SelectedItem);
            Assert.AreEqual("safe", _group.Find("mode").Value);
        }

        [TestMethod]
        public void 途中で終わった定義の反映をやり直す()
        {
            Create("tls=0,\nmode=fast,", @"{""target"":""mode"",""options"":[""fast"",""off""],
                                     ""when"":{""key"":""tls"",""equals"":1}}");
            var mode = (ComboBox)_group.Find("mode").Control;
            // 定義の反映の中で発生するイベントで選択肢を消し、反映が途中で終わった状態を作る。
            // SelectedIndexChanged は、選択肢を加えた後に、元の値を選び直した時に発生する。
            bool interrupted = false;
            mode.SelectedIndexChanged += (sender, e) =>
            {
                if (!interrupted)
                {
                    interrupted = true;
                    mode.Items.Clear();
                    throw new NotSupportedException();
                }
            };

            AssertCheckTlsFails();
            Assert.IsTrue(_group.CanSave);

            CollectionAssert.AreEqual(new[] { "fast", "off" }, mode.Items);
            Assert.AreEqual("fast", mode.SelectedItem);
        }

        [TestMethod]
        public void 反映の途中で例外が出ても残りのControlに反映する()
        {
            CreateWithFailingCondition();
            // mode は host より後に反映する。
            _group.Find("host").Control.EnabledChanged += (sender, e) => { throw new NotSupportedException(); };
            Assert.IsTrue(_group.Find("mode").Control.Enabled);

            AssertCheckTlsFails();

            Assert.IsFalse(_group.Find("mode").Control.Enabled);
        }

        [TestMethod]
        public void 反映の途中で条件が評価できなくなっても自動設定した値を失わない()
        {
            FailingCondition failing = CreateWithFailingCondition();
            _group.Find("host").Control.EnabledChanged += (sender, e) => failing.FailsNext = true;

            // 条件は反映する前にすべて評価しているため、反映は影響を受けない。
            CheckTls(true);

            Assert.IsTrue(failing.FailsNext);
            Assert.AreEqual("4", _group.CreateDocument().Entries.Single(e => e.Key == "size").Value);
        }

        [TestMethod]
        public void 値とカテゴリをまとめて評価する途中で例外が出ても自動設定した値を失わない()
        {
            // 条件を評価する何回目で例外が出ても、やり直した結果は変わらない。
            for (int skips = 0; skips < 10; skips++)
            {
                FailingCondition failing = CreateWithFailingCondition();
                failing.FailsNext = true;
                AssertThrowsArgumentException(() => CheckTls(true));

                // まだ評価していない tls と、カテゴリのチェックをまとめて評価させる。
                failing.Skips = skips;
                failing.FailsNext = true;
                try
                {
                    _group.SetCategoryChecked("分類", false);
                }
                catch (ArgumentException)
                {
                }
                failing.FailsNext = false;

                ConfigDocument document = _group.CreateDocument();
                Assert.AreEqual("1", document.Entries.Single(e => e.Key == "tls").Value);
                Assert.AreEqual("4", document.Entries.Single(e => e.Key == "size").Value, skips.ToString());
                Assert.IsFalse(_group.Find("mode").Control.Enabled);
                _group.Dispose();
            }
        }

        [TestMethod]
        public void 評価の途中で例外が出た変更をやり直す()
        {
            FailingCondition failing = CreateWithFailingCondition();
            failing.FailsNext = true;

            AssertThrowsArgumentException(() => CheckTls(true));
            StringAssert.StartsWith(_group.CreatePreviewText(), "設定の値を反映できなかった");

            ConfigDocument document = _group.CreateDocument();
            Assert.AreEqual("1", document.Entries.Single(e => e.Key == "tls").Value);
            Assert.AreEqual("4", document.Entries.Single(e => e.Key == "size").Value);
        }

        [TestMethod]
        public void 反映で複数の例外が出たら最初の例外を伝える()
        {
            Create("", @"{""target"":""host"",""disable"":true,""when"":{""key"":""tls"",""equals"":1}},
                  {""target"":""level"",""value"":4,""when"":{""key"":""tls"",""equals"":1}}");
            ThrowOnce(handler => _group.Find("host").Control.EnabledChanged += handler);
            _group.Find("level").ValueChanged += (sender, e) =>
            {
                // 反映し直させて、2回目の反映でも例外を出す。
                _group.Find("size").Value = "9";
                _group.Find("host").Control.Enabled = true;
                _group.Find("host").Control.EnabledChanged += (s, args) => { throw new ArgumentException(); };
            };

            AssertCheckTlsFails();
        }

        [TestMethod]
        public void 途中で例外が出た反映の中では保存できない()
        {
            Create("", @"{""target"":""host"",""disable"":true,""when"":{""key"":""tls"",""equals"":1}},
                  {""target"":""level"",""value"":4,""when"":{""key"":""tls"",""equals"":1}}");
            ThrowOnce(handler => _group.Find("host").Control.EnabledChanged += handler);
            bool? canSave = null;
            _group.Find("level").ValueChanged += (sender, e) => canSave = _group.CanSave;

            AssertCheckTlsFails();

            Assert.AreEqual(false, canSave);
            Assert.IsTrue(_group.CanSave);
        }

        [TestMethod]
        public void プレビューの更新中の変更で反映に失敗したら保存できない()
        {
            Assert.IsFalse(RecoverWithFailingEdit(() => _group.CanSave));
            _group.Dispose();

            try
            {
                RecoverWithFailingEdit(() => _group.CreateDocument() != null);
            }
            catch (InvalidOperationException)
            {
                return;
            }
            Assert.Fail("InvalidOperationException が発生しませんでした。");
        }

        [TestMethod]
        public void 入力中の文字の末尾の空白を消さない()
        {
            Create("", "");
            Control host = _group.Find("host").Control;

            host.Text = "a ";

            Assert.AreEqual("a ", host.Text);
        }

        [TestMethod]
        public void 反映できなかった変更があれば変更ありとして扱う()
        {
            FailingCondition failing = CreateWithFailingCondition();
            Assert.IsFalse(_group.IsModified);

            failing.FailsNext = true;
            AssertThrowsArgumentException(() => CheckTls(true));
            Assert.IsTrue(_group.IsModified);

            CheckTls(false);
            Assert.IsFalse(_group.IsModified);
        }

        /// <summary>tls を 1 にすると、自動設定と代入が互いに値を変え続ける状態を作ります。</summary>
        private void CreateUnsettled()
        {
            Create("", @"{""target"":""level"",""value"":4,""when"":{""key"":""size"",""equals"":9}},
                  {""target"":""level"",""value"":4,""when"":{""key"":""tls"",""equals"":1}},
                  {""target"":""size"",""value"":9,""when"":{""key"":""level"",""equals"":7}},
                  {""target"":""size"",""value"":0,""when"":{""key"":""level"",""equals"":4}}");
            SettingInput level = _group.Find("level");
            _reassigns = true;
            level.ValueChanged += (sender, e) =>
            {
                if (_reassigns)
                {
                    level.Value = "7";
                }
            };
        }

        /// <summary>
        /// 1度失敗した反映を save でやり直させ、その時のプレビューの更新中に、反映に失敗する変更を行います。
        /// </summary>
        private bool RecoverWithFailingEdit(Func<bool> save)
        {
            Create("host=x,", "");
            Control host = _group.Find("host").Control;
            host.Enabled = false;
            bool fails = true;
            host.EnabledChanged += (sender, e) =>
            {
                if (host.Enabled && fails)
                {
                    fails = false;
                    throw new NotSupportedException();
                }
            };

            using (var preview = new PreviewPanel { Source = _group })
            {
                try
                {
                    save();
                    Assert.Fail("NotSupportedException が発生しませんでした。");
                }
                catch (NotSupportedException)
                {
                }

                bool edited = false;
                preview.TextChanged += (sender, e) =>
                {
                    if (!edited)
                    {
                        edited = true;
                        host.Enabled = false;
                        fails = true;
                        _group.Find("host").Value = "y";
                    }
                };
                return save();
            }
        }

        /// <summary>1度だけ NotSupportedException を出す処理を、イベントに登録します。</summary>
        private static void ThrowOnce(Action<EventHandler> subscribe)
        {
            bool thrown = false;
            subscribe((sender, e) =>
            {
                if (!thrown)
                {
                    thrown = true;
                    throw new NotSupportedException();
                }
            });
        }

        private void AssertCheckTlsFails()
        {
            try
            {
                CheckTls(true);
            }
            catch (NotSupportedException)
            {
                return;
            }
            Assert.Fail("NotSupportedException が発生しませんでした。");
        }

        private void CheckTls(bool isChecked)
        {
            ((CheckBox)_group.Find("tls").Control).CheckState =
                isChecked ? CheckState.Checked : CheckState.Unchecked;
        }

        private void Create(string config, string dependencies)
        {
            var definitions = new SettingDefinitions(new SettingDefinition[]
            {
                new FlagDefinition("tls"),
                new TextDefinition("host"),
                new NumberDefinition("level", 0, 10),
                new NumberDefinition("size", 0, 10),
                new ChoiceDefinition("mode", new[] { "fast", "safe" })
            });
            _group = new SettingInputGroup(
                DependencyFile.Parse(@"{""dependencies"":[" + dependencies + "]}", definitions),
                ConfigDocument.Parse(config));
        }

        /// <summary>
        /// tls を 1 にすると host と mode を無効にして size に 4 を設定し、size の無効を判定する条件が例外を出せる状態を作ります。
        /// </summary>
        private FailingCondition CreateWithFailingCondition()
        {
            var tls = new FlagDefinition("tls");
            var host = new TextDefinition("host");
            var size = new NumberDefinition("size", 0, 10);
            var mode = new ChoiceDefinition("mode", new[] { "fast", "safe" });
            var tlsOn = new ComparisonCondition(tls, ComparisonOperator.Equal, "1");
            var failing = new FailingCondition(tls);
            _group = new SettingInputGroup(
                new DependencyRuleSet(new SettingDefinitions(
                    new SettingDefinition[] { tls, host, size, mode },
                    new[] { new CategoryDefinition("分類", new[] { "mode" }) }), new[]
                {
                    new DependencyRule(host, tlsOn, disables: true),
                    new DependencyRule(size, tlsOn, assignedValue: "4"),
                    new DependencyRule(size, failing, disables: true),
                    new DependencyRule(mode, tlsOn, disables: true)
                }),
                ConfigDocument.Parse(""));
            return failing;
        }

        private static void AssertThrowsArgumentException(Action action)
        {
            try
            {
                action();
            }
            catch (ArgumentException)
            {
                return;
            }
            Assert.Fail("ArgumentException が発生しませんでした。");
        }

        /// <summary>FailsNext を true にすると1度だけ例外を出し、それ以外は成立しない条件。</summary>
        private sealed class FailingCondition : DependencyCondition
        {
            private readonly SettingDefinition _definition;

            public FailingCondition(SettingDefinition definition)
            {
                _definition = definition;
            }

            public bool FailsNext { get; set; }

            /// <summary>例外を出す前に、通常どおり評価する回数。</summary>
            public int Skips { get; set; }

            public override IEnumerable<SettingDefinition> ReferencedDefinitions
            {
                get { return new[] { _definition }; }
            }

            public override bool IsSatisfied(Func<string, string> getValue)
            {
                if (FailsNext && Skips-- <= 0)
                {
                    FailsNext = false;
                    throw new ArgumentException();
                }
                return false;
            }
        }
    }
}
