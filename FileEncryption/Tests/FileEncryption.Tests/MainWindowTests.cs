using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StandardTemplate.Wpf.Tests;

namespace FileEncryption.Tests
{
    /// <summary>
    /// MainWindow を実際に生成して操作するテスト。
    /// 本物のダイアログが出て止まらないよう、ShowMessage と Confirm は差し替えてから使う。
    /// 暗号化/復号の実行そのもの(非同期)は FileProcessorTests で確かめている。
    /// </summary>
    [TestClass]
    public class MainWindowTests
    {
        private static MainWindow CreateWindow(List<string> messages, Func<string, bool> confirm = null)
        {
            MainWindow window = new MainWindow();
            window.ShowMessage = text => messages.Add(text);
            window.Confirm = text =>
            {
                messages.Add(text);
                return confirm == null || confirm(text);
            };
            return window;
        }

        private static T Find<T>(MainWindow window, string name) where T : class
        {
            T control = window.FindName(name) as T;
            Assert.IsNotNull(control, name + " が見つからない");
            return control;
        }

        private static void SetPasswords(MainWindow window, string password, string confirm)
        {
            Find<PasswordBox>(window, "passwordBox_Password").Password = password;
            Find<PasswordBox>(window, "passwordBox_Confirm").Password = confirm;
        }

        [TestMethod]
        public void 起動直後は待機中でキャンセルボタンは押せない()
        {
            StaRunner.Run(() =>
            {
                MainWindow window = CreateWindow(new List<string>());

                Assert.AreEqual("FileEncryption", window.Title);
                Assert.IsFalse(Find<Button>(window, "button_Cancel").IsEnabled);
                Assert.IsTrue(Find<Button>(window, "button_Encrypt").IsEnabled);
                Assert.IsTrue(Find<Button>(window, "button_Decrypt").IsEnabled);
                Assert.AreNotEqual(true, Find<CheckBox>(window, "checkBox_DeleteSource").IsChecked, "元ファイル削除は既定でオフ");
                Assert.IsFalse(window.IsRunning);
            });
        }

        [TestMethod]
        public void ドロップしたパスは重複を除いて一覧に入る()
        {
            StaRunner.Run(() =>
            {
                MainWindow window = CreateWindow(new List<string>());

                window.AddTargets(new[] { @"C:\a.txt", @"C:\dir" });
                window.AddTargets(new[] { @"c:\A.TXT", @"C:\b.txt", "" });

                CollectionAssert.AreEqual(new[] { @"C:\a.txt", @"C:\dir", @"C:\b.txt" }, new List<string>(window.Targets));
            });
        }

        [TestMethod]
        public void 対象が無いと実行せず理由を伝える()
        {
            StaRunner.Run(() =>
            {
                List<string> messages = new List<string>();
                MainWindow window = CreateWindow(messages);
                SetPasswords(window, "password123", "password123");

                Assert.IsNull(window.PrepareOptions(CryptoMode.Encrypt));
                CollectionAssert.AreEqual(new[] { "ファイルかフォルダをドラッグ＆ドロップしてください" }, messages);
            });
        }

        [TestMethod]
        public void 暗号化は確認用パスワードが一致しないと実行しない()
        {
            StaRunner.Run(() =>
            {
                List<string> messages = new List<string>();
                MainWindow window = CreateWindow(messages);
                window.AddTargets(new[] { @"C:\a.txt" });
                SetPasswords(window, "password123", "password124");

                Assert.IsNull(window.PrepareOptions(CryptoMode.Encrypt));
                CollectionAssert.AreEqual(new[] { "パスワードと確認用のパスワードが一致しません" }, messages);
            });
        }

        [TestMethod]
        public void 復号は確認用パスワードを見ない()
        {
            StaRunner.Run(() =>
            {
                List<string> messages = new List<string>();
                MainWindow window = CreateWindow(messages);
                window.AddTargets(new[] { @"C:\a.txt.enc" });
                SetPasswords(window, "pw", "");

                BatchOptions options = window.PrepareOptions(CryptoMode.Decrypt);

                Assert.IsNotNull(options);
                Assert.AreEqual(CryptoMode.Decrypt, options.Mode);
                Assert.AreEqual("pw", options.Password);
                Assert.IsFalse(options.DeleteSourceOnSuccess);
                Assert.AreEqual(0, messages.Count, "短いパスワードの確認は暗号化のときだけ");
            });
        }

