using System;

namespace FileEncryption
{
    /// <summary>暗号化/復号に失敗した理由。</summary>
    internal enum CryptoError
    {
        /// <summary>このツールで暗号化したファイルではない(先頭のマジックが違う)。</summary>
        NotEncryptedFile,
        /// <summary>新しい版のツールで作られたなど、対応していない形式。</summary>
        UnsupportedFormat,
        /// <summary>途中で切れている・長さが合わないなど、ファイルが壊れている。</summary>
        Corrupted,
        /// <summary>パスワードが違う。</summary>
        WrongPassword,
        /// <summary>パスワードは合っているが、中身が書き換わっている(改ざん・破損)。</summary>
        Tampered,
    }

    /// <summary>暗号化ファイルの読み書きで起きた、利用者に理由を伝えるべきエラー。</summary>
    internal sealed class CryptoFileException : Exception
    {
        public CryptoFileException(CryptoError error)
            : base(GetMessage(error))
        {
            Error = error;
        }

        public CryptoError Error { get; }

        internal static string GetMessage(CryptoError error)
        {
            switch (error)
            {
                case CryptoError.NotEncryptedFile:
                    return "このツールで暗号化したファイルではありません";
                case CryptoError.UnsupportedFormat:
                    return "対応していない形式です(新しい版のツールで作られた可能性があります)";
                case CryptoError.Corrupted:
                    return "ファイルが壊れているか、途中で切れています";
                case CryptoError.WrongPassword:
                    return "パスワードが違います";
                case CryptoError.Tampered:
                    return "ファイルが改ざんされているか、壊れています(パスワードは合っています)";
                default:
                    return error.ToString();
            }
        }
    }
}
