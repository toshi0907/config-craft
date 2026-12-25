using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class UnregisteredSettingsTests
    {
        [TestMethod]
        public void 定義にない設定をファイルの順に重複なく並べる()
        {
            UnregisteredSettings settings = Create("# c\r\nb=1,\r\nhost=x,\r\na=2,\r\nb=文字,\r\n");

            CollectionAssert.AreEqual(new[] { "b", "a" }, settings.Items.Select(s => s.Key).ToArray());
            // 重複していれば最後の値を使う。
            Assert.AreEqual("文字", settings.Items[0].Value);
            Assert.AreEqual(SettingType.Text, settings.Items[0].Type);
            Assert.IsTrue(settings.Items.All(s => s.Category == null));
        }

        [TestMethod]
        public void 種類を値から推測する()
        {
            AssertGuessed(SettingType.Flag, "0", "1");
            AssertGuessed(SettingType.Number, "2", "-1", "10", "1.0", "0.25", "79228162514264337593543950335");
            AssertGuessed(
                SettingType.Text,
                "", "a", "007", "+1", ".5", "1.", "1e3", "1,000", "192.168.0.1", "true", "79228162514264337593543950336");
        }

        [TestMethod]
        public void 推測した種類で登録した定義に値が合う()
        {
            string[] values = { "0", "-1", "1.50", "0.0000000000000000000000000001", "007", "", "a=b,c" };
            UnregisteredSettings settings = Create(
                string.Concat(values.Select((v, i) => "k" + i + "=" + v + ",\r\n")));

            SettingDefinitions definitions = SettingDefinitions.Parse(settings.CreateDefinitions(settings.Items).ToJson());

            for (int i = 0; i < values.Length; i++)
            {
                Assert.IsNull(settings.Items[i].Validate());
                Assert.IsNull(definitions.Find("k" + i).Validate(values[i]));
            }
            Assert.AreEqual(2, ((NumberDefinition)definitions.Find("k2")).DecimalPlaces);
        }

        [TestMethod]
        public void 選んだ設定だけを種類とカテゴリを付けて末尾に加える()
        {
            UnregisteredSettings settings = Create("a=x,\r\nb=1,\r\nc=2,\r\n");
            settings.Items[0].Type = SettingType.Choice;
            settings.Items[0].Category = settings.Categories.Single();
            settings.Items[2].Type = SettingType.Text;

            SettingDefinitions definitions = settings.CreateDefinitions(new[] { settings.Items[0], settings.Items[2] });

            CollectionAssert.AreEqual(new[] { "host", "a", "c" }, definitions.Items.Select(d => d.Key).ToArray());
            CollectionAssert.AreEqual(new[] { "x" }, ((ChoiceDefinition)definitions.Find("a")).Options.ToArray());
            Assert.AreEqual("通信", definitions.FindCategory("a").Name);
            Assert.IsTrue(definitions.Find("c") is TextDefinition);
            Assert.IsNull(definitions.FindCategory("c"));

            // 選び直して作成しても、前に選んだものは残らない。
            CollectionAssert.AreEqual(
                new[] { "host", "b" },
                settings.CreateDefinitions(new[] { settings.Items[1] }).Items.Select(d => d.Key).ToArray());
        }

        [TestMethod]
        public void 値が種類に合わなければ理由を返す()
        {
            UnregisteredSettings settings = Create("a=x,\r\nb=2,\r\nc=,\r\n");
            foreach (UnregisteredSetting setting in settings.Items)
            {
                setting.Type = SettingType.Flag;
            }
            StringAssert.Contains(settings.Items[0].Validate(), "0 か 1 ではありません");
            StringAssert.Contains(settings.Items[1].Validate(), "0 か 1 ではありません");
            Assert.IsNull(settings.Items[2].Validate());

            settings.Items[0].Type = SettingType.Number;
            StringAssert.Contains(settings.Items[0].Validate(), "数字ではない");
            settings.Items[2].Type = SettingType.Choice;
            Assert.IsNull(settings.Items[2].Validate());
            Assert.AreEqual(
                string.Empty,
                ((ChoiceDefinition)settings.CreateDefinitions(new[] { settings.Items[2] }).Find("c")).Options.Single());
        }

        private static void AssertGuessed(SettingType expected, params string[] values)
        {
            foreach (string value in values)
            {
                Assert.AreEqual(expected, Create("a=" + value + ",").Items.Single().Type, value);
            }
        }

        private static UnregisteredSettings Create(string text)
        {
            return new UnregisteredSettings(
                new SettingDefinitions(
                    new[] { new TextDefinition("host") }, new[] { new CategoryDefinition("通信", new[] { "host" }) }),
                ConfigDocument.Parse(text));
        }
    }
}
