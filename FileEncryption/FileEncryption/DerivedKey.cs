using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace FileEncryption
{
    /// <summary>
    /// パスワードから作った鍵一式。
    ///
    /// 1. パスワード(Unicode 正規化 NFC → UTF-8)とソルトから PBKDF2-HMAC-SHA256 で 32 バイトの親鍵を作る
    /// 2. 親鍵を HMAC-SHA256 の鍵にして、用途ごとのラベルから別々の鍵を作る
    ///    暗号鍵(AES-256)・MAC 鍵(HMAC-SHA256)・パスワード確認値
    /// 暗号鍵と MAC 鍵は互いに独立していて、片方からもう片方は分からない。
    /// </summary>
    internal sealed class DerivedKey : IDisposable
    {
        private static readonly byte[] _encryptionLabel = Encoding.ASCII.GetBytes("FileEncryption/v1/encryption");
        private static readonly byte[] _macLabel = Encoding.ASCII.GetBytes("FileEncryption/v1/mac");
        private static readonly byte[] _verifierLabel = Encoding.ASCII.GetBytes("FileEncryption/v1/verifier");

        private DerivedKey(byte[] salt, int iterations, byte[] masterKey)
        {
            Salt = salt;
            Iterations = iterations;
            using (HMACSHA256 hmac = new HMACSHA256(masterKey))
            {
                EncryptionKey = hmac.ComputeHash(_encryptionLabel);
                MacKey = hmac.ComputeHash(_macLabel);
                Verifier = hmac.ComputeHash(_verifierLabel);
            }
        }

        public byte[] Salt { get; }
        public int Iterations { get; }
        public byte[] EncryptionKey { get; }
        public byte[] MacKey { get; }
        public byte[] Verifier { get; }

        /// <summary>新しいランダムなソルトで鍵を作る(暗号化用)。</summary>
        public static DerivedKey Create(string password, int iterations)
        {
            byte[] salt = new byte[FileHeader.DefaultSaltLength];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }
            return Derive(password, salt, iterations);
        }

        /// <summary>指定したソルトと反復回数で鍵を作る(復号用)。</summary>
        public static DerivedKey Derive(string password, byte[] salt, int iterations)
        {
            if (string.IsNullOrEmpty(password))
            {
                throw new ArgumentException("パスワードが空");
            }
            if (iterations < FileHeader.MinIterations || iterations > FileHeader.MaxIterations)
            {
                throw new ArgumentOutOfRangeException(nameof(iterations));
            }

            byte[] passwordBytes = Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormC));
            byte[] masterKey = null;
            try
            {
                masterKey = Pbkdf2Sha256(passwordBytes, salt, iterations, 32);
                return new DerivedKey((byte[])salt.Clone(), iterations, masterKey);
            }
            finally
            {
                Array.Clear(passwordBytes, 0, passwordBytes.Length);
                if (masterKey != null)
                {
                    Array.Clear(masterKey, 0, masterKey.Length);
                }
            }
        }

        /// <summary>
        /// PBKDF2-HMAC-SHA256。Windows 標準の CNG(bcrypt.dll)で計算する。
        /// .NET Framework の Rfc2898DeriveBytes は同じ計算が約5倍遅いため(60万回で約3秒)、
        /// CNG が使えないときだけ Rfc2898DeriveBytes に切り替える。どちらも結果は同じ(テストで確認)。
        /// </summary>
        internal static byte[] Pbkdf2Sha256(byte[] password, byte[] salt, int iterations, int length)
        {
            try
            {
                return Pbkdf2Sha256Native(password, salt, iterations, length);
            }
            catch (DllNotFoundException)
            {
                return Pbkdf2Sha256Managed(password, salt, iterations, length);
            }
            catch (EntryPointNotFoundException)
            {
                return Pbkdf2Sha256Managed(password, salt, iterations, length);
            }
        }

        internal static byte[] Pbkdf2Sha256Managed(byte[] password, byte[] salt, int iterations, int length)
        {
            using (Rfc2898DeriveBytes pbkdf2 = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
            {
                return pbkdf2.GetBytes(length);
            }
        }

        internal static byte[] Pbkdf2Sha256Native(byte[] password, byte[] salt, int iterations, int length)
        {
            IntPtr algorithm;
            int status = NativeMethods.BCryptOpenAlgorithmProvider(out algorithm, "SHA256", null, NativeMethods.BCRYPT_ALG_HANDLE_HMAC_FLAG);
            if (status != 0)
            {
                throw new CryptographicException("BCryptOpenAlgorithmProvider に失敗: 0x" + status.ToString("X8"));
            }
            try
            {
                byte[] key = new byte[length];
                status = NativeMethods.BCryptDeriveKeyPBKDF2(algorithm, password, password.Length, salt, salt.Length, (ulong)iterations, key, key.Length, 0);
                if (status != 0)
                {
                    throw new CryptographicException("BCryptDeriveKeyPBKDF2 に失敗: 0x" + status.ToString("X8"));
                }
                return key;
            }
            finally
            {
                NativeMethods.BCryptCloseAlgorithmProvider(algorithm, 0);
            }
        }

        public void Dispose()
        {
            Array.Clear(EncryptionKey, 0, EncryptionKey.Length);
            Array.Clear(MacKey, 0, MacKey.Length);
        }

        private static class NativeMethods
        {
            internal const int BCRYPT_ALG_HANDLE_HMAC_FLAG = 0x00000008;

            [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
            internal static extern int BCryptOpenAlgorithmProvider(out IntPtr phAlgorithm, string pszAlgId, string pszImplementation, int dwFlags);

            [DllImport("bcrypt.dll")]
            internal static extern int BCryptDeriveKeyPBKDF2(IntPtr hPrf, byte[] pbPassword, int cbPassword, byte[] pbSalt, int cbSalt,
                ulong cIterations, byte[] pbDerivedKey, int cbDerivedKey, int dwFlags);

            [DllImport("bcrypt.dll")]
            internal static extern int BCryptCloseAlgorithmProvider(IntPtr hAlgorithm, int dwFlags);
        }
    }
}
