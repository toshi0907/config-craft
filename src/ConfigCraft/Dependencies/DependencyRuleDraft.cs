namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 編集中の1つの依存関係。誤りのある途中の内容も保持できるように、数字も入力した文字列のまま持ちます。
    /// 対象の種類に合わない効果も、対象を戻した時のために保持しますが、保存する内容には含めません。
    /// </summary>
    public sealed class DependencyRuleDraft
    {
        internal DependencyRuleDraft()
        {
            Condition = new ConditionDraft(ConditionKind.All);
            Options = string.Empty;
            Minimum = string.Empty;
            Maximum = string.Empty;
            AssignedValue = string.Empty;
            AssignedChecked = true;
        }

        /// <summary>対象の設定のキー。まだ選んでいなければ null。</summary>
        public string TargetKey { get; set; }

        /// <summary>一番外側の条件。種類は常に All か Any です。</summary>
        public ConditionDraft Condition { get; private set; }

        /// <summary>対象を無効にするかどうか。</summary>
        public bool Disables { get; set; }

        /// <summary>対象を必須にするかどうか。</summary>
        public bool Requires { get; set; }

        /// <summary>選択肢を変えるかどうか。</summary>
        public bool HasOptions { get; set; }

        /// <summary>変更後の選択肢。1行に1つ書きます。空の行は空の選択肢です。最後の改行は無視します。</summary>
        public string Options { get; set; }

        /// <summary>変更後の最小値。空なら変えません。</summary>
        public string Minimum { get; set; }

        /// <summary>変更後の最大値。空なら変えません。</summary>
        public string Maximum { get; set; }

        /// <summary>条件を満たした時に値を設定するかどうか。</summary>
        public bool HasAssignedValue { get; set; }

        /// <summary>条件を満たした時に設定する値。</summary>
        public string AssignedValue { get; set; }

        /// <summary>条件を満たした時に、対象のチェックを変えるかどうか。</summary>
        public bool HasAssignedChecked { get; set; }

        /// <summary>条件を満たした時に、対象のチェックを付けるか外すか。</summary>
        public bool AssignedChecked { get; set; }
    }
}