        [TestMethod]
        public void パスワードが空なら実行しない()
        {
            StaRunner.Run(() =>
            {
                List<string> messages = new List<string>();
                MainWindow window = CreateWindow(messages);
                window.AddTargets(new[] { @"C:\a.txt.enc" });

                Assert.IsNull(window.PrepareOptions(CryptoMode.Decrypt));
                CollectionAssert.AreEqual(new[] { "パスワードを入力してください" }, messages);
            });
        }

        [TestMethod]
        public void 短いパスワードで暗号化するときは確認しいいえなら実行しない()
        {
            StaRunner.Run(() =>
            {
                List<string> messages = new List<string>();
                MainWindow window = CreateWindow(messages, text => false);
                window.AddTargets(new[] { @"C:\a.txt" });
                SetPasswords(window, "short", "short");

                Assert.IsNull(window.PrepareOptions(CryptoMode.Encrypt));
                Assert.AreEqual(1, messages.Count);
                StringAssert.Contains(messages[0], "8 文字未満");
            });
        }

        [TestMethod]
        public void 元ファイル削除にチェックがあると確認してから実行する()
        {
            StaRunner.Run(() =>
            {
                List<string> messages = new List<string>();
                MainWindow window = CreateWindow(messages);
                window.AddTargets(new[] { @"C:\a.txt" });
                SetPasswords(window, "password123", "password123");
                Find<CheckBox>(window, "checkBox_DeleteSource").IsChecked = true;

                BatchOptions options = window.PrepareOptions(CryptoMode.Encrypt);

                Assert.IsNotNull(options);
                Assert.IsTrue(options.DeleteSourceOnSuccess);
                Assert.AreEqual(1, messages.Count);
                StringAssert.Contains(messages[0], "元ファイルを削除します");
            });
        }

        [TestMethod]
        public void 元ファイル削除の確認でいいえなら実行しない()
        {
            StaRunner.Run(() =>
            {
                MainWindow window = CreateWindow(new List<string>(), text => false);
                window.AddTargets(new[] { @"C:\a.txt" });
                SetPasswords(window, "password123", "password123");
                Find<CheckBox>(window, "checkBox_DeleteSource").IsChecked = true;

                Assert.IsNull(window.PrepareOptions(CryptoMode.Encrypt));
            });
        }

        [TestMethod]
        public void パスワード表示を切り替えても入力は引き継がれる()
        {
            StaRunner.Run(() =>
            {
                MainWindow window = CreateWindow(new List<string>());
                SetPasswords(window, "abc", "abd");

                window.SetPasswordVisible(true);
                Assert.AreEqual("abc", Find<TextBox>(window, "textBox_Password").Text);
                Assert.AreEqual(Visibility.Visible, Find<TextBox>(window, "textBox_Password").Visibility);
                Assert.AreEqual(Visibility.Collapsed, Find<PasswordBox>(window, "passwordBox_Password").Visibility);
                Assert.AreEqual("abc", window.Password);
                Assert.AreEqual("abd", window.ConfirmPassword);

                Find<TextBox>(window, "textBox_Password").Text = "xyz";
                window.SetPasswordVisible(false);
                Assert.AreEqual("xyz", Find<PasswordBox>(window, "passwordBox_Password").Password);
                Assert.AreEqual("", Find<TextBox>(window, "textBox_Password").Text, "隠したら表示用の欄は空にする");
                Assert.AreEqual("xyz", window.Password);
            });
        }

        [TestMethod]
        public void 結果の集計文()
        {
            List<FileResult> results = new List<FileResult>
            {
                new FileResult { Kind = ResultKind.Success },
                new FileResult { Kind = ResultKind.Success },
                new FileResult { Kind = ResultKind.Failed },
                new FileResult { Kind = ResultKind.Skipped },
            };

            Assert.AreEqual("暗号化完了: 成功 2 件 / 失敗 1 件 / スキップ 1 件", MainWindow.Summarize(CryptoMode.Encrypt, results));
            Assert.AreEqual("復号完了: 成功 0 件", MainWindow.Summarize(CryptoMode.Decrypt, new List<FileResult>()));
        }

        [TestMethod]
        public void 結果一覧の表示文字列()
        {
            FileResult success = new FileResult { Kind = ResultKind.Success, OutputPath = @"C:\d\a.txt.enc" };
            FileResult failed = new FileResult { Kind = ResultKind.Failed, Message = "パスワードが違います" };

            Assert.AreEqual("成功", success.KindText);
            Assert.AreEqual("a.txt.enc", success.Detail);
            Assert.AreEqual("失敗", failed.KindText);
            Assert.AreEqual("パスワードが違います", failed.Detail);
        }
    }
}
