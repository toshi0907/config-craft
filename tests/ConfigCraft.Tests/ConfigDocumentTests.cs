using System;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Config;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class ConfigDocumentTests
    {
        [TestMethod]
        public void コメントと空行を維持して書き戻せる()
        {
            const string text = "# サーバー設定\r\nhost=localhost,\r\n\r\n#port=80,\r\nport=8080,\r\n";

            var document = ConfigDocument.Parse(text);

            CollectionAssert.AreEqual(
                new[] { "host", "port" },
                document.Entries.Select(e => e.Key).ToArray());
            Assert.AreEqual(text, document.ToText());
        }

        [TestMethod]
        public void 値にイコールを含められる()
        {
            AssertEntry("url=http://example.com/?a=1&b=2,", "url", "http://example.com/?a=1&b=2");
        }

        [TestMethod]
        public void 行内コメントを維持して書き戻せる()
        {
            const string text = "a=1, # x\r\nb=2,#y, z=3,\r\nc=,\t  ## #\r\nd=4,\r\ne=5,#\r\n";

            var document = ConfigDocument.Parse(text);

            CollectionAssert.AreEqual(
                new[] { "1", "2", "", "4", "5" }, document.Entries.Select(e => e.Value).ToArray());
            CollectionAssert.AreEqual(
                new[] { " # x", "#y, z=3,", "\t  ## #", "", "#" }, document.Entries.Select(e => e.Comment).ToArray());
            Assert.AreEqual(text, document.ToText());

            document.Entries.First().Value = "9";
            Assert.AreEqual("a=9, # x", document.Entries.First().ToText());
        }

        [TestMethod]
        public void 値のカンマとシャープを行番号付きで通知する()
        {
            StringAssert.Contains(AssertFormatError("a=1,\nlist=a,b,", 2), "値に「,」は使えません。");
            StringAssert.Contains(AssertFormatError("a=1,,", 1), "値に「,」は使えません。");
            StringAssert.Contains(AssertFormatError("list=a,b, # c", 1), "値に「,」は使えません。");
            StringAssert.Contains(AssertFormatError("color=#fff,", 1), "値に「#」は使えません。");
            StringAssert.Contains(AssertFormatError("a=1 # コメント", 1), "値に「#」は使えません。");
        }

        [TestMethod]
        public void 前後の空白を無視する()
        {
            AssertEntry("  key = some value ,  ", "key", "some value");
        }

        [TestMethod]
        public void 空の値を読み込める()
        {
            AssertEntry("key=,", "key", "");
        }

        [TestMethod]
        public void 空の文字列は0行になる()
        {
            Assert.AreEqual(0, ConfigDocument.Parse("").Lines.Count);
        }

        [TestMethod]
        public void 形式の誤りを行番号付きで通知する()
        {
            AssertFormatError("a=1,\nb=2", 2);
            AssertFormatError("# コメント\n\nabc,", 3);
            AssertFormatError("=1,", 1);
        }

        [TestMethod]
        public void 値を変更して書き出せる()
        {
            var document = ConfigDocument.Parse("a=1,");
            document.Entries.Single().Value = "2";
            document.Lines.Add(new CommentLine(" 追加"));
            document.Lines.Add(new EntryLine("b", "3"));

            Assert.AreEqual("a=2,\r\n# 追加\r\nb=3,\r\n", document.ToText());
        }

        [TestMethod]
        public void 形式を壊すキーと値を拒否する()
        {
            AssertArgumentError(() => new EntryLine("", "1"));
            AssertArgumentError(() => new EntryLine("#a", "1"));
            AssertArgumentError(() => new EntryLine("a=b", "1"));
            AssertArgumentError(() => new EntryLine("a", "1\n2"));
            AssertArgumentError(() => new EntryLine("a", "1,2"));
            AssertArgumentError(() => new EntryLine("a", "#1"));
            AssertArgumentError(() => new EntryLine("a", "1") { Value = "1," });
            AssertArgumentError(() => new EntryLine("a", "1", " x"));
            AssertArgumentError(() => new EntryLine("a", "1", "# x\nb=2,"));
            AssertArgumentError(() => new CommentLine("1\n2"));
        }

        [TestMethod]
        public void BOMなしのUTF8で保存して読み込める()
        {
            WithTempFile(path =>
            {
                ConfigDocument.Parse("名前=テスト,").Save(path);

                CollectionAssert.AreEqual(
                    new UTF8Encoding(false).GetBytes("名前=テスト,\r\n"),
                    File.ReadAllBytes(path));
                Assert.AreEqual("名前=テスト,\r\n", ConfigDocument.Load(path).ToText());
            });
        }

        [TestMethod]
        public void BOM付きのUTF8を読み込める()
        {
            WithTempFile(path =>
            {
                File.WriteAllText(path, "名前=テスト,", new UTF8Encoding(true));

                Assert.AreEqual("名前", ConfigDocument.Load(path).Entries.Single().Key);
            });
        }

        [TestMethod]
        public void UTF8でないファイルを拒否する()
        {
            WithTempFile(path =>
            {
                // Shift_JIS の「a=あ,」
                File.WriteAllBytes(path, new byte[] { 0x61, 0x3D, 0x82, 0xA0, 0x2C });

                AssertArgumentError(() => ConfigDocument.Load(path));

                // BOM の後に不正なバイト列がある場合と、UTF-16 の場合
                File.WriteAllBytes(path, new byte[] { 0xEF, 0xBB, 0xBF, 0x61, 0x3D, 0xFF, 0x2C });
                AssertArgumentError(() => ConfigDocument.Load(path));
                File.WriteAllText(path, "a=1,", Encoding.Unicode);
                AssertArgumentError(() => ConfigDocument.Load(path));
            });
        }

        private static void WithTempFile(Action<string> action)
        {
            string path = Path.GetTempFileName();
            try
            {
                action(path);
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static void AssertEntry(string line, string key, string value)
        {
            var entry = ConfigDocument.Parse(line).Entries.Single();
            Assert.AreEqual(key, entry.Key);
            Assert.AreEqual(value, entry.Value);
        }

        private static string AssertFormatError(string text, int lineNumber)
        {
            try
            {
                ConfigDocument.Parse(text);
            }
            catch (ConfigFormatException ex)
            {
                Assert.AreEqual(lineNumber, ex.LineNumber);
                return ex.Message;
            }
            Assert.Fail("ConfigFormatException が発生しませんでした: " + text);
            return null;
        }

        private static void AssertArgumentError(Action action)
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
    }
}
