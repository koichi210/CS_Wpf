namespace FileEncryption
{
    /// <summary>実行前の入力チェック。画面から切り離してテストできるようにしてある。</summary>
    internal static class InputValidator
    {
        /// <summary>これより短いパスワードで暗号化するときは、続けてよいか確認する。</summary>
        internal const int RecommendedMinPasswordLength = 8;

        /// <summary>実行できない入力なら、その理由を返す。問題なければ null。</summary>
        public static string Validate(CryptoMode mode, int targetCount, string password, string confirmPassword)
        {
            if (targetCount == 0)
            {
                return "ファイルかフォルダをドラッグ＆ドロップしてください";
            }
            if (string.IsNullOrEmpty(password))
            {
                return "パスワードを入力してください";
            }
            if (mode == CryptoMode.Encrypt && password != confirmPassword)
            {
                return "パスワードと確認用のパスワードが一致しません";
            }
            return null;
        }

        /// <summary>暗号化のとき、パスワードが短すぎて確認を出すべきか。</summary>
        public static bool IsWeakPassword(string password)
        {
            return password != null && password.Length < RecommendedMinPasswordLength;
        }
    }
}
