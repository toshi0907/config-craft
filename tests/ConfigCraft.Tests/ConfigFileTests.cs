using System;
using System.IO;
using System.Linq;
using ConfigCraft.Config;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class ConfigFileTests
    {
        private string _folder;
        private string _path;

        [TestInitialize]
        public void フォルダーを作る()
        {
            _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, "app.txt");
        }

        [TestCleanup]
        public void フォルダーを消す()
        {
            Directory.Delete(_folder, true);
        }

        [TestMethod]
        public void 保存した内容を読み込める()
        {
            ConfigFile.Save(_path, ConfigDocument.Parse("# 説明\nhost=あ,"));

            Assert.AreEqual("# 説明\r\nhost=あ,\r\n", ConfigFile.Load(_path).ToText());

            ConfigFile.Save(_path, ConfigDocument.Parse("host=い,"));

            Assert.AreEqual("host=い,\r\n", ConfigFile.Load(_path).ToText());
            Assert.AreEqual(1, Directory.GetFiles(_folder).Length);
        }

        [TestMethod]
        public void 形式の誤りをファイル名と行番号で通知する()
        {
            File.WriteAllText(_path, "a=1,\nb=2");

            StringAssert.Contains(AssertError(() => ConfigFile.Load(_path)), "2行目: 行末に「,」がありません。");
        }

        [TestMethod]
        public void 読み込めない理由を通知する()
        {
            StringAssert.Contains(AssertError(() => ConfigFile.Load(_path)), "ファイルがありません。");

            // Shift-JIS の「あ」の途中で終わるファイル。
            File.WriteAllBytes(_path, new byte[] { 0x82 });
            StringAssert.Contains(
                AssertError(() => ConfigFile.Load(_path)), "文字コードが UTF-8、Shift-JIS、EUC-JP のどれでもありません。");

            using (File.Open(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                AssertError(() => ConfigFile.Load(_path));
            }

            File.Delete(_path);
            Directory.CreateDirectory(_path);
            AssertError(() => ConfigFile.Load(_path));
        }

        [TestMethod]
        public void 書き込めない理由を通知する()
        {
            ConfigDocument document = ConfigDocument.Parse("a=1,");

            Directory.CreateDirectory(_path);
            AssertError(() => ConfigFile.Save(_path, document));
            // 書きかけのファイルを残さない。
            Assert.AreEqual(0, Directory.GetFiles(_folder).Length);

            Directory.Delete(_path);
            string missing = Path.Combine(Path.Combine(_folder, "none"), "app.txt");
            AssertError(() => ConfigFile.Save(missing, document));
        }

        [TestMethod]
        public void パスの長さが上限に近くても保存できる()
        {
            // 一時ファイルに分かりやすい名前を付けると、保存先より長くなって上限を超える長さ。
            int nameLength = 237 - _folder.Length - 1;
            if (nameLength < 1)
            {
                Assert.Inconclusive("一時フォルダーのパスが長すぎるため、確かめられません。");
            }
            string folder = Path.Combine(_folder, new string('a', nameLength));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "a.txt");

            ConfigFile.Save(path, ConfigDocument.Parse("a=1,"));
            ConfigFile.Save(path, ConfigDocument.Parse("a=2,"));

            Assert.AreEqual("a=2,\r\n", ConfigFile.Load(path).ToText());
            Assert.AreEqual(1, Directory.GetFiles(folder).Length);
        }

        [TestMethod]
        public void UTF8で表せない文字があればファイルを変更しない()
        {
            File.WriteAllText(_path, "a=0,");
            var document = new ConfigDocument();
            // 対になる文字のないサロゲート。
            document.Lines.Add(new EntryLine("a", "\uD800"));

            StringAssert.Contains(AssertError(() => ConfigFile.Save(_path, document)), "UTF-8");

            Assert.AreEqual("a=0,", File.ReadAllText(_path));
        }

        [TestMethod]
        public void 開いた時の文字コードで表せない文字がある設定を通知する()
        {
            // Shift-JIS の「a=あ,」と「b=1,」。
            var bytes = new byte[] { 0x61, 0x3D, 0x82, 0xA0, 0x2C, 0x0D, 0x0A, 0x62, 0x3D, 0x31, 0x2C, 0x0D, 0x0A };
            File.WriteAllBytes(_path, bytes);
            ConfigDocument document = ConfigFile.Load(_path);
            document.Entries.Last().Value = "secret\u00E9";

            string error = AssertError(() => ConfigFile.Save(_path, document));

            StringAssert.Contains(error, "「b」に、ファイルの文字コード（Shift-JIS）で保存できない文字が含まれています。");
            Assert.IsFalse(error.Contains("secret"));
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(_path));
            // 書きかけのファイルを残さない。
            Assert.AreEqual(1, Directory.GetFiles(_folder).Length);
        }

        private static string AssertError(Action action)
        {
            try
            {
                action();
            }
            catch (ConfigFileException ex)
            {
                StringAssert.Contains(ex.Message, "「app.txt」");
                Assert.IsNotNull(ex.InnerException);
                return ex.Message;
            }
            Assert.Fail("ConfigFileException が発生しませんでした。");
            return null;
        }
    }
}
