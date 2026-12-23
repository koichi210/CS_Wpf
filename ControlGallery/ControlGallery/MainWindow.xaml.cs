using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Packaging;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Xps.Packaging;

namespace ControlGallery
{
    public partial class MainWindow : Window
    {
        private const Int32 _maxLogLines = 100;
        private const String _documentUri = "memorystream://sample.xps";

        private Int32 _repeatCount;
        private Package _documentPackage;

        public MainWindow()
        {
            InitializeComponent();
            UpdateFilter();
            webBrowser_Sample.NavigateToString("<meta charset='utf-8'><body style='font-family:sans-serif'><b>HTML</b> を表示しています</body>");
            frame_Sample.Content = new TextBlock { Text = "1つ目の画面", Margin = new Thickness(6) };
            Loaded += (sender, e) => ShowSampleDocument();
            Closed += (sender, e) => CloseSampleDocument();
        }

        /// <summary>全部のタブにある見本</summary>
        public IEnumerable<ControlSample> Samples
        {
            get { return tabControl_Main.Items.Cast<TabItem>().SelectMany(SamplesIn); }
        }

        private static IEnumerable<ControlSample> SamplesIn(TabItem tab)
        {
            ScrollViewer viewer = (ScrollViewer)tab.Content;
            return ((Panel)viewer.Content).Children.OfType<ControlSample>();
        }

        // 探す言葉に合う見本だけを出し、1つも残らないタブは隠す
        private void UpdateFilter()
        {
            String keyword = textBox_Search.Text.Trim();
            Int32 count = 0;
            TabItem firstVisible = null;
            foreach (TabItem tab in tabControl_Main.Items)
            {
                Boolean any = false;
                foreach (ControlSample sample in SamplesIn(tab))
                {
                    Boolean match = sample.Matches(keyword);
                    sample.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                    any |= match;
                    count += match ? 1 : 0;
                }
                tab.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
                if (any && firstVisible == null)
                {
                    firstVisible = tab;
                }
            }
            tabControl_Main.Visibility = firstVisible == null ? Visibility.Hidden : Visibility.Visible;
            TabItem selected = tabControl_Main.SelectedItem as TabItem;
            if (firstVisible != null && (selected == null || selected.Visibility != Visibility.Visible))
            {
                tabControl_Main.SelectedItem = firstVisible;
            }
            textBlock_Count.Text = count + "個";
        }

        private void Log(String controlName, String message)
        {
            // InitializeComponent の途中(初期値の設定)で起きたイベントは記録しない
            if (listBox_Log == null)
            {
                return;
            }
            listBox_Log.Items.Insert(0, DateTime.Now.ToString("HH:mm:ss") + "  " + controlName + ": " + message);
            if (listBox_Log.Items.Count > _maxLogLines)
            {
                listBox_Log.Items.RemoveAt(_maxLogLines);
            }
        }

        // DocumentViewer は XPS の文書だけを表示できるので、メモリの中に1ページ分を作って見せる
        private void ShowSampleDocument()
        {
            if (_documentPackage != null)
            {
                return;
            }
            FixedPage page = new FixedPage { Width = 400, Height = 300, Background = Brushes.White };
            page.Children.Add(new TextBlock { Text = "文書の1ページ目", FontSize = 28, Margin = new Thickness(40) });
            PageContent content = new PageContent();
            ((System.Windows.Markup.IAddChild)content).AddChild(page);
            FixedDocument document = new FixedDocument();
            document.Pages.Add(content);

            _documentPackage = Package.Open(new MemoryStream(), FileMode.Create, FileAccess.ReadWrite);
            PackageStore.AddPackage(new Uri(_documentUri), _documentPackage);
            XpsDocument xps = new XpsDocument(_documentPackage, CompressionOption.NotCompressed, _documentUri);
            XpsDocument.CreateXpsDocumentWriter(xps).Write(document);
            documentViewer_Sample.Document = xps.GetFixedDocumentSequence();
            documentViewer_Sample.FitToWidth();
        }

