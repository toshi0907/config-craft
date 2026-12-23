using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 1つの依存関係を表します。条件を満たす間、対象の設定に効果を与えます。
    /// </summary>
    public sealed class DependencyRule
    {
        /// <exception cref="ArgumentException">条件が対象の設定そのものを参照しています。</exception>
        public DependencyRule(string targetKey, DependencyCondition condition)
        {
            if (targetKey == null)
            {
                throw new ArgumentNullException("targetKey");
            }
            if (condition == null)
            {
                throw new ArgumentNullException("condition");
            }
            if (condition.ReferencedKeys.Contains(targetKey))
            {
                throw new ArgumentException("「" + targetKey + "」の条件に、その設定自身は使えません。", "condition");
            }
            TargetKey = targetKey;
            Condition = condition;
        }

        /// <summary>効果を与える対象の設定のキー。</summary>
        public string TargetKey { get; private set; }

        public DependencyCondition Condition { get; private set; }

        /// <summary>対象を無効にするかどうか。</summary>
        public bool Disables { get; set; }

        /// <summary>対象を必須にするかどうか。</summary>
        public bool Requires { get; set; }

        /// <summary>対象の選択肢。変えない場合は null。</summary>
        public ReadOnlyCollection<string> Choices { get; set; }

        /// <summary>対象の数値の範囲。変えない場合は null。</summary>
        public NumberRange Range { get; set; }

        /// <summary>条件を満たした時に対象へ設定する値。設定しない場合は null。</summary>
        public string AssignedValue { get; set; }
    }

    /// <summary>数値の範囲。</summary>
    public sealed class NumberRange
    {
        /// <param name="minimum">最小値。定義どおりにする場合は null。</param>
        /// <param name="maximum">最大値。定義どおりにする場合は null。</param>
        /// <exception cref="ArgumentException">最小値が最大値を超えています。</exception>
        public NumberRange(decimal? minimum, decimal? maximum)
        {
            if (minimum > maximum)
            {
                throw new ArgumentException("最小値が最大値を超えています。");
            }
            Minimum = minimum;
            Maximum = maximum;
        }

        public decimal? Minimum { get; private set; }

        public decimal? Maximum { get; private set; }
    }
}
