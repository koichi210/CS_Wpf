using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

namespace FileEncryption
{
    public partial class MainWindow : Window
    {
        private readonly ObservableCollection<string> _targets = new ObservableCollection<string>();
        private readonly ObservableCollection<FileResult> _results = new ObservableCollection<FileResult>();
        private CancellationTokenSource _cancel;
        private bool _closeRequested;

        // ダイアログ表示。テストで本物のダイアログが出て止まらないよう差し替えられるようにしてある
        internal Action<string> ShowMessage { get; set; }
        internal Func<string, bool> Confirm { get; set; }

        public MainWindow()
        {
            InitializeComponent();
            listBox_Targets.ItemsSource = _targets;
            listView_Results.ItemsSource = _results;
            ShowMessage = text => MessageBox.Show(this, text, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            Confirm = text => MessageBox.Show(this, text, Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        internal IReadOnlyList<string> Targets
        {
            get { return _targets; }
        }

        internal IReadOnlyList<FileResult> Results
        {
            get { return _results; }
        }

        internal bool IsRunning
        {
            get { return _cancel != null; }
        }

        // パスワード欄は「表示」チェックで PasswordBox と TextBox を入れ替えているので、見えている方から読む
        internal string Password
        {
            get { return textBox_Password.Visibility == Visibility.Visible ? textBox_Password.Text : passwordBox_Password.Password; }
        }

        internal string ConfirmPassword
        {
            get { return textBox_Password.Visibility == Visibility.Visible ? textBox_Confirm.Text : passwordBox_Confirm.Password; }
        }

        /// <summary>対象一覧に追加する(同じパスは1回だけ)。</summary>
        internal void AddTargets(IEnumerable<string> paths)
        {
            if (paths == null)
            {
                return;
            }
            foreach (string path in paths)
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }
                if (!_targets.Contains(path, StringComparer.OrdinalIgnoreCase))
                {
                    _targets.Add(path);
                }
            }
        }

        private void Window_PreviewDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) && !IsRunning)
            {
                e.Effects = DragDropEffects.Copy;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void Window_PreviewDrop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            if (IsRunning || !e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                return;
            }
            AddTargets(e.Data.GetData(DataFormats.FileDrop) as string[]);
        }

