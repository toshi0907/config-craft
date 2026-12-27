using System;
using System.Collections.Generic;
using System.Linq;
using ConfigCraft.Definitions;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 設定の定義の変更に合わせて、依存関係ファイル（JSON）の内容を書き換えます。
    /// </summary>
    internal static class DependencyFileRewriter
    {
        /// <summary>
        /// 変わったキーを書き換え、削除された設定を対象か条件に使う依存関係を取り除きます。
        /// 書き換える所がなければ、<paramref name="json"/> をそのまま返します。
        /// 内容の誤りは検査しないため、<paramref name="root"/> を <see cref="DependencyFile.Read"/> で確かめてください。
        /// </summary>
        /// <param name="json">依存関係ファイルの内容。</param>
        /// <param name="root"><paramref name="json"/> を解析した内容。戻り値と同じ内容に書き換えます。</param>
        /// <param name="before">変更前の定義。</param>
        /// <param name="after">変更後の定義。</param>
        /// <param name="keyChanges">キーの変更。</param>
        /// <param name="removed">取り除いた依存関係の説明を加える一覧。</param>
        public static string Rewrite(
            string json,
            object root,
            SettingDefinitions before,
            SettingDefinitions after,
            NameChanges keyChanges,
            ICollection<string> removed)
        {
            // 変える所がないことが多いため、依存関係を1つずつ調べる前に確かめる。
            if (before.Items.All(d => keyChanges.GetCurrentName(d.Key) == d.Key && after.Find(d.Key) != null))
            {
                return json;
            }
            var properties = root as IDictionary<string, object>;
            object value;
            object[] rules = properties != null && properties.TryGetValue("dependencies", out value) ? value as object[] : null;
            if (rules == null)
            {
                return json;
            }

            bool changed = false;
            var remaining = new List<object>();
            for (int i = 0; i < rules.Length; i++)
            {
                List<Reference> references = FindReferences(rules[i]).ToList();
                bool usesRemoved = false;
                foreach (Reference reference in references.Where(r => before.Find(r.Key) != null))
                {
                    string current = keyChanges.GetCurrentName(reference.Key);
                    if (current == null || after.Find(current) == null)
                    {
                        usesRemoved = true;
                    }
                    else if (current != reference.Key)
                    {
                        reference.Replace(current);
                        changed = true;
                    }
                }
                if (usesRemoved)
                {
                    removed.Add(string.Format("{0}番目の依存関係（使っている設定: {1}）",
                        i + 1, string.Join("、", references.Select(r => r.Key).Distinct())));
                    changed = true;
                }
                else
                {
                    remaining.Add(rules[i]);
                }
            }
            if (!changed)
            {
                return json;
            }
            properties["dependencies"] = remaining.ToArray();
            return JsonText.WriteFile(properties);
        }

        private static IEnumerable<Reference> FindReferences(object item)
        {
            var rule = item as IDictionary<string, object>;
            object condition;
            if (rule == null)
            {
                return Enumerable.Empty<Reference>();
            }
            return FindReference(rule, "target").Concat(
                rule.TryGetValue("when", out condition)
                    ? FindConditionReferences(condition)
                    : Enumerable.Empty<Reference>());
        }

        private static IEnumerable<Reference> FindConditionReferences(object item)
        {
            var condition = item as IDictionary<string, object>;
            if (condition == null)
            {
                return Enumerable.Empty<Reference>();
            }
            IEnumerable<object> children = new[] { "all", "any" }
                .Where(condition.ContainsKey)
                .Select(name => condition[name] as object[])
                .Where(items => items != null)
                .SelectMany(items => items);
            return FindReference(condition, "key").Concat(children.SelectMany(FindConditionReferences));
        }

        private static IEnumerable<Reference> FindReference(IDictionary<string, object> properties, string name)
        {
            object value;
            var key = properties.TryGetValue(name, out value) ? value as string : null;
            return key == null
                ? Enumerable.Empty<Reference>()
                : new[] { new Reference(properties, name, key.Trim()) };
        }

        /// <summary>依存関係の中で、設定のキーを書いている所。</summary>
        private sealed class Reference
        {
            private readonly IDictionary<string, object> _properties;
            private readonly string _name;

            public Reference(IDictionary<string, object> properties, string name, string key)
            {
                _properties = properties;
                _name = name;
                Key = key;
            }

            /// <summary>書き換える前のキー。</summary>
            public string Key { get; private set; }

            public void Replace(string key)
            {
                _properties[_name] = key;
            }
        }
    }
}
