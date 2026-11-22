using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

namespace FileEncryption
{
    /// <summary>
    /// ストリーム単位の暗号化/復号。中身を一度に全部メモリへ載せず、1MB ずつ処理する。
    /// 方式は AES-256-CBC(PKCS7)で暗号化してから、ヘッダ＋暗号文に HMAC-SHA256 を付ける encrypt-then-MAC。
    /// (.NET Framework には AesGcm が無いため)
    /// </summary>
    internal static class FileCrypto
    {
        /// <summary>PBKDF2 の既定の反復回数(OWASP の 2023 年の推奨値)。</summary>
        internal const int DefaultIterations = 600000;
        internal const int TagLength = 32;
        private const int _blockSize = 16;
        private const int _bufferSize = 1024 * 1024;

        /// <summary>
        /// input を最後まで暗号化して output に書く。onProgress には読んだバイト数を都度渡す。
        /// </summary>
        public static void Encrypt(Stream input, Stream output, DerivedKey key, CancellationToken cancel, Action<long> onProgress = null)
        {
            byte[] iv = new byte[FileHeader.IvLength];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(iv);
            }
            FileHeader header = new FileHeader
            {
                Iterations = key.Iterations,
                Salt = key.Salt,
                Iv = iv,
                Verifier = key.Verifier,
            };
            byte[] headerBytes = header.ToBytes();

            using (HMACSHA256 hmac = new HMACSHA256(key.MacKey))
            using (Aes aes = CreateAes())
            using (ICryptoTransform encryptor = aes.CreateEncryptor(key.EncryptionKey, iv))
            {
                output.Write(headerBytes, 0, headerBytes.Length);
                hmac.TransformBlock(headerBytes, 0, headerBytes.Length, null, 0);

                byte[] buffer = new byte[_bufferSize];
                byte[] encrypted = new byte[_bufferSize + _blockSize];
                while (true)
                {
                    cancel.ThrowIfCancellationRequested();
                    int read = StreamUtil.ReadFull(input, buffer, 0, buffer.Length);
                    if (read == buffer.Length)
                    {
                        // バッファ長は16の倍数なので、満杯のときはパディング無しでそのまま変換できる
                        int written = encryptor.TransformBlock(buffer, 0, read, encrypted, 0);
                        WriteAndMac(output, hmac, encrypted, written);
                        onProgress?.Invoke(read);
                        continue;
                    }

                    byte[] last = encryptor.TransformFinalBlock(buffer, 0, read);
                    WriteAndMac(output, hmac, last, last.Length);
                    onProgress?.Invoke(read);
                    break;
                }

                hmac.TransformFinalBlock(new byte[0], 0, 0);
                output.Write(hmac.Hash, 0, TagLength);
                Array.Clear(buffer, 0, buffer.Length);
            }
        }

        /// <summary>
        /// input(先頭から読める・シーク可能なストリーム)を復号して output に書く。
        ///
        /// 1 周目でパスワード確認値と MAC を全部照合し、合っていたときだけ 2 周目で復号して output に書く。
        /// つまりパスワード違い・改ざん・途中で切れたファイルは、output に 1 バイトも書く前に CryptoFileException になる。
        /// 2 周目でも MAC を計算し直し、1 周目と 2 周目の間に中身が変わっていたら最後に Tampered を投げる
        /// (呼び出し側は書きかけの output を捨てること。FileProcessor は一時ファイルに書いてから名前を付けている)。
        ///
        /// keyProvider にはヘッダ(ソルトと反復回数)を渡すので、それに合う鍵を返す(同じソルトの鍵を使い回せるように外から渡す)。
        /// onProgress には 1 周目・2 周目それぞれで読んだバイト数を渡す(合計で暗号文の約2倍)。
        /// </summary>
        public static void Decrypt(Stream input, Stream output, Func<FileHeader, DerivedKey> keyProvider, CancellationToken cancel, Action<long> onProgress = null)
        {
            long start = input.Position;
            byte[] headerBytes;
            FileHeader header = FileHeader.Read(input, out headerBytes);

            long cipherLength = input.Length - start - headerBytes.Length - TagLength;
            if (cipherLength < _blockSize || cipherLength % _blockSize != 0)
            {
                throw new CryptoFileException(CryptoError.Corrupted);
            }

            DerivedKey key = keyProvider(header);
            if (!StreamUtil.FixedTimeEquals(key.Verifier, header.Verifier))
            {
                throw new CryptoFileException(CryptoError.WrongPassword);
            }

            long cipherStart = start + headerBytes.Length;
            byte[] buffer = new byte[_bufferSize];

            // 1 周目: MAC の照合だけ(何も書かない)
            byte[] expectedTag = ComputeTag(input, key, headerBytes, cipherLength, buffer, cancel, onProgress, out byte[] storedTag);
            if (!StreamUtil.FixedTimeEquals(expectedTag, storedTag))
            {
                throw new CryptoFileException(CryptoError.Tampered);
            }

            // 2 周目: 復号して書き出す
            input.Position = cipherStart;
            using (HMACSHA256 hmac = new HMACSHA256(key.MacKey))
            using (Aes aes = CreateAes())
            using (ICryptoTransform decryptor = aes.CreateDecryptor(key.EncryptionKey, header.Iv))
            {
                hmac.TransformBlock(headerBytes, 0, headerBytes.Length, null, 0);
                byte[] decrypted = new byte[_bufferSize + _blockSize];
                long remaining = cipherLength;
                while (remaining > 0)
                {
                    cancel.ThrowIfCancellationRequested();
                    int toRead = (int)Math.Min(buffer.Length, remaining);
                    int read = StreamUtil.ReadFull(input, buffer, 0, toRead);
                    if (read < toRead)
                    {
                        throw new CryptoFileException(CryptoError.Corrupted);
                    }
                    hmac.TransformBlock(buffer, 0, read, null, 0);
                    remaining -= read;

                    // パディング除去のため、復号器は最後の1ブロックを次の呼び出しまで持ち越すことがある。書いた分だけ出力する
                    int written = decryptor.TransformBlock(buffer, 0, read, decrypted, 0);
                    output.Write(decrypted, 0, written);
                    onProgress?.Invoke(read);
                }

                byte[] last;
                try
                {
                    last = decryptor.TransformFinalBlock(new byte[0], 0, 0);
                }
                catch (CryptographicException)
                {
                    // MAC が合っていればここには来ないはず(2 周目の間に書き換えられた場合など)
                    throw new CryptoFileException(CryptoError.Tampered);
                }
                output.Write(last, 0, last.Length);
                Array.Clear(last, 0, last.Length);
                Array.Clear(decrypted, 0, decrypted.Length);

                hmac.TransformFinalBlock(new byte[0], 0, 0);
                if (!StreamUtil.FixedTimeEquals(hmac.Hash, expectedTag))
                {
                    throw new CryptoFileException(CryptoError.Tampered);
                }
            }
        }

