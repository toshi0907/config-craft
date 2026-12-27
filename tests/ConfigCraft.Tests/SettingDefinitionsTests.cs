using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Definitions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class SettingDefinitionsTests
    {
        [TestMethod]
        public void 書き方が違うだけのJSONは同じ定義になる()
        {
            // 速い解析が扱わない書き方（「\/」、「'」）でも、結果は変わらない。
            string[] settings =
            {
                @"{""key"":""a"",""type"":""choice"",""options"":[""x/y"",""\u3042\""\\\t""],""label"":""名前""}",
                @"{ ""key"" : ""a"" , ""type"" : ""choice"" , ""options"" : [ ""x\/y"" , ""あ\""\\\t"" ] , ""label"" : ""名前"" }",
                @"{'key':'a','type':'choice','options':['x/y','あ""\\\t'],'label':'名前'}"
            };
            foreach (string setting in settings)
            {
                var item = (ChoiceDefinition)SettingDefinitions.Parse("{\"settings\":[" + setting + "]}").Items.Single();
                Assert.AreEqual("名前", item.Label);
                CollectionAssert.AreEqual(new[] { "x/y", "あ\"\\" }, item.Options);
            }
        }

        [TestMethod]
        public void 設定が多くても最初の誤りを通知する()
        {
            string[] items = Enumerable.Range(0, 5000)
                .Select(i => "{\"key\":\"k" + i + "\",\"type\":\"flag\"}").ToArray();
            Assert.AreEqual(5000, SettingDefinitions.Parse("{\"settings\":[" + string.Join(",", items) + "]}").Items.Count);
            items[4000] = items[1234] = "{\"key\":\"x\"}";
            try
            {
                SettingDefinitions.Parse("{\"settings\":[" + string.Join(",", items) + "]}");
            }
            catch (SettingDefinitionException ex)
            {
                StringAssert.StartsWith(ex.Message, "1235番目の設定: ");
                return;
            }
            Assert.Fail("SettingDefinitionException が発生しませんでした。");
        }

        [TestMethod]
        public void すべての種類の定義を読み込める()
        {
            var definitions = SettingDefinitions.Parse(@"{ ""settings"": [
                { ""key"": ""debug"", ""type"": ""flag"" },
                { ""key"": ""rate"", ""type"": ""number"", ""min"": -1.5, ""max"": 10, ""step"": 0.25, ""decimalPlaces"": 2 },
                { ""key"": ""host"", ""type"": ""text"", ""maxLength"": 20 },
                { ""key"": ""mode"", ""type"": ""choice"", ""options"": [""fast"", ""safe""] }
            ] }");

            CollectionAssert.AreEqual(
                new[] { "debug", "rate", "host", "mode" },
                definitions.Items.Select(d => d.Key).ToArray());
            Assert.IsInstanceOfType(definitions.Find("debug"), typeof(FlagDefinition));
            var rate = (NumberDefinition)definitions.Find("rate");
            Assert.AreEqual(-1.5m, rate.Minimum);
            Assert.AreEqual(10m, rate.Maximum);
            Assert.AreEqual(0.25m, rate.Step);
            Assert.AreEqual(2, rate.DecimalPlaces);
            Assert.AreEqual(20, ((TextDefinition)definitions.Find("host")).MaxLength);
            CollectionAssert.AreEqual(
                new[] { "fast", "safe" },
                ((ChoiceDefinition)definitions.Find("mode")).Options);
            Assert.IsNull(definitions.Find("none"));
        }

        [TestMethod]
        public void 制限を省略できる()
        {
            var definitions = SettingDefinitions.Parse(
                @"{""settings"":[{""key"":""n"",""type"":""number""},{""key"":""t"",""type"":""text""}]}");

            var number = (NumberDefinition)definitions.Find("n");
            Assert.AreEqual(decimal.MinValue, number.Minimum);
            Assert.AreEqual(decimal.MaxValue, number.Maximum);
            Assert.AreEqual(1m, number.Step);
            Assert.AreEqual(0, number.DecimalPlaces);
            Assert.IsNull(((TextDefinition)definitions.Find("t")).MaxLength);
        }

        [TestMethod]
        public void すべての種類で表示名と説明を指定できる()
        {
            var definitions = SettingDefinitions.Parse(@"{ ""settings"": [
                { ""key"": ""debug"", ""type"": ""flag"", ""label"": ""デバッグ"", ""description"": ""記録を増やす"" },
                { ""key"": ""rate"", ""type"": ""number"", ""label"": ""倍率"", ""description"": ""速さの倍率"" },
                { ""key"": ""host"", ""type"": ""text"", ""label"": "" 接続先 "", ""description"": "" 1行目\n2行目 "" },
                { ""key"": ""mode"", ""type"": ""choice"", ""options"": [""a""], ""label"": ""動作"", ""description"": ""動き方"" }
            ] }");

            CollectionAssert.AreEqual(
                new[] { "デバッグ", "倍率", "接続先", "動作" }, definitions.Items.Select(d => d.Label).ToArray());
            CollectionAssert.AreEqual(
                new[] { "記録を増やす", "速さの倍率", "1行目\n2行目", "動き方" },
                definitions.Items.Select(d => d.Description).ToArray());
        }

        [TestMethod]
        public void 表示名を省略するとキーになり説明を省略するとnullになる()
        {
            var definitions = SettingDefinitions.Parse(@"{ ""settings"": [
                { ""key"": "" debug "", ""type"": ""flag"" },
                { ""key"": ""rate"", ""type"": ""number"" },
                { ""key"": ""host"", ""type"": ""text"", ""description"": "" "" },
                { ""key"": ""mode"", ""type"": ""choice"", ""options"": [""a""] }
            ] }");

            CollectionAssert.AreEqual(
                new[] { "debug", "rate", "host", "mode" }, definitions.Items.Select(d => d.Label).ToArray());
            Assert.IsTrue(definitions.Items.All(d => d.Description == null));
        }

        [TestMethod]
        public void 誤った表示名と説明を拒否する()
        {
            AssertItemError(@"""key"":""k"",""type"":""flag"",""label"":"" """);
            AssertItemError(@"""key"":""k"",""type"":""flag"",""label"":null");
            AssertItemError(@"""key"":""k"",""type"":""flag"",""label"":1");
            AssertItemError(@"""key"":""k"",""type"":""flag"",""description"":null");
            AssertItemError(@"""key"":""k"",""type"":""flag"",""description"":[""a""]");
        }

        [TestMethod]
        public void カテゴリを読み込める()
        {
            var definitions = SettingDefinitions.Parse(@"{
                ""categories"": [{ ""name"": "" 通信 "" }, { ""name"": ""詳細"", ""checked"": false }],
                ""settings"": [
                    { ""key"": ""host"", ""type"": ""text"", ""category"": ""通信"" },
                    { ""key"": ""debug"", ""type"": ""flag"", ""category"": "" 詳細 "" },
                    { ""key"": ""port"", ""type"": ""number"", ""category"": ""通信"" },
                    { ""key"": ""name"", ""type"": ""text"" }
                ] }");

            CollectionAssert.AreEqual(
                new[] { "通信", "詳細" }, definitions.Categories.Select(c => c.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "host", "port" }, definitions.Categories[0].SettingKeys);
            Assert.IsTrue(definitions.Categories[0].IsCheckedInitially);
            Assert.IsFalse(definitions.Categories[1].IsCheckedInitially);
            Assert.AreSame(definitions.Categories[1], definitions.FindCategory("debug"));
            Assert.IsNull(definitions.FindCategory("name"));
        }

        [TestMethod]
        public void 誤ったカテゴリを拒否する()
        {
            AssertItemError(@"""key"":""k"",""type"":""flag"",""category"":""none""");
            AssertItemError(@"""key"":""k"",""type"":""flag"",""category"":[""a""]");
            AssertDefinitionError(@"{""settings"":[],""categories"":{}}");
            AssertDefinitionError(@"{""settings"":[],""categories"":[{}]}");
            AssertDefinitionError(@"{""settings"":[],""categories"":[{""name"":"" ""}]}");
            AssertDefinitionError(@"{""settings"":[],""categories"":[{""name"":""a"",""checked"":1}]}");
            AssertDefinitionError(@"{""settings"":[],""categories"":[{""name"":""a"",""none"":1}]}");
            AssertDefinitionError(@"{""settings"":[],""categories"":[{""name"":""a""},{""name"":""a""}]}");
        }

        [TestMethod]
        public void カテゴリの階層を読み込める()
        {
            // 上位カテゴリは、下位より後に書いてもよい。
            var definitions = SettingDefinitions.Parse(@"{
                ""categories"": [
                    { ""name"": ""孫"", ""parent"": "" 子1 "" },
                    { ""name"": ""子2"", ""parent"": ""親"", ""checked"": false },
                    { ""name"": ""親"" },
                    { ""name"": ""子1"", ""parent"": ""親"" },
                    { ""name"": ""別"" }
                ],
                ""settings"": [{ ""key"": ""k"", ""type"": ""flag"", ""category"": ""孫"" }] }");

            Assert.AreEqual("子1", definitions.Categories[0].ParentName);
            Assert.IsNull(definitions.Categories[2].ParentName);
            Assert.IsFalse(definitions.Categories[1].IsCheckedInitially);
            Assert.AreEqual("親,別", JoinNames(definitions.GetChildCategories(null)));
            Assert.AreEqual("子2,子1", JoinNames(definitions.GetChildCategories(definitions.Categories[2])));
            Assert.AreEqual("", JoinNames(definitions.GetChildCategories(definitions.Categories[0])));
            Assert.AreEqual("孫,子1,親", JoinNames(definitions.GetSelfAndAncestors(definitions.FindCategory("k"))));
        }

        [TestMethod]
        public void 誤ったカテゴリの階層を拒否する()
        {
            AssertDefinitionError(@"{""settings"":[],""categories"":[{""name"":""a"",""parent"":""none""}]}");
            AssertDefinitionError(@"{""settings"":[],""categories"":[{""name"":""a"",""parent"":"" ""}]}");
            AssertDefinitionError(@"{""settings"":[],""categories"":[{""name"":""a"",""parent"":null}]}");
            AssertDefinitionError(@"{""settings"":[],""categories"":[{""name"":""a"",""parent"":""a""}]}");
            AssertDefinitionError(@"{""settings"":[],""categories"":[
                {""name"":""c"",""parent"":""a""},{""name"":""a"",""parent"":""b""},{""name"":""b"",""parent"":""a""}]}");
        }

        [TestMethod]
        public void 設定を複数のカテゴリや定義のない設定に紐づけられない()
        {
            var items = new[] { new FlagDefinition("k") };
            AssertCategoryError(items, new CategoryDefinition("a", new[] { "k" }), new CategoryDefinition("b", new[] { "k" }));
            AssertCategoryError(items, new CategoryDefinition("a", new[] { "none" }));
        }

        [TestMethod]
        public void 誤った定義を拒否する()
        {
            AssertDefinitionError("");
            AssertDefinitionError("{");
            AssertDefinitionError("[]");
            AssertDefinitionError(@"{""settings"":[{""key"":""\uZZZZ"",""type"":""flag""}]}");
            AssertDefinitionError("{}");
            AssertDefinitionError(@"{""settings"":[],""other"":1}");
            AssertDefinitionError(@"{""settings"":[1]}");
            AssertItemError(@"""type"":""flag""");
            AssertItemError(@"""key"":""a""");
            AssertItemError(@"""key"":""a=b"",""type"":""flag""");
            AssertItemError(@"""key"":""a"",""type"":""unknown""");
            AssertItemError(@"""key"":""a"",""type"":""flag"",""min"":1");
            AssertItemError(@"""key"":""a"",""type"":""number"",""min"":""1""");
            AssertItemError(@"""key"":""a"",""type"":""number"",""min"":null");
            AssertItemError(@"""key"":""a"",""type"":""number"",""min"":2,""max"":1");
            AssertItemError(@"""key"":""a"",""type"":""number"",""max"":1e300");
            AssertItemError(@"""key"":""a"",""type"":""number"",""step"":0");
            AssertItemError(@"""key"":""a"",""type"":""number"",""step"":0.5");
            AssertItemError(@"""key"":""a"",""type"":""number"",""decimalPlaces"":29");
            AssertItemError(@"""key"":""a"",""type"":""number"",""decimalPlaces"":1.5");
            AssertItemError(@"""key"":""a"",""type"":""text"",""maxLength"":0");
            AssertItemError(@"""key"":""a"",""type"":""choice""");
            AssertItemError(@"""key"":""a"",""type"":""choice"",""options"":[]");
            AssertItemError(@"""key"":""a"",""type"":""choice"",""options"":[1]");
            AssertItemError(@"""key"":""a"",""type"":""choice"",""options"":[""x"",""x""]");
        }

        [TestMethod]
        public void 誤りのある設定の位置を通知する()
        {
            StringAssert.StartsWith(
                AssertDefinitionError(@"{""settings"":[{""key"":""a"",""type"":""flag""},{""key"":""b""}]}"),
                "2番目の設定:");
        }

        [TestMethod]
        public void キーの重複を拒否する()
        {
            StringAssert.Contains(
                AssertDefinitionError(
                    @"{""settings"":[{""key"":""a"",""type"":""flag""},{""key"":""a"",""type"":""text""}]}"),
                "「a」");
        }

        [TestMethod]
        public void ファイルから読み込める()
        {
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllText(
                    path, @"{""settings"":[{""key"":""名前"",""type"":""text""}]}", new UTF8Encoding(true));

                Assert.IsNotNull(SettingDefinitions.Load(path).Find("名前"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void 数字を検査できる()
        {
            var integer = new NumberDefinition("n", 1, 10);
            Assert.IsNull(integer.Validate("1"));
            Assert.IsNull(integer.Validate("10.0"));
            Assert.IsNotNull(integer.Validate("0"));
            Assert.IsNotNull(integer.Validate("11"));
            Assert.IsNotNull(integer.Validate("1.5"));
            Assert.IsNotNull(integer.Validate(""));
            Assert.IsNotNull(integer.Validate("1,0"));
            Assert.IsNull(integer.Validate("+01." + new string('0', 40)));
            Assert.IsNotNull(integer.Validate("1." + new string('0', 28) + "1"));
            Assert.IsNotNull(integer.Validate("0." + new string('9', 32)));
            Assert.IsNull(new NumberDefinition("n").Validate("-0"));
            Assert.IsNull(new NumberDefinition("n").Validate("100"));
            Assert.IsNull(new NumberDefinition("n", decimalPlaces: 1).Validate("-1.5"));
            Assert.IsNotNull(new NumberDefinition("n", decimalPlaces: 1).Validate("1.55"));
        }

        [TestMethod]
        public void 初期値は定義に合う()
        {
            Assert.AreEqual("0", new FlagDefinition("k").InitialValue);
            Assert.AreEqual("0", new NumberDefinition("k").InitialValue);
            Assert.AreEqual("5", new NumberDefinition("k", minimum: 5).InitialValue);
            Assert.AreEqual("-5.0", new NumberDefinition("k", maximum: -5, decimalPlaces: 1).InitialValue);
            Assert.AreEqual("", new TextDefinition("k").InitialValue);
            Assert.AreEqual("a", new ChoiceDefinition("k", new[] { "a", "b" }).InitialValue);
        }

        [TestMethod]
        public void すべての種類で初期値を指定できる()
        {
            var definitions = SettingDefinitions.Parse(@"{ ""settings"": [
                { ""key"": ""debug"", ""type"": ""flag"", ""default"": 1 },
                { ""key"": ""port"", ""type"": ""number"", ""min"": 1, ""max"": 65535, ""default"": 8080 },
                { ""key"": ""rate"", ""type"": ""number"", ""decimalPlaces"": 2, ""default"": ""-1.5"" },
                { ""key"": ""host"", ""type"": ""text"", ""maxLength"": 9, ""default"": "" localhost "" },
                { ""key"": ""name"", ""type"": ""text"", ""default"": """" },
                { ""key"": ""mode"", ""type"": ""choice"", ""options"": [""fast"", ""safe""], ""default"": ""safe"" },
                { ""key"": ""level"", ""type"": ""choice"", ""options"": [""1"", ""2""], ""default"": 2 }
            ] }");

            CollectionAssert.AreEqual(
                new[] { "1", "8080", "-1.5", "localhost", "", "safe", "2" },
                definitions.Items.Select(d => d.InitialValue).ToArray());
        }

        [TestMethod]
        public void 初期値を省略すると種類ごとの初期値になる()
        {
            var definitions = SettingDefinitions.Parse(@"{ ""settings"": [
                { ""key"": ""debug"", ""type"": ""flag"" },
                { ""key"": ""port"", ""type"": ""number"", ""min"": 5 },
                { ""key"": ""host"", ""type"": ""text"" },
                { ""key"": ""mode"", ""type"": ""choice"", ""options"": [""fast"", ""safe""] }
            ] }");

            CollectionAssert.AreEqual(
                new[] { "0", "5", "", "fast" }, definitions.Items.Select(d => d.InitialValue).ToArray());
        }

        [TestMethod]
        public void 定義に合わない初期値を拒否する()
        {
            AssertItemError(@"""key"":""k"",""type"":""flag"",""default"":2");
            AssertItemError(@"""key"":""k"",""type"":""flag"",""default"":true");
            AssertItemError(@"""key"":""k"",""type"":""flag"",""default"":null");
            AssertItemError(@"""key"":""k"",""type"":""flag"",""default"":""""");
            AssertItemError(@"""key"":""k"",""type"":""number"",""min"":1,""default"":0");
            AssertItemError(@"""key"":""k"",""type"":""number"",""max"":1,""default"":2");
            AssertItemError(@"""key"":""k"",""type"":""number"",""default"":1.5");
            AssertItemError(@"""key"":""k"",""type"":""number"",""default"":""a""");
            AssertItemError(@"""key"":""k"",""type"":""number"",""default"":""""");
            AssertItemError(@"""key"":""k"",""type"":""number"",""default"":1e300");
            AssertItemError(@"""key"":""k"",""type"":""text"",""maxLength"":2,""default"":""abc""");
            AssertItemError(@"""key"":""k"",""type"":""text"",""default"":""a\nb""");
            AssertItemError(@"""key"":""k"",""type"":""text"",""default"":[""a""]");
            AssertItemError(@"""key"":""k"",""type"":""choice"",""options"":[""a""],""default"":""b""");
            AssertItemError(@"""key"":""k"",""type"":""choice"",""options"":[""a""],""default"":""""");
            StringAssert.StartsWith(
                AssertDefinitionError(@"{""settings"":[{""key"":""k"",""type"":""flag"",""default"":2}]}"),
                "1番目の設定: 初期値:");
        }

        [TestMethod]
        public void すべての種類で必須を指定できる()
        {
            var definitions = SettingDefinitions.Parse(@"{ ""settings"": [
                { ""key"": ""debug"", ""type"": ""flag"", ""required"": true },
                { ""key"": ""port"", ""type"": ""number"", ""required"": true },
                { ""key"": ""host"", ""type"": ""text"", ""required"": true },
                { ""key"": ""mode"", ""type"": ""choice"", ""options"": [""a""], ""required"": true }
            ] }");

            Assert.IsTrue(definitions.Items.All(d => d.IsRequired));
        }

        [TestMethod]
        public void 必須を省略するかfalseにすると必須ではない()
        {
            var definitions = SettingDefinitions.Parse(@"{ ""settings"": [
                { ""key"": ""debug"", ""type"": ""flag"" },
                { ""key"": ""port"", ""type"": ""number"" },
                { ""key"": ""host"", ""type"": ""text"" },
                { ""key"": ""mode"", ""type"": ""choice"", ""options"": [""a""] },
                { ""key"": ""name"", ""type"": ""text"", ""required"": false }
            ] }");

            Assert.IsFalse(definitions.Items.Any(d => d.IsRequired));
        }

        [TestMethod]
        public void 真偽値ではない必須の指定を拒否する()
        {
            AssertItemError(@"""key"":""k"",""type"":""text"",""required"":1");
            AssertItemError(@"""key"":""k"",""type"":""text"",""required"":""true""");
            AssertItemError(@"""key"":""k"",""type"":""text"",""required"":null");
        }

        [TestMethod]
        public void 設定ファイルに書けない文字を含む値を拒否する()
        {
            foreach (string value in new[] { "a,b", "#fff", "a,", "," })
            {
                AssertItemError(@"""key"":""k"",""type"":""text"",""default"":""" + value + @"""");
                AssertItemError(@"""key"":""k"",""type"":""choice"",""options"":[""a"",""" + value + @"""]");
                AssertItemError(@"""key"":""k"",""type"":""fixed"",""value"":""" + value + @"""");
                Assert.AreEqual("「,」と「#」は使えません。", new TextDefinition("k").Validate(value));
            }
            Assert.IsNull(new TextDefinition("k").Validate("a=b"));

            // 値ではない項目には使える。
            SettingDefinition definition = SettingDefinitions.Parse(
                @"{""settings"":[{""key"":""k"",""type"":""text"",""label"":""a,#"",""description"":""b,#""}]}").Items[0];
            Assert.AreEqual("a,#", definition.Label);
            Assert.AreEqual("b,#", definition.Description);
        }

        private static string JoinNames(IEnumerable<CategoryDefinition> categories)
        {
            return string.Join(",", categories.Select(c => c.Name));
        }

        private static void AssertCategoryError(SettingDefinition[] items, params CategoryDefinition[] categories)
        {
            try
            {
                new SettingDefinitions(items, categories);
            }
            catch (ArgumentException)
            {
                return;
            }
            Assert.Fail("ArgumentException が発生しませんでした。");
        }

        private static void AssertItemError(string properties)
        {
            AssertDefinitionError(@"{""settings"":[{" + properties + "}]}");
        }

        private static string AssertDefinitionError(string json)
        {
            try
            {
                SettingDefinitions.Parse(json);
            }
            catch (SettingDefinitionException ex)
            {
                return ex.Message;
            }
            Assert.Fail("SettingDefinitionException が発生しませんでした: " + json);
            return null;
        }
    }
}
