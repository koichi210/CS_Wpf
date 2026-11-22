using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using StandardTemplate;

namespace Calculator
{
    /// <summary>
    /// Windows 標準電卓の「標準」モードくらいの使い勝手の電卓。
    /// 計算はすべて CalculatorEngine(Logic.cs)が行い、この画面はボタン・キーを渡して結果を表示するだけ。
    /// </summary>
    public partial class MainWindow : Window
    {
        // この幅より狭くしたら履歴欄を隠して、電卓本体だけにする
        private const double _historyVisibleMinWidth = 560;
        private const double _historyColumnWidth = 230;

        private readonly StcUtils _util = new StcUtils();

        internal CalculatorEngine Engine { get; } = new CalculatorEngine();

        // テストで本物のクリップボードを触らないよう差し替えられるようにしてある
        // (書き込みの既定は StcUtils.SetClipboardText。他アプリが掴んでいても数回リトライして落ちない)
        internal Func<String, Boolean> ClipboardWriter { get; set; }
        internal Func<String> ClipboardReader { get; set; }

        public MainWindow()
        {
            InitializeComponent();
            ClipboardWriter = _util.SetClipboardText;
            ClipboardReader = ReadClipboardText;

            Loaded += (s, e) => Focus();
            SizeChanged += (s, e) => UpdateHistoryVisibility();
            RefreshDisplay();
        }

        private static String ReadClipboardText()
        {
            try
            {
                return Clipboard.ContainsText() ? Clipboard.GetText() : null;
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                // 他のアプリがクリップボードを掴んでいるときは、貼り付けをあきらめる
                return null;
            }
        }

        private void CommandButton_Click(object sender, RoutedEventArgs e)
        {
            Button button = sender as Button;
            CalcCommand command;
            if (button != null && Enum.TryParse(button.Tag as String, out command))
            {
                ExecuteCommand(command);
            }
        }

        /// <summary>ボタン・キーボード共通の入口</summary>
        internal void ExecuteCommand(CalcCommand command)
        {
            if (!Engine.CanExecute(command))
            {
                return;
            }

            if (command == CalcCommand.Copy)
            {
                String text = Engine.GetCopyText();
                if (text != null)
                {
                    ClipboardWriter(text);
                }
            }
            else if (command == CalcCommand.Paste)
            {
                Engine.TryPaste(ClipboardReader());
            }
            else
            {
                Engine.Execute(command);
            }
            RefreshDisplay();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Alt+数字などシステムキー経由のものは e.Key が System になるので、実際のキーを見る
            Key key = (e.Key == Key.System) ? e.SystemKey : e.Key;
            CalcCommand? command = KeyMap.FromKey(key, Keyboard.Modifiers);
            if (command.HasValue)
            {
                ExecuteCommand(command.Value);
                e.Handled = true;
            }
        }

        private void Window_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            // Ctrl を押しているときの文字(Ctrl+C の制御文字など)は FromKey 側で処理済み
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                return;
            }
            Boolean handled = false;
            foreach (char c in e.Text)
            {
                CalcCommand? command = KeyMap.FromChar(c);
                if (command.HasValue)
                {
                    ExecuteCommand(command.Value);
                    handled = true;
                }
            }
            e.Handled = handled;
        }

        private void HistoryButton_Click(object sender, RoutedEventArgs e)
        {
            HistoryEntry entry = (sender as FrameworkElement)?.DataContext as HistoryEntry;
            if (entry == null)
            {
                return;
            }
            RecallHistory(Engine.History.ToList().IndexOf(entry));
        }

        internal void RecallHistory(int index)
        {
            Engine.RecallHistory(index);
            RefreshDisplay();
        }

        private void button_ClearHistory_Click(object sender, RoutedEventArgs e)
        {
            Engine.ClearHistory();
            RefreshDisplay();
        }

        private void UpdateHistoryVisibility()
        {
            column_History.Width = new GridLength(ActualWidth < _historyVisibleMinWidth ? 0 : _historyColumnWidth);
        }

        // エンジンの状態を画面へ写す(ボタン・キーを押すたびに呼ぶ)
        internal void RefreshDisplay()
        {
            textBlock_Display.Text = Engine.DisplayText;
            textBlock_Expression.Text = Engine.ExpressionText;

            foreach (Button button in grid_Keys.Children.OfType<Button>()
                         .Concat(new[] { button_MemoryClear, button_MemoryRecall, button_MemoryAdd, button_MemorySubtract, button_MemoryStore }))
            {
                CalcCommand command;
                if (Enum.TryParse(button.Tag as String, out command))
                {
                    button.IsEnabled = Engine.CanExecute(command);
                }
            }

            itemsControl_History.ItemsSource = Engine.History.ToList();
            textBlock_HistoryEmpty.Visibility = (Engine.History.Count == 0) ? Visibility.Visible : Visibility.Collapsed;
            button_ClearHistory.IsEnabled = Engine.History.Count > 0;
        }
    }
}
