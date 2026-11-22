using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace FileEncryption.Tests
{
    internal static class TestUtil
    {
        // テストは速さ優先で、反復回数を下限(1000回)にする。本番の既定は 600,000 回
        internal const int FastIterations = FileHeader.MinIterations;

        public static byte[] RandomBytes(int length, int seed)
        {
            byte[] bytes = new byte[length];
            new Random(seed).NextBytes(bytes);
            return bytes;
        }

        public static byte[] EncryptBytes(byte[] plain, DerivedKey key)
        {
            using (MemoryStream input = new MemoryStream(plain))
            using (MemoryStream output = new MemoryStream())
            {
                FileCrypto.Encrypt(input, output, key, CancellationToken.None);
                return output.ToArray();
            }
        }

        /// <summary>復号する。例外が出たときも、それまでに書かれた出力を written で返す。</summary>
        public static byte[] DecryptBytes(byte[] encrypted, string password, out byte[] written)
        {
            using (MemoryStream input = new MemoryStream(encrypted))
            using (MemoryStream output = new MemoryStream())
            {
                try
                {
                    FileCrypto.Decrypt(input, output, h => DerivedKey.Derive(password, h.Salt, h.Iterations), CancellationToken.None);
                    return output.ToArray();
                }
                finally
                {
                    written = output.ToArray();
                }
            }
        }

        public static bool BytesEqual(byte[] a, byte[] b)
        {
            return a.Length == b.Length && a.SequenceEqual(b);
        }
    }

    /// <summary>テストごとの作業フォルダ。Dispose で丸ごと消す。</summary>
    internal sealed class TempFolder : IDisposable
    {
        public TempFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "FileEncryptionTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public string Combine(params string[] parts)
        {
            return System.IO.Path.Combine(new[] { Path }.Concat(parts).ToArray());
        }

        /// <summary>フォルダ内の全ファイル(相対パス、並べ替え済み)。</summary>
        public string[] ListFiles()
        {
            return Directory.GetFiles(Path, "*", SearchOption.AllDirectories)
                .Select(f => f.Substring(Path.Length + 1))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
