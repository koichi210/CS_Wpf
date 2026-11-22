using System.IO;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FileEncryption.Tests
{
    /// <summary>ヘッダの読み書きのテスト。</summary>
    [TestClass]
    public class FileHeaderTests
    {
        private static FileHeader CreateHeader(int iterations = 600000)
        {
            return new FileHeader
            {
                Iterations = iterations,
                Salt = TestUtil.RandomBytes(32, 10),
                Iv = TestUtil.RandomBytes(16, 11),
                Verifier = TestUtil.RandomBytes(32, 12),
            };
        }

        private static FileHeader ReadHeader(byte[] bytes)
        {
            byte[] raw;
            return FileHeader.Read(new MemoryStream(bytes), out raw);
        }

        private static CryptoError ReadError(byte[] bytes)
        {
            CryptoFileException ex = Assert.ThrowsException<CryptoFileException>(() => ReadHeader(bytes));
            return ex.Error;
        }

        [TestMethod]
        public void 書いて読むと同じ値に戻る()
        {
            FileHeader header = CreateHeader();
            byte[] bytes = header.ToBytes();

            byte[] raw;
            FileHeader read = FileHeader.Read(new MemoryStream(bytes), out raw);

            Assert.AreEqual(96, bytes.Length, "16 + ソルト32 + IV16 + 確認値32");
            Assert.AreEqual(header.Length, bytes.Length);
            Assert.AreEqual(600000, read.Iterations);
            CollectionAssert.AreEqual(header.Salt, read.Salt);
            CollectionAssert.AreEqual(header.Iv, read.Iv);
            CollectionAssert.AreEqual(header.Verifier, read.Verifier);
            CollectionAssert.AreEqual(bytes, raw, "MAC 計算用の生バイト列は読んだものそのまま");
        }

        [TestMethod]
        public void 決めた並びで書かれる()
        {
            byte[] bytes = CreateHeader(0x00981234).ToBytes();

            Assert.AreEqual("FENCRYPT", Encoding.ASCII.GetString(bytes, 0, 8));
            Assert.AreEqual(1, bytes[8], "形式バージョン");
            Assert.AreEqual(1, bytes[9], "PBKDF2-HMAC-SHA256");
            Assert.AreEqual(1, bytes[10], "AES-256-CBC + HMAC-SHA256");
            Assert.AreEqual(32, bytes[11], "ソルト長");
            CollectionAssert.AreEqual(new byte[] { 0x34, 0x12, 0x98, 0x00 }, new[] { bytes[12], bytes[13], bytes[14], bytes[15] }, "反復回数はリトルエンディアン");
        }

        [TestMethod]
        public void マジックが違えば暗号化ファイルではないと判定()
        {
            byte[] bytes = CreateHeader().ToBytes();
            bytes[0] = (byte)'X';

            Assert.AreEqual(CryptoError.NotEncryptedFile, ReadError(bytes));
            Assert.AreEqual(CryptoError.NotEncryptedFile, ReadError(new byte[0]));
            Assert.AreEqual(CryptoError.NotEncryptedFile, ReadError(Encoding.ASCII.GetBytes("FENC")));
        }

        [TestMethod]
        public void 知らないバージョンや方式は未対応と判定()
        {
            for (int index = 8; index <= 10; index++)
            {
                byte[] bytes = CreateHeader().ToBytes();
                bytes[index] = 2;
                Assert.AreEqual(CryptoError.UnsupportedFormat, ReadError(bytes), "位置 " + index);
            }
        }

        [TestMethod]
        public void 途中で切れたヘッダは壊れていると判定()
        {
            byte[] bytes = CreateHeader().ToBytes();
            for (int length = 8; length < bytes.Length; length++)
            {
                byte[] cut = new byte[length];
                System.Array.Copy(bytes, cut, length);
                Assert.AreEqual(CryptoError.Corrupted, ReadError(cut), "長さ " + length);
            }
        }

        [TestMethod]
        public void 反復回数やソルト長が範囲外なら壊れていると判定()
        {
            byte[] tooMany = CreateHeader().ToBytes();
            tooMany[15] = 0x7F;
            Assert.AreEqual(CryptoError.Corrupted, ReadError(tooMany), "反復回数が多すぎ");

            byte[] tooFew = CreateHeader(FileHeader.MinIterations).ToBytes();
            tooFew[12] = 0;
            tooFew[13] = 0;
            Assert.AreEqual(CryptoError.Corrupted, ReadError(tooFew), "反復回数が少なすぎ");

            byte[] shortSalt = CreateHeader().ToBytes();
            shortSalt[11] = 8;
            Assert.AreEqual(CryptoError.Corrupted, ReadError(shortSalt), "ソルトが短すぎ");
        }

        [TestMethod]
        public void HasMagic_判定後に読み取り位置を戻す()
        {
            MemoryStream stream = new MemoryStream(CreateHeader().ToBytes());

            Assert.IsTrue(FileHeader.HasMagic(stream));
            Assert.AreEqual(0, stream.Position);
            Assert.IsFalse(FileHeader.HasMagic(new MemoryStream(Encoding.ASCII.GetBytes("hello world"))));
            Assert.IsFalse(FileHeader.HasMagic(new MemoryStream(new byte[0])));
        }

        [TestMethod]
        public void 不正な値は書けない()
        {
            FileHeader header = CreateHeader();
            header.Iv = new byte[8];
            Assert.ThrowsException<System.ArgumentException>(() => header.ToBytes());

            header = CreateHeader(FileHeader.MinIterations - 1);
            Assert.ThrowsException<System.ArgumentException>(() => header.ToBytes());
        }
    }
}
