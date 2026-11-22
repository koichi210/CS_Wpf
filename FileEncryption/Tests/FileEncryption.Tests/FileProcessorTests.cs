using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FileEncryption.Tests
{
    /// <summary>ファイル単位の処理(FileProcessor)のテスト。実際に一時フォルダへファイルを作って確かめる。</summary>
    [TestClass]
    public class FileProcessorTests
    {
        private const string _password = "test-password";

        private static List<FileResult> Run(CryptoMode mode, IEnumerable<string> paths, string password = _password, bool deleteSource = false,
            CancellationToken cancel = default(CancellationToken))
        {
            BatchOptions options = new BatchOptions
            {
                Mode = mode,
                Password = password,
                DeleteSourceOnSuccess = deleteSource,
                Iterations = TestUtil.FastIterations,
            };
            return FileProcessor.Run(paths, options, null, cancel);
        }

        private static List<FileResult> Run(CryptoMode mode, string path, string password = _password, bool deleteSource = false)
        {
            return Run(mode, new[] { path }, password, deleteSource);
        }

        [TestMethod]
        public void 名前の付け方_暗号化はencを足し復号はencを外す()
        {
            Assert.AreEqual("a.txt.enc", FileProcessor.GetEncryptedName("a.txt"));
            Assert.AreEqual("README.enc", FileProcessor.GetEncryptedName("README"));
            Assert.AreEqual("a.txt", FileProcessor.GetDecryptedName("a.txt.enc"));
            Assert.AreEqual("a.txt", FileProcessor.GetDecryptedName("a.txt.ENC"), "大文字小文字は問わない");
            Assert.AreEqual("a.bin.dec", FileProcessor.GetDecryptedName("a.bin"), ".enc でなければ .dec を付ける");
            Assert.AreEqual(".enc.dec", FileProcessor.GetDecryptedName(".enc"), "名前が .enc だけなら外さない");
        }

        [TestMethod]
        public void 名前の付け方_同名があれば番号を拡張子の前に付ける()
        {
            HashSet<string> existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                @"C:\d\a.txt.enc", @"C:\d\a (2).txt.enc", @"C:\d\a.txt", @"C:\d\.gitignore",
            };
            Func<string, bool> exists = existing.Contains;

            Assert.AreEqual(@"C:\d\b.txt.enc", FileProcessor.MakeUniquePath(@"C:\d", "b.txt.enc", ".txt.enc", exists));
            Assert.AreEqual(@"C:\d\a (3).txt.enc", FileProcessor.MakeUniquePath(@"C:\d", "a.txt.enc", ".txt.enc", exists));
            Assert.AreEqual(@"C:\d\a (2).txt", FileProcessor.MakeUniquePath(@"C:\d", "a.txt", ".txt", exists));
            Assert.AreEqual(@"C:\d\.gitignore (2)", FileProcessor.MakeUniquePath(@"C:\d", ".gitignore", ".gitignore", exists));
            Assert.AreEqual(".txt.enc", FileProcessor.GetKeepSuffix(CryptoMode.Encrypt, "a.txt.enc"));
            Assert.AreEqual(".enc", FileProcessor.GetKeepSuffix(CryptoMode.Encrypt, "README.enc"));
            Assert.AreEqual(".txt", FileProcessor.GetKeepSuffix(CryptoMode.Decrypt, "a.txt"));
        }

        [TestMethod]
        public void 暗号化すると元の名前にencが付いたファイルができ元ファイルは残る()
        {
            using (TempFolder folder = new TempFolder())
            {
                string source = folder.Combine("メモ.txt");
                File.WriteAllText(source, "ひみつのメモ");

                List<FileResult> results = Run(CryptoMode.Encrypt, source);

                Assert.AreEqual(1, results.Count);
                Assert.AreEqual(ResultKind.Success, results[0].Kind, results[0].Message);
                Assert.AreEqual(folder.Combine("メモ.txt.enc"), results[0].OutputPath);
                CollectionAssert.AreEqual(new[] { "メモ.txt", "メモ.txt.enc" }, folder.ListFiles());
                Assert.AreEqual("ひみつのメモ", File.ReadAllText(source));
            }
        }

        [DataTestMethod]
        [DataRow(0)]
        [DataRow(10)]
        [DataRow(5 * 1024 * 1024 + 3)]
        public void 暗号化して元ファイルを消し復号すると元通りになる(int length)
        {
            using (TempFolder folder = new TempFolder())
            {
                byte[] content = TestUtil.RandomBytes(length, length);
                string source = folder.Combine("data.bin");
                File.WriteAllBytes(source, content);

                List<FileResult> encrypted = Run(CryptoMode.Encrypt, source, deleteSource: true);
                Assert.AreEqual(ResultKind.Success, encrypted[0].Kind, encrypted[0].Message);
                CollectionAssert.AreEqual(new[] { "data.bin.enc" }, folder.ListFiles());

                List<FileResult> decrypted = Run(CryptoMode.Decrypt, folder.Combine("data.bin.enc"), deleteSource: true);
                Assert.AreEqual(ResultKind.Success, decrypted[0].Kind, decrypted[0].Message);
                CollectionAssert.AreEqual(new[] { "data.bin" }, folder.ListFiles());
                Assert.IsTrue(TestUtil.BytesEqual(content, File.ReadAllBytes(source)));
            }
        }

        [TestMethod]
        public void 復号先に同名ファイルがあれば上書きせず番号を付ける()
        {
            using (TempFolder folder = new TempFolder())
            {
                string source = folder.Combine("a.txt");
                File.WriteAllText(source, "元の中身");
                Run(CryptoMode.Encrypt, source);
                File.WriteAllText(source, "あとで書き換えた中身");

                List<FileResult> results = Run(CryptoMode.Decrypt, folder.Combine("a.txt.enc"));

                Assert.AreEqual(folder.Combine("a (2).txt"), results[0].OutputPath);
                Assert.AreEqual("あとで書き換えた中身", File.ReadAllText(source), "既存のファイルは上書きしない");
                Assert.AreEqual("元の中身", File.ReadAllText(folder.Combine("a (2).txt")));
            }
        }

        [TestMethod]
        public void 暗号化先に同名ファイルがあれば上書きせず番号を付ける()
        {
            using (TempFolder folder = new TempFolder())
            {
                string source = folder.Combine("a.txt");
                File.WriteAllText(source, "中身");
                File.WriteAllText(folder.Combine("a.txt.enc"), "既存のファイル");

                List<FileResult> results = Run(CryptoMode.Encrypt, source);

                Assert.AreEqual(folder.Combine("a (2).txt.enc"), results[0].OutputPath);
                Assert.AreEqual("既存のファイル", File.ReadAllText(folder.Combine("a.txt.enc")));

                // 番号付きのファイルを復号すると、番号付きの元の拡張子の名前に戻る
                File.Delete(source);
                List<FileResult> decrypted = Run(CryptoMode.Decrypt, folder.Combine("a (2).txt.enc"));
                Assert.AreEqual(folder.Combine("a (2).txt"), decrypted[0].OutputPath);
                Assert.AreEqual("中身", File.ReadAllText(decrypted[0].OutputPath));
            }
        }

        [TestMethod]
        public void フォルダを渡すとサブフォルダも含め中のファイルを全部処理する()
        {
            using (TempFolder folder = new TempFolder())
            {
                Directory.CreateDirectory(folder.Combine("sub", "deep"));
                File.WriteAllText(folder.Combine("1.txt"), "1");
                File.WriteAllText(folder.Combine("sub", "2.txt"), "2");
                File.WriteAllText(folder.Combine("sub", "deep", "3.txt"), "3");

                List<FileResult> results = Run(CryptoMode.Encrypt, folder.Path, deleteSource: true);

                Assert.AreEqual(3, results.Count);
                Assert.IsTrue(results.All(r => r.Kind == ResultKind.Success));
                CollectionAssert.AreEqual(new[] { "1.txt.enc", @"sub\2.txt.enc", @"sub\deep\3.txt.enc" }, folder.ListFiles());

                results = Run(CryptoMode.Decrypt, folder.Path, deleteSource: true);
                Assert.IsTrue(results.All(r => r.Kind == ResultKind.Success));
                CollectionAssert.AreEqual(new[] { "1.txt", @"sub\2.txt", @"sub\deep\3.txt" }, folder.ListFiles());
                Assert.AreEqual("3", File.ReadAllText(folder.Combine("sub", "deep", "3.txt")));
            }
        }

        [TestMethod]
        public void 同じファイルを重ねて渡しても1回だけ処理する()
        {
            using (TempFolder folder = new TempFolder())
            {
                string source = folder.Combine("a.txt");
                File.WriteAllText(source, "a");

                List<FileResult> results = Run(CryptoMode.Encrypt, new[] { source, folder.Path, source.ToUpperInvariant() });

                Assert.AreEqual(1, results.Count);
                CollectionAssert.AreEqual(new[] { "a.txt", "a.txt.enc" }, folder.ListFiles());
            }
        }

        [TestMethod]
        public void 一回の暗号化ではソルトを共有しIVはファイルごとに違う()
        {
            using (TempFolder folder = new TempFolder())
            {
                File.WriteAllText(folder.Combine("a.txt"), "a");
                File.WriteAllText(folder.Combine("b.txt"), "b");

                Run(CryptoMode.Encrypt, folder.Path);

                byte[] raw;
                FileHeader a = FileHeader.Read(new MemoryStream(File.ReadAllBytes(folder.Combine("a.txt.enc"))), out raw);
                FileHeader b = FileHeader.Read(new MemoryStream(File.ReadAllBytes(folder.Combine("b.txt.enc"))), out raw);
                CollectionAssert.AreEqual(a.Salt, b.Salt);
                Assert.IsFalse(a.Iv.SequenceEqual(b.Iv));
                Assert.AreEqual(TestUtil.FastIterations, a.Iterations);
            }
        }

        [TestMethod]
        public void 既定の反復回数は60万回で記録される()
        {
            Assert.AreEqual(600000, new BatchOptions().Iterations);
        }

        [TestMethod]
        public void パスワード違いは失敗し出力も一時ファイルも残さず暗号化ファイルも消さない()
        {
            using (TempFolder folder = new TempFolder())
            {
                string source = folder.Combine("a.txt");
                File.WriteAllText(source, "中身");
                Run(CryptoMode.Encrypt, source, deleteSource: true);
                string[] before = folder.ListFiles();

                List<FileResult> results = Run(CryptoMode.Decrypt, folder.Combine("a.txt.enc"), password: "wrong", deleteSource: true);

                Assert.AreEqual(ResultKind.Failed, results[0].Kind);
                Assert.AreEqual("パスワードが違います", results[0].Message);
                CollectionAssert.AreEqual(before, folder.ListFiles());
            }
        }

        [TestMethod]
        public void 改ざんされたファイルは失敗し出力を残さない()
        {
            using (TempFolder folder = new TempFolder())
            {
                string source = folder.Combine("a.bin");
                File.WriteAllBytes(source, TestUtil.RandomBytes(3 * 1024 * 1024, 1));
                Run(CryptoMode.Encrypt, source, deleteSource: true);
                string encrypted = folder.Combine("a.bin.enc");
                byte[] bytes = File.ReadAllBytes(encrypted);
                bytes[bytes.Length / 2] ^= 0x10;
                File.WriteAllBytes(encrypted, bytes);

                List<FileResult> results = Run(CryptoMode.Decrypt, encrypted);

                Assert.AreEqual(ResultKind.Failed, results[0].Kind);
                StringAssert.Contains(results[0].Message, "改ざん");
                CollectionAssert.AreEqual(new[] { "a.bin.enc" }, folder.ListFiles());
            }
        }

        [TestMethod]
        public void 途中で切れたファイルは失敗し出力を残さない()
        {
            using (TempFolder folder = new TempFolder())
            {
                string source = folder.Combine("a.bin");
                File.WriteAllBytes(source, TestUtil.RandomBytes(2 * 1024 * 1024, 2));
                Run(CryptoMode.Encrypt, source, deleteSource: true);
                string encrypted = folder.Combine("a.bin.enc");
                byte[] bytes = File.ReadAllBytes(encrypted);
                File.WriteAllBytes(encrypted, bytes.Take(bytes.Length - 1000).ToArray());

                List<FileResult> results = Run(CryptoMode.Decrypt, encrypted);

                Assert.AreEqual(ResultKind.Failed, results[0].Kind);
                CollectionAssert.AreEqual(new[] { "a.bin.enc" }, folder.ListFiles());
            }
        }

        [TestMethod]
        public void 暗号化ファイルでないものを復号すると失敗する()
        {
            using (TempFolder folder = new TempFolder())
            {
                string source = folder.Combine("plain.txt.enc");
                File.WriteAllText(source, "ただのテキスト");

                List<FileResult> results = Run(CryptoMode.Decrypt, source);

                Assert.AreEqual(ResultKind.Failed, results[0].Kind);
                Assert.AreEqual("このツールで暗号化したファイルではありません", results[0].Message);
                CollectionAssert.AreEqual(new[] { "plain.txt.enc" }, folder.ListFiles());
            }
        }

        [TestMethod]
        public void 暗号化済みのファイルを暗号化しようとするとスキップする()
        {
            using (TempFolder folder = new TempFolder())
            {
                string source = folder.Combine("a.txt");
                File.WriteAllText(source, "a");
                Run(CryptoMode.Encrypt, source);

                List<FileResult> results = Run(CryptoMode.Encrypt, folder.Path);

                Assert.AreEqual(ResultKind.Success, results.Single(r => r.SourcePath.EndsWith("a.txt")).Kind, "平文の方はもう一度暗号化される(番号付き)");
                Assert.AreEqual(ResultKind.Skipped, results.Single(r => r.SourcePath.EndsWith("a.txt.enc")).Kind);
                CollectionAssert.AreEqual(new[] { "a (2).txt.enc", "a.txt", "a.txt.enc" }, folder.ListFiles());
            }
        }

        [TestMethod]
        public void 拡張子がencでない暗号化ファイルは復号するとdecが付く()
        {
            using (TempFolder folder = new TempFolder())
            {
                string source = folder.Combine("a.txt");
                File.WriteAllText(source, "中身");
                Run(CryptoMode.Encrypt, source, deleteSource: true);
                File.Move(folder.Combine("a.txt.enc"), folder.Combine("renamed.bin"));

                List<FileResult> results = Run(CryptoMode.Decrypt, folder.Combine("renamed.bin"));

                Assert.AreEqual(folder.Combine("renamed.bin.dec"), results[0].OutputPath);
                Assert.AreEqual("中身", File.ReadAllText(results[0].OutputPath));
            }
        }

        [TestMethod]
        public void 見つからないパスは失敗として結果に出す()
        {
            using (TempFolder folder = new TempFolder())
            {
                List<FileResult> results = Run(CryptoMode.Encrypt, folder.Combine("無いファイル.txt"));

                Assert.AreEqual(1, results.Count);
                Assert.AreEqual(ResultKind.Failed, results[0].Kind);
                Assert.AreEqual("見つかりません", results[0].Message);
            }
        }

        [TestMethod]
        public void キャンセル済みなら全部キャンセルになり何も作らない()
        {
            using (TempFolder folder = new TempFolder())
            using (CancellationTokenSource cancel = new CancellationTokenSource())
            {
                File.WriteAllText(folder.Combine("a.txt"), "a");
                File.WriteAllText(folder.Combine("b.txt"), "b");
                cancel.Cancel();

                List<FileResult> results = Run(CryptoMode.Encrypt, new[] { folder.Path }, cancel: cancel.Token);

                Assert.AreEqual(2, results.Count);
                Assert.IsTrue(results.All(r => r.Kind == ResultKind.Canceled));
                CollectionAssert.AreEqual(new[] { "a.txt", "b.txt" }, folder.ListFiles());
            }
        }

        [TestMethod]
        public void 処理中にキャンセルするとそのファイルの書きかけは残さない()
        {
            using (TempFolder folder = new TempFolder())
            using (CancellationTokenSource cancel = new CancellationTokenSource())
            {
                string source = folder.Combine("big.bin");
                File.WriteAllBytes(source, TestUtil.RandomBytes(4 * 1024 * 1024, 3));
                BatchOptions options = new BatchOptions { Mode = CryptoMode.Encrypt, Password = _password, Iterations = TestUtil.FastIterations };
                // 1MB 処理したところでキャンセルする
                FileResult result = FileProcessor.ProcessFile(source, options,
                    () => DerivedKey.Create(_password, TestUtil.FastIterations), null,
                    n => cancel.Cancel(), cancel.Token);

                Assert.AreEqual(ResultKind.Canceled, result.Kind);
                CollectionAssert.AreEqual(new[] { "big.bin" }, folder.ListFiles());
            }
        }

        [TestMethod]
        public void 進み具合は最後に1になる()
        {
            using (TempFolder folder = new TempFolder())
            {
                File.WriteAllBytes(folder.Combine("a.bin"), TestUtil.RandomBytes(2 * 1024 * 1024, 4));
                List<ProgressInfo> reports = new List<ProgressInfo>();
                BatchOptions options = new BatchOptions { Mode = CryptoMode.Encrypt, Password = _password, Iterations = TestUtil.FastIterations };

                FileProcessor.Run(new[] { folder.Path }, options, new SyncProgress(reports.Add), CancellationToken.None);

                Assert.IsTrue(reports.Count > 2);
                Assert.AreEqual(1.0, reports.Last().Fraction);
                for (int i = 1; i < reports.Count; i++)
                {
                    Assert.IsTrue(reports[i].Fraction >= reports[i - 1].Fraction, "進み具合は戻らない");
                }
            }
        }

        // Progress<T> は UI スレッドへ非同期で送るので、テストでは同期で受け取る版を使う
        private sealed class SyncProgress : IProgress<ProgressInfo>
        {
            private readonly Action<ProgressInfo> _action;

            public SyncProgress(Action<ProgressInfo> action)
            {
                _action = action;
            }

            public void Report(ProgressInfo value)
            {
                _action(value);
            }
        }
    }
}
