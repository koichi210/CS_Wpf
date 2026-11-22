using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace ScreenSaver
{
    /// <summary>
    /// スクリーンセーバーの設定画面(/c・引数なしで開く)。
    /// 左に見本を出し、絵柄・スピードなどを変えるとすぐ見本に反映する。OK で保存して閉じる。
    /// </summary>
    public partial class SettingsWindow : Window
    {
        private readonly String _settingFilePath;
        private readonly SceneHost _previewHost;
        // InitializeComponent 中やコントロールへ値を入れている最中の Changed イベントを無視するため
        private Boolean _isUpdatingControls = true;

        /// <summary>今の画面の設定(テスト用)</summary>
        internal ScreenSaverSettings Settings { get; private set; }

        // 「全画面で試す」で自分自身を /s で起動する処理。テストで本当に全画面を出さないよう差し替えられるようにしてある
        internal Action<String> LaunchFullScreen { get; set; }

        public SettingsWindow() : this(SettingsStore.GetDefaultFolder())
        {
        }

        // テスト用に、設定の保存先フォルダを差し替えられるようにしてある(ユーザーの実データに触れないため)
        internal SettingsWindow(String dataFolder)
        {
            InitializeComponent();
            _settingFilePath = SettingsStore.GetFilePath(dataFolder);
            LaunchFullScreen = StartSelf;

            Settings = SettingsStore.Load(_settingFilePath);
            ApplyToControls(Settings);

            _previewHost = new SceneHost(Settings, Environment.TickCount);
            border_Preview.Child = _previewHost;
            textBlock_DataFolder.Text = "設定の保存先: " + _settingFilePath;
        }

        private void ApplyToControls(ScreenSaverSettings settings)
        {
            _isUpdatingControls = true;
            foreach (ComboBoxItem item in comboBox_Scene.Items)
            {
                if ((String)item.Tag == settings.Scene.ToString())
                {
                    comboBox_Scene.SelectedItem = item;
                }
            }
            slider_Speed.Value = settings.Speed;
            textBlock_SpeedValue.Text = settings.Speed.ToString();
            checkBox_Use24Hour.IsChecked = settings.Use24Hour;
            checkBox_ShowSeconds.IsChecked = settings.ShowSeconds;
            checkBox_ShowDate.IsChecked = settings.ShowDate;
            checkBox_ShowClockOverlay.IsChecked = settings.ShowClockOverlay;
            UpdateOverlayCheckBox();
            _isUpdatingControls = false;
        }

        // 画面の値から設定を作り直して、見本に反映する
        internal void ReadFromControls()
        {
            ComboBoxItem selected = comboBox_Scene.SelectedItem as ComboBoxItem;
            Settings.Scene = SettingsStore.ParseScene(selected?.Tag as String, SceneKind.Clock);
            Settings.Speed = (int)Math.Round(slider_Speed.Value);
            Settings.Use24Hour = checkBox_Use24Hour.IsChecked == true;
            Settings.ShowSeconds = checkBox_ShowSeconds.IsChecked == true;
            Settings.ShowDate = checkBox_ShowDate.IsChecked == true;
            Settings.ShowClockOverlay = checkBox_ShowClockOverlay.IsChecked == true;

            textBlock_SpeedValue.Text = Settings.Speed.ToString();
            UpdateOverlayCheckBox();
            _previewHost?.ChangeSettings(Settings);
        }

        // 「時計を重ねる」は時計の絵柄では意味が無い(常に出る)ので押せなくする
        private void UpdateOverlayCheckBox()
        {
            ComboBoxItem selected = comboBox_Scene.SelectedItem as ComboBoxItem;
            checkBox_ShowClockOverlay.IsEnabled = (selected?.Tag as String) != SceneKind.Clock.ToString();
        }

        private void OnSettingChanged()
        {
            if (_isUpdatingControls)
            {
                return;
            }
            ReadFromControls();
        }

        private void comboBox_Scene_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            OnSettingChanged();
        }

        private void slider_Speed_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            OnSettingChanged();
        }

        private void Setting_Changed(object sender, RoutedEventArgs e)
        {
            OnSettingChanged();
        }

        /// <summary>画面の設定を保存する。保存できたら true</summary>
        internal Boolean SaveSettings()
        {
            ReadFromControls();
            Boolean saved = SettingsStore.Save(_settingFilePath, Settings);
            if (!saved)
            {
                MessageBox.Show(this, "設定を保存できなかったよ。" + Environment.NewLine + _settingFilePath, Title,
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            return saved;
        }

        private void button_Ok_Click(object sender, RoutedEventArgs e)
        {
            if (SaveSettings())
            {
                Close();
            }
        }

        private void button_Cancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void button_Test_Click(object sender, RoutedEventArgs e)
        {
            TestFullScreen();
        }

        internal void TestFullScreen()
        {
            // 全画面は別プロセス(/s)で出す。そちらは保存済みの設定を読むので、先に保存しておく
            if (SaveSettings())
            {
                LaunchFullScreen("/s");
            }
        }

        private static void StartSelf(String arguments)
        {
            String exePath = Assembly.GetEntryAssembly().Location;
            Process.Start(new ProcessStartInfo(exePath, arguments) { UseShellExecute = false });
        }
    }
}
