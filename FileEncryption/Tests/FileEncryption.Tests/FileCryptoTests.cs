using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FileEncryption.Tests
{
    /// <summary>ストリーム単位の暗号化/復号(FileCrypto)のテスト。</summary>
    [TestClass]
    public class FileCryptoTests
    {
        private const string _password = "正しいパスワード";
        private static DerivedKey _key;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            _key = DerivedKey.Create(_password, TestUtil.FastIterations);
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            _key.Dispose();
        }

        private static CryptoFileException DecryptShouldFail(byte[] encrypted, string password = _password)
        {
            byte[] written = null;
            CryptoFileException ex = Assert.ThrowsException<CryptoFileException>(() => TestUtil.DecryptBytes(encrypted, password, out written));
            Assert.AreEqual(0, written.Length, "失敗したときは 1 バイトも書き出さない");
            return ex;
        }

        [DataTestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(15)]
        [DataRow(16)]
        [DataRow(17)]
        [DataRow(1000)]
        [DataRow(1024 * 1024 - 1)]
        [DataRow(1024 * 1024)]
        [DataRow(1024 * 1024 + 1)]
        [DataRow(3 * 1024 * 1024 + 12345)]
        public void 暗号化して復号すると元に戻る(int length)
        {
            byte[] plain = TestUtil.RandomBytes(length, length);

            byte[] encrypted = TestUtil.EncryptBytes(plain, _key);
            byte[] written;
            byte[] decrypted = TestUtil.DecryptBytes(encrypted, _password, out written);

            Assert.IsTrue(TestUtil.BytesEqual(plain, decrypted), "長さ " + length);
            int paddedLength = (length / 16 + 1) * 16;
            Assert.AreEqual(96 + paddedLength + 32, encrypted.Length, "ヘッダ + PKCS7 で埋めた暗号文 + MAC");
        }

        [TestMethod]
        public void 暗号文には平文がそのまま現れない()
        {
            byte[] plain = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("とても大事な秘密の文章です。", 50)));

            byte[] encrypted = TestUtil.EncryptBytes(plain, _key);

            string asText = Encoding.UTF8.GetString(encrypted);
            Assert.IsFalse(asText.Contains("秘密"));
        }

        [TestMethod]
        public void 同じ中身を2回暗号化しても結果は毎回違う()
        {
            byte[] plain = TestUtil.RandomBytes(100, 1);

            byte[] first = TestUtil.EncryptBytes(plain, _key);
            byte[] second = TestUtil.EncryptBytes(plain, _key);

            Assert.IsFalse(first.SequenceEqual(second), "IV がファイルごとにランダムなため");
        }

        [TestMethod]
        public void パスワードが違うと失敗して何も書かない()
        {
            byte[] encrypted = TestUtil.EncryptBytes(TestUtil.RandomBytes(5000, 2), _key);

            CryptoFileException ex = DecryptShouldFail(encrypted, "違うパスワード");

            Assert.AreEqual(CryptoError.WrongPassword, ex.Error);
        }

        [TestMethod]
        public void どの1バイトを書き換えても失敗して何も書かない()
        {
            // 平文40バイト → 暗号文48バイト。ヘッダ96 + 48 + MAC32 = 176バイトの全位置を1ビットずつ反転して試す
            byte[] encrypted = TestUtil.EncryptBytes(TestUtil.RandomBytes(40, 3), _key);
            Assert.AreEqual(176, encrypted.Length);

            for (int i = 0; i < encrypted.Length; i++)
            {
                byte[] tampered = (byte[])encrypted.Clone();
                tampered[i] ^= 0x01;
                DecryptShouldFail(tampered);
            }
        }

        [TestMethod]
        public void 暗号文やIVやMACの改ざんは改ざんとして伝える()
        {
            byte[] encrypted = TestUtil.EncryptBytes(TestUtil.RandomBytes(40, 4), _key);

            foreach (int position in new[] { 48 /* IV */, 100 /* 暗号文 */, encrypted.Length - 1 /* MAC */ })
            {
                byte[] tampered = (byte[])encrypted.Clone();
                tampered[position] ^= 0x80;
                Assert.AreEqual(CryptoError.Tampered, DecryptShouldFail(tampered).Error, "位置 " + position);
            }
        }

        [TestMethod]
        public void 途中で切れたファイルは失敗して何も書かない()
        {
            byte[] encrypted = TestUtil.EncryptBytes(TestUtil.RandomBytes(40, 5), _key);

            for (int length = 0; length < encrypted.Length; length++)
            {
                byte[] cut = new byte[length];
                Array.Copy(encrypted, cut, length);
                DecryptShouldFail(cut);
            }
        }

        [TestMethod]
        public void 大きいファイルの末尾が切れていても失敗して何も書かない()
        {
            byte[] encrypted = TestUtil.EncryptBytes(TestUtil.RandomBytes(2 * 1024 * 1024 + 7, 6), _key);

            foreach (int cutBytes in new[] { 1, 16, 32, 48, 1024 * 1024 })
            {
                byte[] cut = new byte[encrypted.Length - cutBytes];
                Array.Copy(encrypted, cut, cut.Length);
                DecryptShouldFail(cut);
            }
        }

        [TestMethod]
        public void 後ろにゴミが付いたファイルも失敗する()
        {
            byte[] encrypted = TestUtil.EncryptBytes(TestUtil.RandomBytes(40, 7), _key);

            foreach (int extra in new[] { 1, 16 })
            {
                byte[] longer = new byte[encrypted.Length + extra];
                Array.Copy(encrypted, longer, encrypted.Length);
                DecryptShouldFail(longer);
            }
        }

        [TestMethod]
        public void 暗号化ファイルでなければその旨で失敗する()
        {
            Assert.AreEqual(CryptoError.NotEncryptedFile, DecryptShouldFail(Encoding.UTF8.GetBytes("ただのテキストファイル")).Error);
        }

        [TestMethod]
        public void キャンセルすると例外で止まる()
        {
            using (CancellationTokenSource cancel = new CancellationTokenSource())
            {
                cancel.Cancel();
                byte[] plain = TestUtil.RandomBytes(100, 8);
                Assert.ThrowsException<OperationCanceledException>(() =>
                    FileCrypto.Encrypt(new MemoryStream(plain), new MemoryStream(), _key, cancel.Token));

                byte[] encrypted = TestUtil.EncryptBytes(plain, _key);
                MemoryStream output = new MemoryStream();
                Assert.ThrowsException<OperationCanceledException>(() =>
                    FileCrypto.Decrypt(new MemoryStream(encrypted), output, h => _key, cancel.Token));
                Assert.AreEqual(0, output.Length);
            }
        }

        [TestMethod]
        public void 進み具合は暗号化で平文の長さ_復号で暗号文の2倍になる()
        {
            byte[] plain = TestUtil.RandomBytes(3 * 1024 * 1024 + 5, 9);
            long encryptProgress = 0;
            MemoryStream encrypted = new MemoryStream();
            FileCrypto.Encrypt(new MemoryStream(plain), encrypted, _key, CancellationToken.None, n => encryptProgress += n);

            long decryptProgress = 0;
            FileCrypto.Decrypt(new MemoryStream(encrypted.ToArray()), new MemoryStream(), h => _key, CancellationToken.None, n => decryptProgress += n);

            Assert.AreEqual(plain.Length, encryptProgress);
            long cipherLength = encrypted.Length - 96 - 32;
            Assert.AreEqual(cipherLength * 2, decryptProgress);
        }

        [TestMethod]
        public void Verify_正しいファイルは通り_改ざんやパスワード違いは失敗する()
        {
            byte[] encrypted = TestUtil.EncryptBytes(TestUtil.RandomBytes(300, 10), _key);

            FileCrypto.Verify(new MemoryStream(encrypted), h => _key, CancellationToken.None);

            byte[] tampered = (byte[])encrypted.Clone();
            tampered[200] ^= 1;
            Assert.AreEqual(CryptoError.Tampered, Assert.ThrowsException<CryptoFileException>(
                () => FileCrypto.Verify(new MemoryStream(tampered), h => _key, CancellationToken.None)).Error);

            using (DerivedKey other = DerivedKey.Derive("別のパスワード", _key.Salt, _key.Iterations))
            {
                Assert.AreEqual(CryptoError.WrongPassword, Assert.ThrowsException<CryptoFileException>(
                    () => FileCrypto.Verify(new MemoryStream(encrypted), h => other, CancellationToken.None)).Error);
            }
        }

        [TestMethod]
        public void ヘッダには鍵のソルトと反復回数が記録される()
        {
            byte[] encrypted = TestUtil.EncryptBytes(new byte[10], _key);

            byte[] raw;
            FileHeader header = FileHeader.Read(new MemoryStream(encrypted), out raw);

            CollectionAssert.AreEqual(_key.Salt, header.Salt);
            Assert.AreEqual(_key.Iterations, header.Iterations);
        }
    }
}