        private void button_AddFiles_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new OpenFileDialog { Multiselect = true, Title = "暗号化/復号するファイルを選択" };
            if (dialog.ShowDialog(this) == true)
            {
                AddTargets(dialog.FileNames);
            }
        }

        private void button_RemoveSelected_Click(object sender, RoutedEventArgs e)
        {
            foreach (string item in listBox_Targets.SelectedItems.Cast<string>().ToList())
            {
                _targets.Remove(item);
            }
        }

        private void button_ClearTargets_Click(object sender, RoutedEventArgs e)
        {
            _targets.Clear();
        }

        private void checkBox_ShowPassword_Changed(object sender, RoutedEventArgs e)
        {
            ApplyPasswordVisible(checkBox_ShowPassword.IsChecked == true);
        }

        /// <summary>「パスワードを表示」のチェックを切り替える(画面でチェックしたのと同じ)。</summary>
        internal void SetPasswordVisible(bool visible)
        {
            checkBox_ShowPassword.IsChecked = visible;
            ApplyPasswordVisible(visible);
        }

        // 表示/非表示を切り替えるとき、今入っている値を相手の欄へ写してから入れ替える。
        // すでにその状態なら何もしない(2回呼ばれても、空になった欄の値で上書きしないように)
        private void ApplyPasswordVisible(bool visible)
        {
            bool currentlyVisible = textBox_Password.Visibility == Visibility.Visible;
            if (currentlyVisible == visible)
            {
                return;
            }
            if (visible)
            {
                textBox_Password.Text = passwordBox_Password.Password;
                textBox_Confirm.Text = passwordBox_Confirm.Password;
            }
            else
            {
                passwordBox_Password.Password = textBox_Password.Text;
                passwordBox_Confirm.Password = textBox_Confirm.Text;
                textBox_Password.Clear();
                textBox_Confirm.Clear();
            }
            textBox_Password.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            textBox_Confirm.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            passwordBox_Password.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
            passwordBox_Confirm.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
        }

        private async void button_Encrypt_Click(object sender, RoutedEventArgs e)
        {
            await StartAsync(CryptoMode.Encrypt);
        }

        private async void button_Decrypt_Click(object sender, RoutedEventArgs e)
        {
            await StartAsync(CryptoMode.Decrypt);
        }

        private void button_Cancel_Click(object sender, RoutedEventArgs e)
        {
            _cancel?.Cancel();
            textBlock_Status.Text = "キャンセルしています…";
        }

        /// <summary>入力を確かめ、問題なければ実行用の設定を返す。実行しないなら null(理由はダイアログで伝える)。</summary>
        internal BatchOptions PrepareOptions(CryptoMode mode)
        {
            string error = InputValidator.Validate(mode, _targets.Count, Password, ConfirmPassword);
            if (error != null)
            {
                ShowMessage(error);
                return null;
            }
            if (mode == CryptoMode.Encrypt && InputValidator.IsWeakPassword(Password)
                && !Confirm("パスワードが " + InputValidator.RecommendedMinPasswordLength + " 文字未満で、推測されやすいです。このまま暗号化しますか？"))
            {
                return null;
            }

            bool deleteSource = checkBox_DeleteSource.IsChecked == true;
            if (deleteSource)
            {
                string what = mode == CryptoMode.Encrypt
                    ? "暗号化に成功した元ファイルを削除します。パスワードを忘れると二度と戻せません。よろしいですか？"
                    : "復号に成功した .enc ファイルを削除します。よろしいですか？";
                if (!Confirm(what))
                {
                    return null;
                }
            }
            return new BatchOptions { Mode = mode, Password = Password, DeleteSourceOnSuccess = deleteSource };
        }

        private async Task StartAsync(CryptoMode mode)
        {
            if (IsRunning)
            {
                return;
            }
            BatchOptions options = PrepareOptions(mode);
            if (options == null)
            {
                return;
            }

            List<string> targets = _targets.ToList();
            _results.Clear();
            _cancel = new CancellationTokenSource();
            SetRunning(true);
            progressBar.Value = 0;
            textBlock_Status.Text = "開始しています…";

            Progress<ProgressInfo> progress = new Progress<ProgressInfo>(ShowProgress);
            CancellationToken token = _cancel.Token;
            List<FileResult> results;
            try
            {
                results = await Task.Run(() => FileProcessor.Run(targets, options, progress, token));
            }
            catch (Exception ex)
            {
                results = new List<FileResult> { new FileResult { Kind = ResultKind.Failed, SourcePath = "", Message = "予期しないエラー: " + ex.Message } };
            }
            finally
            {
                _cancel.Dispose();
                _cancel = null;
                SetRunning(false);
            }

            foreach (FileResult result in results)
            {
                _results.Add(result);
            }
            progressBar.Value = 1;
            textBlock_Status.Text = Summarize(mode, results);

            // 成功したものは対象一覧から外す(続けて別の操作をしたときに二重に処理しないように)
            if (results.Count > 0 && results.All(r => r.Kind == ResultKind.Success))
            {
                _targets.Clear();
            }

            if (_closeRequested)
            {
                Close();
            }
        }

        internal static string Summarize(CryptoMode mode, IList<FileResult> results)
        {
            string verb = mode == CryptoMode.Encrypt ? "暗号化" : "復号";
            int success = results.Count(r => r.Kind == ResultKind.Success);
            int failed = results.Count(r => r.Kind == ResultKind.Failed);
            int skipped = results.Count(r => r.Kind == ResultKind.Skipped);
            int canceled = results.Count(r => r.Kind == ResultKind.Canceled);
            string text = verb + "完了: 成功 " + success + " 件";
            if (failed > 0)
            {
                text += " / 失敗 " + failed + " 件";
            }
            if (skipped > 0)
            {
                text += " / スキップ " + skipped + " 件";
            }
            if (canceled > 0)
            {
                text += " / キャンセル " + canceled + " 件";
            }
            return text;
        }

        private void ShowProgress(ProgressInfo info)
        {
            progressBar.Value = info.Fraction;
            if (info.CurrentFile == null)
            {
                return;
            }
            string status = "(" + (info.FileIndex + 1) + "/" + info.FileCount + ") " + info.Phase + ": " + Path.GetFileName(info.CurrentFile);
            if (_cancel != null && _cancel.IsCancellationRequested)
            {
                status = "キャンセルしています… " + status;
            }
            textBlock_Status.Text = status;
        }

        private void SetRunning(bool running)
        {
            button_Encrypt.IsEnabled = !running;
            button_Decrypt.IsEnabled = !running;
            button_AddFiles.IsEnabled = !running;
            button_RemoveSelected.IsEnabled = !running;
            button_ClearTargets.IsEnabled = !running;
            checkBox_DeleteSource.IsEnabled = !running;
            button_Cancel.IsEnabled = running;
        }

        // 処理中に閉じられたら、キャンセルして後片付け(書きかけの一時ファイルの削除)が済んでから閉じる
        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (IsRunning)
            {
                _closeRequested = true;
                _cancel.Cancel();
                textBlock_Status.Text = "キャンセルしてから閉じます…";
                e.Cancel = true;
            }
        }
    }
}
