using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StandardTemplate.Wpf.Tests;

namespace ControlGallery.Tests
{
    [TestClass]
    public class MainWindowTests
    {
        // ツールボックスの「すべての WPF コントロール」に出る部品
        private static readonly String[] _toolboxControls =
        {
            "Border", "Button", "Calendar", "Canvas", "CheckBox", "ComboBox", "ContentControl", "DataGrid", "DatePicker",
            "DockPanel", "DocumentViewer", "Ellipse", "Expander", "Frame", "Grid", "GridSplitter", "GroupBox", "Image",
            "Label", "ListBox", "ListView", "MediaElement", "Menu", "PasswordBox", "ProgressBar", "RadioButton", "Rectangle",
            "RichTextBox", "ScrollBar", "ScrollViewer", "Separator", "Slider", "StackPanel", "StatusBar", "TabControl",
            "TextBlock", "TextBox", "ToolBar", "ToolBarTray", "TreeView", "Viewbox", "WebBrowser", "WindowsFormsHost", "WrapPanel",
        };

        private static void WithWindow(Action<MainWindow> test)
        {
            StaRunner.Run(() => test(new MainWindow()));
        }

        private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
        {
            foreach (DependencyObject child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                yield return child;
                foreach (DependencyObject item in Descendants(child))
                {
                    yield return item;
                }
            }
        }

        private static ListBox LogOf(MainWindow window)
        {
            return (ListBox)window.FindName("listBox_Log");
        }

        [TestMethod]
        public void ツールボックスの部品の実物が全部ある()
        {
            WithWindow(window =>
            {
                HashSet<String> used = new HashSet<String>(window.Samples.SelectMany(Descendants).Select(item => item.GetType().Name));
                String[] missing = _toolboxControls.Where(name => !used.Contains(name)).ToArray();
                Assert.AreEqual(String.Empty, String.Join(", ", missing));
            });
        }

        [TestMethod]
        public void 見本には名前と使いどころと中身があり名前は重ならない()
        {
            WithWindow(window =>
            {
                ControlSample[] samples = window.Samples.ToArray();
                Assert.IsTrue(samples.All(s => !String.IsNullOrEmpty((String)s.Header) && !String.IsNullOrEmpty(s.Usage) && s.Content != null));
                Assert.AreEqual(samples.Length, samples.Select(s => s.Header).Distinct().Count());
            });
        }

        [TestMethod]
        public void 起動直後の記録は空()
        {
            WithWindow(window => Assert.AreEqual(0, LogOf(window).Items.Count));
        }

        [TestMethod]
        public void 絞り込むと合う見本とタブだけが残り消すと元に戻る()
        {
            WithWindow(window =>
            {
                TextBox search = (TextBox)window.FindName("textBox_Search");
                TabControl tabs = (TabControl)window.FindName("tabControl_Main");
                TextBlock count = (TextBlock)window.FindName("textBlock_Count");

                search.Text = "treeview";
                Assert.AreEqual("1個", count.Text);
                Assert.AreEqual("一覧・表", ((TabItem)tabs.SelectedItem).Header);
                Assert.AreEqual(1, tabs.Items.Cast<TabItem>().Count(tab => tab.Visibility == Visibility.Visible));

                search.Text = "どこにもない言葉";
                Assert.AreEqual("0個", count.Text);
                Assert.AreEqual(Visibility.Hidden, tabs.Visibility);

                search.Text = String.Empty;
                Assert.AreEqual(window.Samples.Count() + "個", count.Text);
                Assert.AreEqual(Visibility.Visible, tabs.Visibility);
            });
        }

        [TestMethod]
        public void 触ると記録の先頭に出る()
        {
            WithWindow(window =>
            {
                ((Button)window.FindName("button_Sample")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                StringAssert.EndsWith((String)LogOf(window).Items[0], "Button: 押された");
                ((ToggleButton)window.FindName("toggleButton_Sample")).IsChecked = true;
                StringAssert.EndsWith((String)LogOf(window).Items[0], "ToggleButton: オン");
                ((RadioButton)window.FindName("radioButton_Medium")).IsChecked = true;
                StringAssert.EndsWith((String)LogOf(window).Items[0], "RadioButton: 中 を選んだ");
            });
        }

        [TestMethod]
        public void パスワードの中身は記録に出ない()
        {
            WithWindow(window =>
            {
                ((PasswordBox)window.FindName("passwordBox_Sample")).Password = "himitsu";
                String line = (String)LogOf(window).Items[0];
                StringAssert.Contains(line, "7文字");
                Assert.IsFalse(line.Contains("himitsu"));
            });
        }

        [TestMethod]
        public void 記録は100行までで古いものから消える()
        {
            WithWindow(window =>
            {
                Button button = (Button)window.FindName("button_Sample");
                for (Int32 i = 0; i < 120; i++)
                {
                    button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                }
                Assert.AreEqual(100, LogOf(window).Items.Count);
            });
        }
    }
}
