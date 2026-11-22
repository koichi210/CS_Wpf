using System;
using System.IO;

namespace FileEncryption
{
    /// <summary>
    /// 暗号化ファイルの先頭に置くヘッダ。数値はすべてリトルエンディアン。
    ///
    ///  位置  長さ  内容
    ///   0     8   マジック "FENCRYPT"(ASCII)
    ///   8     1   形式バージョン(=1)
    ///   9     1   鍵導出方式(1 = PBKDF2-HMAC-SHA256)
    ///  10     1   暗号方式(1 = AES-256-CBC + HMAC-SHA256 の encrypt-then-MAC)
    ///  11     1   ソルトの長さ S(16〜64、今は32で書く)
    ///  12     4   PBKDF2 の反復回数
    ///  16     S   ソルト
    ///  16+S  16   IV(AES-CBC の初期化ベクトル、ファイルごとにランダム)
    ///  32+S  32   パスワード確認値(パスワード違いと改ざんを区別して伝えるためのもの)
    ///
    /// ヘッダの後ろに暗号文(PKCS7 パディング付き)、最後に 32 バイトの HMAC-SHA256(ヘッダ全体＋暗号文に対して計算)が続く。
    /// </summary>
    internal sealed class FileHeader
    {
        internal const byte CurrentVersion = 1;
        internal const byte KdfPbkdf2HmacSha256 = 1;
        internal const byte CipherAes256CbcHmacSha256 = 1;
        internal const int FixedPartLength = 16;
        internal const int DefaultSaltLength = 32;
        internal const int MinSaltLength = 16;
        internal const int MaxSaltLength = 64;
        internal const int IvLength = 16;
        internal const int VerifierLength = 32;
        internal const int MinIterations = 1000;
        // 細工したファイルで何分も固まらないよう、読み込み時の上限を決めておく(既定の600,000回の約16倍)
        internal const int MaxIterations = 10000000;

        private static readonly byte[] _magic = { (byte)'F', (byte)'E', (byte)'N', (byte)'C', (byte)'R', (byte)'Y', (byte)'P', (byte)'T' };

        internal static int MagicLength
        {
            get { return _magic.Length; }
        }

        public byte Version { get; set; } = CurrentVersion;
        public byte Kdf { get; set; } = KdfPbkdf2HmacSha256;
        public byte Cipher { get; set; } = CipherAes256CbcHmacSha256;
        public int Iterations { get; set; }
        public byte[] Salt { get; set; }
        public byte[] Iv { get; set; }
        public byte[] Verifier { get; set; }

        /// <summary>ヘッダ全体のバイト数。</summary>
        public int Length
        {
            get { return FixedPartLength + Salt.Length + IvLength + VerifierLength; }
        }

        /// <summary>ヘッダをバイト列にする。値がおかしければ ArgumentException。</summary>
        public byte[] ToBytes()
        {
            if (Salt == null || Salt.Length < MinSaltLength || Salt.Length > MaxSaltLength)
            {
                throw new ArgumentException("ソルトの長さが不正");
            }
            if (Iv == null || Iv.Length != IvLength)
            {
                throw new ArgumentException("IV の長さが不正");
            }
            if (Verifier == null || Verifier.Length != VerifierLength)
            {
                throw new ArgumentException("パスワード確認値の長さが不正");
            }
            if (Iterations < MinIterations || Iterations > MaxIterations)
            {
                throw new ArgumentException("反復回数が範囲外");
            }

            byte[] bytes = new byte[Length];
            Buffer.BlockCopy(_magic, 0, bytes, 0, _magic.Length);
            bytes[8] = Version;
            bytes[9] = Kdf;
            bytes[10] = Cipher;
            bytes[11] = (byte)Salt.Length;
            WriteInt32LittleEndian(bytes, 12, Iterations);
            int offset = FixedPartLength;
            Buffer.BlockCopy(Salt, 0, bytes, offset, Salt.Length);
            offset += Salt.Length;
            Buffer.BlockCopy(Iv, 0, bytes, offset, IvLength);
            offset += IvLength;
            Buffer.BlockCopy(Verifier, 0, bytes, offset, VerifierLength);
            return bytes;
        }

        /// <summary>
        /// ストリームの現在位置からヘッダを読む。読んだ生のバイト列(MAC 計算用)も返す。
        /// 形式が違う・壊れているときは CryptoFileException。
        /// </summary>
        public static FileHeader Read(Stream stream, out byte[] rawBytes)
        {
            byte[] fixedPart = new byte[FixedPartLength];
            int read = StreamUtil.ReadFull(stream, fixedPart, 0, fixedPart.Length);
            if (read < _magic.Length || !StartsWithMagic(fixedPart))
            {
                throw new CryptoFileException(CryptoError.NotEncryptedFile);
            }
            if (read < FixedPartLength)
            {
                throw new CryptoFileException(CryptoError.Corrupted);
            }
            if (fixedPart[8] != CurrentVersion || fixedPart[9] != KdfPbkdf2HmacSha256 || fixedPart[10] != CipherAes256CbcHmacSha256)
            {
                throw new CryptoFileException(CryptoError.UnsupportedFormat);
            }

            int saltLength = fixedPart[11];
            int iterations = ReadInt32LittleEndian(fixedPart, 12);
            if (saltLength < MinSaltLength || saltLength > MaxSaltLength || iterations < MinIterations || iterations > MaxIterations)
            {
                throw new CryptoFileException(CryptoError.Corrupted);
            }

            int restLength = saltLength + IvLength + VerifierLength;
            rawBytes = new byte[FixedPartLength + restLength];
            Buffer.BlockCopy(fixedPart, 0, rawBytes, 0, FixedPartLength);
            if (StreamUtil.ReadFull(stream, rawBytes, FixedPartLength, restLength) < restLength)
            {
                throw new CryptoFileException(CryptoError.Corrupted);
            }

            FileHeader header = new FileHeader
            {
                Version = fixedPart[8],
                Kdf = fixedPart[9],
                Cipher = fixedPart[10],
                Iterations = iterations,
                Salt = new byte[saltLength],
                Iv = new byte[IvLength],
                Verifier = new byte[VerifierLength],
            };
            int offset = FixedPartLength;
            Buffer.BlockCopy(rawBytes, offset, header.Salt, 0, saltLength);
            offset += saltLength;
            Buffer.BlockCopy(rawBytes, offset, header.Iv, 0, IvLength);
            offset += IvLength;
            Buffer.BlockCopy(rawBytes, offset, header.Verifier, 0, VerifierLength);
            return header;
        }

        /// <summary>ストリームの先頭がこのツールのマジックで始まっているか。位置は元に戻す。</summary>
        public static bool HasMagic(Stream stream)
        {
            long position = stream.Position;
            try
            {
                byte[] head = new byte[_magic.Length];
                return StreamUtil.ReadFull(stream, head, 0, head.Length) == head.Length && StartsWithMagic(head);
            }
            finally
            {
                stream.Position = position;
            }
        }

        private static bool StartsWithMagic(byte[] bytes)
        {
            for (int i = 0; i < _magic.Length; i++)
            {
                if (bytes[i] != _magic[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static void WriteInt32LittleEndian(byte[] bytes, int offset, int value)
        {
            bytes[offset] = (byte)value;
            bytes[offset + 1] = (byte)(value >> 8);
            bytes[offset + 2] = (byte)(value >> 16);
            bytes[offset + 3] = (byte)(value >> 24);
        }

        private static int ReadInt32LittleEndian(byte[] bytes, int offset)
        {
            return bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16) | (bytes[offset + 3] << 24);
        }
    }
}