        private void CloseSampleDocument()
        {
            if (_documentPackage == null)
            {
                return;
            }
            documentViewer_Sample.Document = null;
            PackageStore.RemovePackage(new Uri(_documentUri));
            _documentPackage.Close();
            _documentPackage = null;
        }

        private void textBox_Search_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateFilter();
        }

        private void button_Sample_Click(object sender, RoutedEventArgs e)
        {
            Log("Button", "押された");
        }

        private void repeatButton_Sample_Click(object sender, RoutedEventArgs e)
        {
            Log("RepeatButton", ++_repeatCount + "回目");
        }

        private void toggleButton_Sample_Changed(object sender, RoutedEventArgs e)
        {
            Log("ToggleButton", OnOff(toggleButton_Sample.IsChecked));
        }

        private void checkBox_Sample_Changed(object sender, RoutedEventArgs e)
        {
            Log("CheckBox", OnOff(checkBox_Sample.IsChecked));
        }

        private static String OnOff(Boolean? value)
        {
            return value == true ? "オン" : "オフ";
        }

        private void radioButton_Sample_Checked(object sender, RoutedEventArgs e)
        {
            Log("RadioButton", ((RadioButton)sender).Content + " を選んだ");
        }

        private void comboBox_Sample_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            Log("ComboBox", ((SampleItem)comboBox_Sample.SelectedItem)?.Name + " を選んだ");
        }

        private void calendar_Sample_SelectedDatesChanged(object sender, SelectionChangedEventArgs e)
        {
            Log("Calendar", calendar_Sample.SelectedDate?.ToString("yyyy/MM/dd"));
        }

        private void datePicker_Sample_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            Log("DatePicker", datePicker_Sample.SelectedDate?.ToString("yyyy/MM/dd") ?? "空にした");
        }

        private void hyperlink_Sample_Click(object sender, RoutedEventArgs e)
        {
            Log("Hyperlink", "押された");
        }

        private void textBox_Sample_LostFocus(object sender, RoutedEventArgs e)
        {
            Log("TextBox", textBox_Sample.Text.Length + "文字");
        }

        private void passwordBox_Sample_PasswordChanged(object sender, RoutedEventArgs e)
        {
            Log("PasswordBox", passwordBox_Sample.SecurePassword.Length + "文字(中身は出さない)");
        }

        private void inkCanvas_Sample_StrokeCollected(object sender, InkCanvasStrokeCollectedEventArgs e)
        {
            Log("InkCanvas", inkCanvas_Sample.Strokes.Count + "本目の線");
        }

        private void listBox_Sample_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            Log("ListBox", listBox_Sample.SelectedItems.Count + "個を選択中");
        }

        private void dataGrid_Sample_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            Log("DataGrid", e.Column.Header + " の編集を" + (e.EditAction == DataGridEditAction.Commit ? "決めた" : "やめた"));
        }

        private void treeView_Sample_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            Log("TreeView", ((SampleNode)e.NewValue)?.Name + " を選んだ");
        }

        private void expander_Sample_Changed(object sender, RoutedEventArgs e)
        {
            Log("Expander", expander_Sample.IsExpanded ? "開いた" : "閉じた");
        }

        private void menuItem_Sample_Click(object sender, RoutedEventArgs e)
        {
            Log("MenuItem", ((MenuItem)sender).Header + " を選んだ");
        }

        private void scrollBar_Sample_Scroll(object sender, ScrollEventArgs e)
        {
            Log("ScrollBar", e.NewValue.ToString("0"));
        }

        private void button_PlaySound_Click(object sender, RoutedEventArgs e)
        {
            String windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            mediaElement_Sample.Source = new Uri(Path.Combine(windows, @"Media\Alarm01.wav"));
            mediaElement_Sample.Stop();
            mediaElement_Sample.Play();
            Log("MediaElement", "再生");
        }

        private void mediaElement_Sample_MediaFailed(object sender, ExceptionRoutedEventArgs e)
        {
            Log("MediaElement", "再生できなかった(" + e.ErrorException.Message + ")");
        }
    }
}
