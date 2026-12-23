using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 依存関係が成立する条件を表します。
    /// </summary>
    public abstract class DependencyCondition
    {
        /// <summary>条件の中で値を参照する設定のキー。</summary>
        public abstract IEnumerable<string> ReferencedKeys { get; }

        /// <summary>条件を満たすかどうかを返します。</summary>
        /// <param name="getValue">キーから値を返す関数。値のない設定には空文字列を返します。</param>
        public abstract bool IsSatisfied(Func<string, string> getValue);
    }

    /// <summary>1つの設定の値と、決まった値との比べ方。</summary>
    public enum ComparisonOperator
    {
        /// <summary>文字列として一致する。</summary>
        Equal,

        /// <summary>文字列として一致しない。</summary>
        NotEqual,

        /// <summary>数値として、決まった値以上。</summary>
        AtLeast,

        /// <summary>数値として、決まった値以下。</summary>
        AtMost
    }

    /// <summary>1つの設定の値を、決まった値と比べる条件。</summary>
    public sealed class ComparisonCondition : DependencyCondition
    {
        private readonly decimal _number;

        /// <exception cref="ArgumentException">数値の比較に、数値でない値が指定されています。</exception>
        public ComparisonCondition(string key, ComparisonOperator comparison, string value)
        {
            if (key == null)
            {
                throw new ArgumentNullException("key");
            }
            if (value == null)
            {
                throw new ArgumentNullException("value");
            }
            if (IsNumeric(comparison) && !TryParseNumber(value, out _number))
            {
                throw new ArgumentException("数値ではない値「" + value + "」とは大小を比べられません。", "value");
            }
            Key = key;
            Comparison = comparison;
            Value = value;
        }

        /// <summary>値を参照する設定のキー。</summary>
        public string Key { get; private set; }

        public ComparisonOperator Comparison { get; private set; }

        /// <summary>比べる相手の値。</summary>
        public string Value { get; private set; }

        public override IEnumerable<string> ReferencedKeys
        {
            get { return new[] { Key }; }
        }

        /// <remarks>大小の比較では、設定の値が空や数値以外なら満たさないものとします。</remarks>
        public override bool IsSatisfied(Func<string, string> getValue)
        {
            string actual = getValue(Key);
            decimal number;
            switch (Comparison)
            {
                case ComparisonOperator.Equal:
                    return actual == Value;
                case ComparisonOperator.NotEqual:
                    return actual != Value;
                case ComparisonOperator.AtLeast:
                    return TryParseNumber(actual, out number) && number >= _number;
                case ComparisonOperator.AtMost:
                    return TryParseNumber(actual, out number) && number <= _number;
                default:
                    throw new InvalidOperationException("未対応の比較方法です: " + Comparison);
            }
        }

        private static bool IsNumeric(ComparisonOperator comparison)
        {
            return comparison == ComparisonOperator.AtLeast || comparison == ComparisonOperator.AtMost;
        }

        private static bool TryParseNumber(string text, out decimal number)
        {
            const NumberStyles style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
            return decimal.TryParse(text, style, CultureInfo.InvariantCulture, out number);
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

        public override IEnumerable<string> ReferencedKeys
        {
            get { return Conditions.SelectMany(c => c.ReferencedKeys).Distinct(); }
        }

        public override bool IsSatisfied(Func<string, string> getValue)
        {
            return Combination == ConditionCombination.All
                ? Conditions.All(c => c.IsSatisfied(getValue))
                : Conditions.Any(c => c.IsSatisfied(getValue));
        }
    }
}
