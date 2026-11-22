using System;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FileEncryption.Tests
{
    /// <summary>PBKDF2 と鍵の導出(DerivedKey)のテスト。</summary>
    [TestClass]
    public class KeyDerivationTests
    {
        private static string Hex(byte[] bytes)
        {
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        // RFC 7914 などで広く使われている PBKDF2-HMAC-SHA256 の既知の答え
        [DataTestMethod]
        [DataRow(1, "120fb6cffcf8b32c43e7225256c4f837a86548c92ccc35480805987cb70be17b")]
        [DataRow(2, "ae4d0c95af6b46d32d0adff928f06dd02a303f8ef3c251dfd6e2d85a95474c43")]
        [DataRow(4096, "c5e478d59288c841aa530db6845c4c8d962893a001ce4e11a4963873aa98134a")]
        public void Pbkdf2Sha256_既知の答えと一致する(int iterations, string expected)
        {
            byte[] password = Encoding.ASCII.GetBytes("password");
            byte[] salt = Encoding.ASCII.GetBytes("salt");

            Assert.AreEqual(expected, Hex(DerivedKey.Pbkdf2Sha256(password, salt, iterations, 32)));
            Assert.AreEqual(expected, Hex(DerivedKey.Pbkdf2Sha256Native(password, salt, iterations, 32)), "CNG版");
            // Rfc2898DeriveBytes はソルトが8バイト未満だと受け付けないので、下の長いソルトの例で確かめる
        }

        [TestMethod]
        public void Pbkdf2Sha256_長いパスワードとソルトでも既知の答えと一致する()
        {
            byte[] password = Encoding.ASCII.GetBytes("passwordPASSWORDpassword");
            byte[] salt = Encoding.ASCII.GetBytes("saltSALTsaltSALTsaltSALTsaltSALTsalt");
            const string expected = "348c89dbcbd32b2f32d814b8116e84cf2b17347ebc1800181c4e2a1fb8dd53e1c635518c7dac47e9";

            Assert.AreEqual(expected, Hex(DerivedKey.Pbkdf2Sha256Native(password, salt, 4096, 40)), "CNG版");
            Assert.AreEqual(expected, Hex(DerivedKey.Pbkdf2Sha256Managed(password, salt, 4096, 40)), "Rfc2898DeriveBytes版");
        }

        [TestMethod]
        public void Pbkdf2Sha256_CNG版とRfc2898DeriveBytes版は同じ結果になる()
        {
            for (int seed = 0; seed < 5; seed++)
            {
                byte[] password = TestUtil.RandomBytes(1 + seed * 7, seed);
                byte[] salt = TestUtil.RandomBytes(32, seed + 100);
                CollectionAssert.AreEqual(
                    DerivedKey.Pbkdf2Sha256Managed(password, salt, 1500, 32),
                    DerivedKey.Pbkdf2Sha256Native(password, salt, 1500, 32));
            }
        }

        [TestMethod]
        public void Derive_同じパスワードとソルトなら同じ鍵になる()
        {
            byte[] salt = TestUtil.RandomBytes(32, 1);
            using (DerivedKey a = DerivedKey.Derive("ひみつ123", salt, TestUtil.FastIterations))
            using (DerivedKey b = DerivedKey.Derive("ひみつ123", salt, TestUtil.FastIterations))
            {
                CollectionAssert.AreEqual(a.EncryptionKey, b.EncryptionKey);
                CollectionAssert.AreEqual(a.MacKey, b.MacKey);
                CollectionAssert.AreEqual(a.Verifier, b.Verifier);
            }
        }

        [TestMethod]
        public void Derive_暗号鍵とMAC鍵と確認値はそれぞれ別の値で長さは32バイト()
        {
            using (DerivedKey key = DerivedKey.Derive("password", TestUtil.RandomBytes(32, 2), TestUtil.FastIterations))
            {
                Assert.AreEqual(32, key.EncryptionKey.Length);
                Assert.AreEqual(32, key.MacKey.Length);
                Assert.AreEqual(32, key.Verifier.Length);
                Assert.IsFalse(key.EncryptionKey.SequenceEqual(key.MacKey));
                Assert.IsFalse(key.EncryptionKey.SequenceEqual(key.Verifier));
                Assert.IsFalse(key.MacKey.SequenceEqual(key.Verifier));
            }
        }

        [TestMethod]
        public void Derive_パスワードかソルトか反復回数が違えば鍵も違う()
        {
            byte[] salt = TestUtil.RandomBytes(32, 3);
            byte[] otherSalt = TestUtil.RandomBytes(32, 4);
            using (DerivedKey baseKey = DerivedKey.Derive("password", salt, TestUtil.FastIterations))
            using (DerivedKey otherPassword = DerivedKey.Derive("passworD", salt, TestUtil.FastIterations))
            using (DerivedKey otherSaltKey = DerivedKey.Derive("password", otherSalt, TestUtil.FastIterations))
            using (DerivedKey otherIterations = DerivedKey.Derive("password", salt, TestUtil.FastIterations + 1))
            {
                Assert.IsFalse(baseKey.EncryptionKey.SequenceEqual(otherPassword.EncryptionKey));
                Assert.IsFalse(baseKey.EncryptionKey.SequenceEqual(otherSaltKey.EncryptionKey));
                Assert.IsFalse(baseKey.EncryptionKey.SequenceEqual(otherIterations.EncryptionKey));
            }
        }

        [TestMethod]
        public void Derive_濁点の合成済みと分解済みは同じパスワードとして扱う()
        {
            byte[] salt = TestUtil.RandomBytes(32, 5);
            using (DerivedKey composed = DerivedKey.Derive("ガ", salt, TestUtil.FastIterations))
            using (DerivedKey decomposed = DerivedKey.Derive("ガ", salt, TestUtil.FastIterations))
            {
                CollectionAssert.AreEqual(composed.EncryptionKey, decomposed.EncryptionKey);
            }
        }

        [TestMethod]
        public void Create_毎回ランダムな32バイトのソルトになる()
        {
            using (DerivedKey a = DerivedKey.Create("password", TestUtil.FastIterations))
            using (DerivedKey b = DerivedKey.Create("password", TestUtil.FastIterations))
            {
                Assert.AreEqual(32, a.Salt.Length);
                Assert.IsFalse(a.Salt.SequenceEqual(b.Salt));
                Assert.IsFalse(a.EncryptionKey.SequenceEqual(b.EncryptionKey));
            }
        }

        [TestMethod]
        public void Derive_空のパスワードや範囲外の反復回数は受け付けない()
        {
            byte[] salt = TestUtil.RandomBytes(32, 6);
            Assert.ThrowsException<ArgumentException>(() => DerivedKey.Derive("", salt, TestUtil.FastIterations));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => DerivedKey.Derive("a", salt, FileHeader.MinIterations - 1));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => DerivedKey.Derive("a", salt, FileHeader.MaxIterations + 1));
        }

        [TestMethod]
        public void FixedTimeEquals_長さや中身の違いを判定できる()
        {
            Assert.IsTrue(StreamUtil.FixedTimeEquals(new byte[] { 1, 2, 3 }, new byte[] { 1, 2, 3 }));
            Assert.IsFalse(StreamUtil.FixedTimeEquals(new byte[] { 1, 2, 3 }, new byte[] { 1, 2, 4 }));
            Assert.IsFalse(StreamUtil.FixedTimeEquals(new byte[] { 1, 2, 3 }, new byte[] { 1, 2 }));
            Assert.IsFalse(StreamUtil.FixedTimeEquals(null, new byte[] { 1 }));
            Assert.IsTrue(StreamUtil.FixedTimeEquals(new byte[0], new byte[0]));
        }
    }
}
