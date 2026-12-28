using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Definitions;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 依存関係が成立する条件を表します。
    /// </summary>
    public abstract class DependencyCondition
    {
        /// <summary>条件の中で値を参照する設定の定義。</summary>
        public abstract IEnumerable<SettingDefinition> ReferencedDefinitions { get; }

        /// <summary>条件を満たすかどうかを返します。</summary>
        /// <param name="getValue">キーから値を返す関数。無効な設定と、チェックを外した設定には null を返します。</param>
        public abstract bool IsSatisfied(Func<string, string> getValue);
    }

    /// <summary>1つの設定の値と、決まった値との比べ方。</summary>
    public enum ComparisonOperator
    {
        /// <summary>一致する。</summary>
        Equal,

        /// <summary>一致しない。</summary>
        NotEqual,

        /// <summary>決まった値以上。</summary>
        AtLeast,

        /// <summary>決まった値以下。</summary>
        AtMost
    }

    /// <summary>
    /// 1つの設定の値を、決まった値と比べる条件。
    /// 数字の設定は数として比べるため、「7」と「007」は一致します。
    /// </summary>
    public sealed class ComparisonCondition : DependencyCondition
    {
        private readonly bool _isNumber;
        private readonly decimal _number;

        /// <param name="definition">値を参照する設定の定義。</param>
        /// <param name="comparison">比べ方。</param>
        /// <param name="value">比べる相手の値。</param>
        /// <exception cref="ArgumentException">設定の種類に合わない比べ方か値です。</exception>
        public ComparisonCondition(SettingDefinition definition, ComparisonOperator comparison, string value)
        {
            if (definition == null)
            {
                throw new ArgumentNullException("definition");
            }
            value = EntryLine.NormalizeValue(value, "比べる値");

            _isNumber = definition is NumberDefinition;
            if (_isNumber && !NumberDefinition.TryParse(value, out _number))
            {
                throw new ArgumentException(
                    string.Format("「{0}」と比べる値が数字ではありません。", definition.Key));
            }
            if (!_isNumber && (comparison == ComparisonOperator.AtLeast || comparison == ComparisonOperator.AtMost))
            {
                throw new ArgumentException(
                    string.Format("「{0}」は数字の設定ではないため、大小を比べられません。", definition.Key));
            }
            if (definition is FlagDefinition || definition is FixedDefinition)
            {
                string error = definition.Validate(value);
                if (error != null)
                {
                    throw new ArgumentException(string.Format("「{0}」と比べる値: {1}", definition.Key, error));
                }
            }
            Definition = definition;
            Comparison = comparison;
            Value = value;
        }

        /// <summary>値を参照する設定の定義。</summary>
        public SettingDefinition Definition { get; private set; }

        public ComparisonOperator Comparison { get; private set; }

        /// <summary>比べる相手の値。</summary>
        public string Value { get; private set; }

        public override IEnumerable<SettingDefinition> ReferencedDefinitions
        {
            get { return new[] { Definition }; }
        }

        /// <remarks>設定ファイルに書かない設定の値は、空として比べます。数字の設定の値が空や数字以外なら、どの値とも一致せず、大小の条件も満たしません。</remarks>
        public override bool IsSatisfied(Func<string, string> getValue)
        {
            string actual = getValue(Definition.Key) ?? string.Empty;
            decimal number = 0;
            bool isComparable = !_isNumber || NumberDefinition.TryParse(actual, out number);
            switch (Comparison)
            {
                case ComparisonOperator.Equal:
                    return isComparable && IsEqual(actual, number);
                case ComparisonOperator.NotEqual:
                    return !(isComparable && IsEqual(actual, number));
                case ComparisonOperator.AtLeast:
                    return isComparable && number >= _number;
                case ComparisonOperator.AtMost:
                    return isComparable && number <= _number;
                default:
                    throw new InvalidOperationException("未対応の比べ方です: " + Comparison);
            }
        }

        private bool IsEqual(string actual, decimal number)
        {
            return _isNumber ? number == _number : actual == Value;
        }
    }

    /// <summary>
    /// 1つの設定を、設定ファイルに書くかどうかを調べる条件。
    /// チェックを外した設定のほか、無効な設定と、カテゴリのチェックが外れて非表示の設定も、書かないものとして扱います。
    /// </summary>
    public sealed class CheckedCondition : DependencyCondition
    {
        /// <param name="definition">調べる設定の定義。</param>
        /// <param name="isChecked">書く時に満たすなら true、書かない時に満たすなら false。</param>
        /// <exception cref="ArgumentException">固定値の設定です。行を書くかどうかは、値を比べる条件で調べられます。</exception>
        public CheckedCondition(SettingDefinition definition, bool isChecked)
        {
            if (definition == null)
            {
                throw new ArgumentNullException("definition");
            }
            if (definition is FixedDefinition)
            {
                throw new ArgumentException(string.Format(
                    "「{0}」は fixed の設定のため、「checked」は使えません。値が 1 か 0 かを比べてください。", definition.Key));
            }
            Definition = definition;
            IsChecked = isChecked;
        }

        /// <summary>調べる設定の定義。</summary>
        public SettingDefinition Definition { get; private set; }

        /// <summary>書く時に満たすなら true、書かない時に満たすなら false。</summary>
        public bool IsChecked { get; private set; }

        public override IEnumerable<SettingDefinition> ReferencedDefinitions
        {
            get { return new[] { Definition }; }
        }

        public override bool IsSatisfied(Func<string, string> getValue)
        {
            return getValue(Definition.Key) != null == IsChecked;
        }
    }

    /// <summary>複数の条件の組み合わせ方。</summary>
    public enum ConditionCombination
    {
        /// <summary>すべての条件を満たす。</summary>
        All,

        /// <summary>いずれかの条件を満たす。</summary>
        Any
    }

    /// <summary>複数の条件を組み合わせた条件。</summary>
    public sealed class CompositeCondition : DependencyCondition
    {
        /// <exception cref="ArgumentException">条件が1つもありません。</exception>
        public CompositeCondition(ConditionCombination combination, IEnumerable<DependencyCondition> conditions)
        {
            if (conditions == null)
            {
                throw new ArgumentNullException("conditions");
            }
            Combination = combination;
            Conditions = new ReadOnlyCollection<DependencyCondition>(conditions.ToList());
            if (Conditions.Count == 0)
            {
                throw new ArgumentException("組み合わせる条件がありません。", "conditions");
            }
        }

        public ConditionCombination Combination { get; private set; }

        public ReadOnlyCollection<DependencyCondition> Conditions { get; private set; }

        public override IEnumerable<SettingDefinition> ReferencedDefinitions
        {
            get { return Conditions.SelectMany(c => c.ReferencedDefinitions).Distinct(); }
        }

        public override bool IsSatisfied(Func<string, string> getValue)
        {
            return Combination == ConditionCombination.All
                ? Conditions.All(c => c.IsSatisfied(getValue))
                : Conditions.Any(c => c.IsSatisfied(getValue));
        }
    }
}
