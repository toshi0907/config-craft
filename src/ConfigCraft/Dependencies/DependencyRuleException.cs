using System;

namespace ConfigCraft.Dependencies
{
    /// <summary>依存関係の一覧の中の、特定の依存関係に誤りがあることを表します。</summary>
    internal sealed class DependencyRuleException : ArgumentException
    {
        public DependencyRuleException(int ruleIndex, string message)
            : base(message)
        {
            RuleIndex = ruleIndex;
        }

        /// <summary>誤りのある依存関係の、一覧の中の位置（0から始まる）。</summary>
        public int RuleIndex { get; private set; }
    }
}
