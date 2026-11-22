using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StandardTemplate.Wpf.Tests;

namespace Calculator.Tests
{
    /// <summary>
    /// MainWindow(電卓の画面)を実際に生成して操作するテスト。
    /// 本物のクリップボードを触らないよう、ClipboardWriter/ClipboardReader は差し替えてから使う。
    /// </summary>
    [TestClass]
    public class MainWindowTests
    {
        private static MainWindow CreateWindow(Action<String> onCopy = null, String pasteText = null)
        {
            MainWindow window = new MainWindow();
            window.ClipboardWriter = text =>
            {
                onCopy?.Invoke(text);
                return true;
            };
            window.ClipboardReader = () => pasteText;
            return window;
        }

        private static T Find<T>(MainWindow window, String name) where T : class
        {
            T control = window.FindName(name) as T;
            Assert.IsNotNull(control, name + " が見つからない");
            return control;
        }

        private static void Run(MainWindow window, params CalcCommand[] commands)
        {
            foreach (CalcCommand command in commands)
            {
                window.ExecuteCommand(command);
            }
        }

        [TestMethod]
        public void 起動直後は0でタイトルはCalculator()
        {
            StaRunner.Run(() =>
            {
                MainWindow window = CreateWindow();

                Assert.AreEqual("Calculator", window.Title);
                Assert.AreEqual("0", Find<TextBlock>(window, "textBlock_Display").Text);
                Assert.AreEqual(Visibility.Visible, Find<TextBlock>(window, "textBlock_HistoryEmpty").Visibility);
            });
        }

        [TestMethod]
        public void 計算すると表示と式と履歴が更新される()
        {
            StaRunner.Run(() =>
            {
                MainWindow window = CreateWindow();

                Run(window, CalcCommand.Digit1, CalcCommand.Digit2, CalcCommand.Add, CalcCommand.Digit3, CalcCommand.Equals);

                Assert.AreEqual("15", Find<TextBlock>(window, "textBlock_Display").Text);
                Assert.AreEqual("12 + 3 =", Find<TextBlock>(window, "textBlock_Expression").Text);
                ItemsControl history = Find<ItemsControl>(window, "itemsControl_History");
                Assert.AreEqual(1, history.Items.Count);
                Assert.AreEqual(Visibility.Collapsed, Find<TextBlock>(window, "textBlock_HistoryEmpty").Visibility);
            });
        }

        [TestMethod]
        public void 全てのボタンのTagがコマンド名になっている()
        {
            StaRunner.Run(() =>
            {
                MainWindow window = CreateWindow();
                UniformGrid keys = Find<UniformGrid>(window, "grid_Keys");

                Assert.AreEqual(24, keys.Children.Count);
                foreach (Button button in keys.Children.OfType<Button>())
                {
                    CalcCommand command;
                    Assert.IsTrue(Enum.TryParse(button.Tag as String, out command), "Tag不正: " + button.Content);
                }
            });
        }

        [TestMethod]
        public void メモリーが空のときMCとMRは押せない()
        {
            StaRunner.Run(() =>
            {
                MainWindow window = CreateWindow();
                Assert.IsFalse(Find<Button>(window, "button_MemoryRecall").IsEnabled);
                Assert.IsFalse(Find<Button>(window, "button_MemoryClear").IsEnabled);

                Run(window, CalcCommand.Digit5, CalcCommand.MemoryStore);

                Assert.IsTrue(Find<Button>(window, "button_MemoryRecall").IsEnabled);
                Assert.IsTrue(Find<Button>(window, "button_MemoryClear").IsEnabled);
            });
        }

        [TestMethod]
        public void エラー中は演算子ボタンが押せない()
        {
            StaRunner.Run(() =>
            {
                MainWindow window = CreateWindow();

                Run(window, CalcCommand.Digit1, CalcCommand.Divide, CalcCommand.Digit0, CalcCommand.Equals);

                Assert.AreEqual("0 で割ることはできません", Find<TextBlock>(window, "textBlock_Display").Text);
                Button add = Find<UniformGrid>(window, "grid_Keys").Children.OfType<Button>().First(b => (String)b.Tag == "Add");
                Assert.IsFalse(add.IsEnabled);
                Button seven = Find<UniformGrid>(window, "grid_Keys").Children.OfType<Button>().First(b => (String)b.Tag == "Digit7");
                Assert.IsTrue(seven.IsEnabled);
            });
        }

        [TestMethod]
        public void コピーは桁区切りなしでクリップボードへ()
        {
            StaRunner.Run(() =>
            {
                String copied = null;
                MainWindow window = CreateWindow(text => copied = text);

                Run(window, CalcCommand.Digit1, CalcCommand.Digit2, CalcCommand.Digit3, CalcCommand.Digit4, CalcCommand.Copy);

                Assert.AreEqual("1234", copied);
            });
        }

        [TestMethod]
        public void 貼り付けた値が表示される()
        {
            StaRunner.Run(() =>
            {
                MainWindow window = CreateWindow(pasteText: "12,345");

                Run(window, CalcCommand.Paste);

                Assert.AreEqual("12,345", Find<TextBlock>(window, "textBlock_Display").Text);
            });
        }

        [TestMethod]
        public void クリップボードが空なら貼り付けても変わらない()
        {
            StaRunner.Run(() =>
            {
                MainWindow window = CreateWindow(pasteText: null);

                Run(window, CalcCommand.Digit7, CalcCommand.Paste);

                Assert.AreEqual("7", Find<TextBlock>(window, "textBlock_Display").Text);
            });
        }

        [TestMethod]
        public void 履歴を呼び戻せる()
        {
            StaRunner.Run(() =>
            {
                MainWindow window = CreateWindow();
                Run(window, CalcCommand.Digit2, CalcCommand.Multiply, CalcCommand.Digit4, CalcCommand.Equals, CalcCommand.Clear);

                window.RecallHistory(0);

                Assert.AreEqual("8", Find<TextBlock>(window, "textBlock_Display").Text);
            });
        }
    }
}