        /// <summary>
        /// 暗号化済みファイルを、パスワードで MAC まで照合する(書き出しはしない)。
        /// 暗号化直後に「ちゃんと戻せるファイルになっているか」を確かめるのに使う。
        /// </summary>
        public static void Verify(Stream input, Func<FileHeader, DerivedKey> keyProvider, CancellationToken cancel)
        {
            long start = input.Position;
            byte[] headerBytes;
            FileHeader header = FileHeader.Read(input, out headerBytes);
            long cipherLength = input.Length - start - headerBytes.Length - TagLength;
            if (cipherLength < _blockSize || cipherLength % _blockSize != 0)
            {
                throw new CryptoFileException(CryptoError.Corrupted);
            }
            DerivedKey key = keyProvider(header);
            if (!StreamUtil.FixedTimeEquals(key.Verifier, header.Verifier))
            {
                throw new CryptoFileException(CryptoError.WrongPassword);
            }
            byte[] expectedTag = ComputeTag(input, key, headerBytes, cipherLength, new byte[_bufferSize], cancel, null, out byte[] storedTag);
            if (!StreamUtil.FixedTimeEquals(expectedTag, storedTag))
            {
                throw new CryptoFileException(CryptoError.Tampered);
            }
        }

        // ストリームの現在位置(暗号文の先頭)から暗号文を読んで HMAC を計算し、続く保存済みのタグも読む
        private static byte[] ComputeTag(Stream input, DerivedKey key, byte[] headerBytes, long cipherLength, byte[] buffer,
            CancellationToken cancel, Action<long> onProgress, out byte[] storedTag)
        {
            using (HMACSHA256 hmac = new HMACSHA256(key.MacKey))
            {
                hmac.TransformBlock(headerBytes, 0, headerBytes.Length, null, 0);
                long remaining = cipherLength;
                while (remaining > 0)
                {
                    cancel.ThrowIfCancellationRequested();
                    int toRead = (int)Math.Min(buffer.Length, remaining);
                    int read = StreamUtil.ReadFull(input, buffer, 0, toRead);
                    if (read < toRead)
                    {
                        throw new CryptoFileException(CryptoError.Corrupted);
                    }
                    hmac.TransformBlock(buffer, 0, read, null, 0);
                    remaining -= read;
                    onProgress?.Invoke(read);
                }
                hmac.TransformFinalBlock(new byte[0], 0, 0);

                storedTag = new byte[TagLength];
                if (StreamUtil.ReadFull(input, storedTag, 0, TagLength) < TagLength)
                {
                    throw new CryptoFileException(CryptoError.Corrupted);
                }
                return hmac.Hash;
            }
        }

        private static void WriteAndMac(Stream output, HMACSHA256 hmac, byte[] data, int count)
        {
            if (count == 0)
            {
                return;
            }
            output.Write(data, 0, count);
            hmac.TransformBlock(data, 0, count, null, 0);
        }

        private static Aes CreateAes()
        {
            Aes aes = Aes.Create();
            aes.KeySize = 256;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            return aes;
        }
    }
}
