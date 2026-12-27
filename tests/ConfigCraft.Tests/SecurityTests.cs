using System;
using System.Linq;
using System.Reflection;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    /// <summary>セキュリティ方針（docs/security.md）を守っていることを確かめます。</summary>
    [TestClass]
    public class SecurityTests
    {
        private const string Secret = "S3cret-Value";

        [TestMethod]
        public void 値の検査の理由に値を含めない()
        {
            var number = new NumberDefinition("k", 10, 20);
            AssertHidden(new FlagDefinition("k").Validate(Secret), Secret);
            AssertHidden(number.Validate(Secret), Secret);
            AssertHidden(number.Validate("-98765"), "98765");
            AssertHidden(number.Validate("98765"), "98765");
            AssertHidden(new NumberDefinition("k").Validate("98765.4"), "98765");
            AssertHidden(new NumberDefinition("k", decimalPlaces: 1).Validate("98765.43"), "98765");
            AssertHidden(new TextDefinition("k", 3).Validate(Secret), Secret);
            AssertHidden(new ChoiceDefinition("k", new[] { "a" }).Validate(Secret), Secret);
        }

        [TestMethod]
        public void 設定ファイルの形式の誤りに行の内容を含めない()
        {
            foreach (string line in new[] { Secret, "k=" + Secret, "=" + Secret + "," })
            {
                AssertHidden(AssertError<ConfigFormatException>(() => ConfigDocument.Parse(line)), Secret);
            }
        }

        [TestMethod]
        public void 定義ファイルの誤りに値を含めない()
        {
            foreach (string json in new[]
            {
                // 形式の誤り。
                "{\"settings\":[{\"key\":\"" + Secret + "\" 1}]}",
                "{\"settings\":" + Secret + "}",
                "{\"settings\":\"" + Secret,
                "{\"settings\":\"\\q" + Secret + "\"}",
                "{\"settings\":\"\\uZZZZ" + Secret + "\"}",
                // 値の誤り。
                "{\"settings\":[{\"key\":\"k\",\"type\":\"flag\",\"default\":\"" + Secret + "\"}]}",
                "{\"settings\":[{\"key\":\"k\",\"type\":\"number\",\"default\":\"" + Secret + "\"}]}",
                "{\"settings\":[{\"key\":\"k\",\"type\":\"choice\",\"options\":[\"a\"],\"default\":\"" + Secret + "\"}]}"
            })
            {
                AssertHidden(AssertError<SettingDefinitionException>(() => SettingDefinitions.Parse(json)), Secret);
            }
        }

        [TestMethod]
        public void 依存関係ファイルの誤りに値を含めない()
        {
            var definitions = new SettingDefinitions(new SettingDefinition[]
            {
                new TextDefinition("host"),
                new FlagDefinition("tls"),
                new NumberDefinition("port"),
                new ChoiceDefinition("mode", new[] { "a" })
            });
            foreach (string rule in new[]
            {
                "\"target\":\"host\",\"disable\":true,\"when\":{\"key\":\"port\",\"equals\":\"" + Secret + "\"}",
                "\"target\":\"host\",\"disable\":true,\"when\":{\"key\":\"tls\",\"equals\":\"" + Secret + "\"}",
                "\"target\":\"mode\",\"value\":\"" + Secret + "\",\"when\":{\"key\":\"tls\",\"equals\":1}",
                "\"target\":\"host\",\"value\":\"" + Secret + ",\",\"when\":{\"key\":\"tls\",\"equals\":1}",
                "\"target\":\"host\",\"value\":\"" + Secret
            })
            {
                AssertHidden(
                    AssertError<DependencyException>(
                        () => DependencyFile.Parse("{\"dependencies\":[{" + rule + "}]}", definitions)),
                    Secret);
            }
        }

        [TestMethod]
        public void 編集中の定義の誤りに値を含めない()
        {
            var draft = new DefinitionDraft(new SettingDefinitions(new[] { new NumberDefinition("k") }));
            draft.Settings[0].Minimum = Secret;
            AssertHidden(AssertError<DefinitionDraftException>(() => draft.CreateDefinitions()), Secret);

            draft.Settings[0].Minimum = string.Empty;
            draft.Settings[0].DecimalPlaces = "98765.4";
            AssertHidden(AssertError<DefinitionDraftException>(() => draft.CreateDefinitions()), "98765");
        }

        [TestMethod]
        public void 編集中の依存関係の誤りに値を含めない()
        {
            var draft = new DependencyDraft(new SettingDefinitions(new SettingDefinition[]
            {
                new NumberDefinition("port"),
                new ChoiceDefinition("mode", new[] { "a" })
            }));
            DependencyRuleDraft rule = draft.AddRule(null);
            ConditionDraft condition = rule.Condition.Children[0];
            rule.TargetKey = "mode";
            rule.HasAssignedValue = true;
            rule.AssignedValue = Secret;
            condition.Key = "port";
            condition.Value = Secret;
            AssertHidden(AssertError<DefinitionDraftException>(() => draft.ToJson()), Secret);

            condition.Value = "1";
            AssertHidden(AssertError<DefinitionDraftException>(() => draft.ToJson()), Secret);

            rule.TargetKey = "port";
            rule.Minimum = Secret;
            condition.Key = "mode";
            AssertHidden(AssertError<DefinitionDraftException>(() => draft.ToJson()), Secret);
        }

        [TestMethod]
        public void JSONの誤りの位置だけを元の理由から取り出す()
        {
            MethodInfo method = typeof(SettingDefinitions).Assembly.GetType("ConfigCraft.Definitions.PropertyReader")
                .GetMethod("FindErrorIndex", BindingFlags.NonPublic | BindingFlags.Static);
            const string json = "{\"a\": (9): 1";

            // .NET Framework は「理由 (位置): 元の JSON」の形で通知する。
            Assert.AreEqual(12, method.Invoke(null, new object[] { json, "Invalid object (x). (12): " + json }));
            Assert.IsNull(method.Invoke(null, new object[] { json, "Invalid JSON primitive: 1." }));
            Assert.IsNull(method.Invoke(null, new object[] { json, "Invalid object: " + json }));
        }

        [TestMethod]
        public void 大きすぎる定義ファイルは理由を通知する()
        {
            string json = "{\"settings\":[]" + new string(' ', 50000000) + "}";

            StringAssert.Contains(
                AssertError<SettingDefinitionException>(() => SettingDefinitions.Parse(json)).Message, "大きすぎます");
        }

        [TestMethod]
        public void 登録で定義ファイルに書く値は種類がchoiceのものだけにする()
        {
            var settings = new UnregisteredSettings(
                new SettingDefinitions(new SettingDefinition[0]),
                ConfigDocument.Parse("a=" + Secret + "1,\r\nb=" + Secret + "2,\r\nc=98765,\r\n"));
            settings.Items[2].Type = SettingType.Number;

            AssertHidden(settings.CreateDefinitions(settings.Items).ToJson(), Secret, "98765");

            settings.Items[1].Type = SettingType.Choice;
            string json = settings.CreateDefinitions(settings.Items).ToJson();
            StringAssert.Contains(json, Secret + "2");
            AssertHidden(json, Secret + "1", "98765");
        }

        [TestMethod]
        public void 設定ファイルのキーと値で定義ファイルの構造を変えられない()
        {
            string[] keys = { "a\", \"type\": \"flag\" }, {\"key\": \"b", "\\", "\\\"", "\u0001\t]}", "\\/Date(1)\\/", "__type" };
            const string value = "x\"]} \"default\": \"y";
            var settings = new UnregisteredSettings(
                new SettingDefinitions(new SettingDefinition[0]),
                ConfigDocument.Parse(string.Concat(
                    keys.Select(k => k + "=" + value + ",\r\n"))));
            foreach (UnregisteredSetting setting in settings.Items)
            {
                setting.Type = SettingType.Choice;
            }

            SettingDefinitions definitions =
                SettingDefinitions.Parse(settings.CreateDefinitions(settings.Items).ToJson());

            CollectionAssert.AreEqual(keys, definitions.Items.Select(d => d.Key).ToArray());
            foreach (SettingDefinition definition in definitions.Items)
            {
                Assert.AreEqual(value, ((ChoiceDefinition)definition).Options.Single());
                Assert.IsNull(definition.SpecifiedInitialValue);
            }
        }

        [TestMethod]
        public void 想定していない例外の内容を表示しない()
        {
            string message = null;
            try
            {
                throw new InvalidOperationException(Secret, new Exception(Secret));
            }
            catch (InvalidOperationException ex)
            {
                message = UnexpectedErrors.CreateMessage(ex);
            }
            StringAssert.Contains(message, "System.InvalidOperationException");
            StringAssert.Contains(message, "SecurityTests");
            AssertHidden(message, Secret);
            AssertHidden(UnexpectedErrors.CreateMessage(null), Secret);
        }

        [TestMethod]
        public void NETFramework以外のライブラリを使わない()
        {
            string[] allowed =
            {
                "Accessibility", "mscorlib", "System", "System.Core", "System.Drawing", "System.Web.Extensions", "System.Windows.Forms"
            };

            string[] others = typeof(MainForm).Assembly.GetReferencedAssemblies()
                .Select(a => a.Name).Except(allowed).ToArray();

            Assert.AreEqual(string.Empty, string.Join(", ", others));
        }

        private static T AssertError<T>(Action action) where T : Exception
        {
            try
            {
                action();
            }
            catch (T ex)
            {
                return ex;
            }
            Assert.Fail(typeof(T).Name + " が発生しませんでした。");
            return null;
        }

        /// <summary>原因の例外も含めて、値が含まれないことを確かめます。</summary>
        private static void AssertHidden(Exception error, string secret)
        {
            for (Exception ex = error; ex != null; ex = ex.InnerException)
            {
                AssertHidden(ex.Message, secret);
            }
        }

        private static void AssertHidden(string text, params string[] secrets)
        {
            Assert.IsNotNull(text);
            foreach (string secret in secrets)
            {
                Assert.IsFalse(text.Contains(secret), text);
            }
        }
    }
}
