using System;
using ConfigCraft.Config;
using ConfigCraft.Definitions;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 1つの依存関係を表します。条件を満たす間、対象の設定に効果を与えます。作成後に内容は変わりません。
    /// </summary>
    public sealed class DependencyRule
    {
        /// <param name="target">効果を与える対象の設定の定義。</param>
        /// <param name="condition">条件。</param>
        /// <param name="disables">対象を無効にするかどうか。</param>
        /// <param name="requires">対象を必須にするかどうか。</param>
        /// <param name="definition">選択肢や数字の範囲を変えた、対象の定義。変えない場合は null。</param>
        /// <param name="assignedValue">条件を満たした時に対象へ設定する値。設定しない場合は null。</param>
        /// <param name="assignedChecked">条件を満たした時に、対象のチェックを付けるか外すか。変えない場合は null。</param>
        /// <exception cref="ArgumentException">
        /// 条件が対象自身を参照しているか、変更後の定義のキーか種類が対象と異なるか、固定値の設定のチェックを変えようとしています。
        /// </exception>
        public DependencyRule(
            SettingDefinition target,
            DependencyCondition condition,
            bool disables = false,
            bool requires = false,
            SettingDefinition definition = null,
            string assignedValue = null,
            bool? assignedChecked = null)
        {
            if (target == null)
            {
                throw new ArgumentNullException("target");
            }
            if (condition == null)
            {
                throw new ArgumentNullException("condition");
            }
            foreach (SettingDefinition source in condition.ReferencedDefinitions)
            {
                if (source.Key == target.Key)
                {
                    throw new ArgumentException(
                        string.Format("「{0}」の条件に、その設定自身は使えません。", target.Key));
                }
            }
            if (definition != null
                && (definition.Key != target.Key || definition.GetType() != target.GetType()))
            {
                throw new ArgumentException(
                    string.Format("「{0}」とキーか種類が異なる定義には変えられません。", target.Key));
            }
            if (assignedChecked != null && target is FixedDefinition)
            {
                throw new ArgumentException(string.Format(
                    "「{0}」は fixed の設定のため、チェックは値で変えてください。", target.Key));
            }
            Target = target;
            Condition = condition;
            Disables = disables;
            Requires = requires;
            Definition = definition;
            AssignedValue = assignedValue == null ? null : EntryLine.NormalizeValue(assignedValue, "自動設定する値");
            AssignedChecked = assignedChecked;
        }

        /// <summary>効果を与える対象の設定の定義。</summary>
        public SettingDefinition Target { get; private set; }

        public DependencyCondition Condition { get; private set; }

        /// <summary>対象を無効にするかどうか。</summary>
        public bool Disables { get; private set; }

        /// <summary>対象を必須にするかどうか。</summary>
        public bool Requires { get; private set; }

        /// <summary>選択肢や数字の範囲を変えた、対象の定義。変えない場合は null。</summary>
        public SettingDefinition Definition { get; private set; }

        /// <summary>条件を満たした時に対象へ設定する値。設定しない場合は null。</summary>
        public string AssignedValue { get; private set; }

        /// <summary>条件を満たした時に、対象のチェックを付けるか外すか。変えない場合は null。</summary>
        public bool? AssignedChecked { get; private set; }
    }
}
