using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace ScreenSaver
{
    /// <summary>
    /// 起動引数でモードを切り替える。
    ///   /s        … 全モニターに全画面で表示
    ///   /c[:HWND] … 設定画面(引数なしも同じ)
    ///   /p HWND   … 「スクリーンセーバーの設定」画面の小さいプレビュー
    /// </summary>
    public partial class App : Application
    {
        private readonly List<SaverWindow> _saverWindows = new List<SaverWindow>();
        private PreviewHost _previewHost;
        private Boolean _isExiting;

        protected override void OnStartup(StartupEventArgs e)
        {
            StcWpfExceptionGuard.Install(this);
            base.OnStartup(e);

            ScreenSaverArgs args = ScreenSaverArgs.Parse(e.Args);
            switch (args.Mode)
            {
                case SaverMode.Show:
                    StartFullScreen();
                    break;
                case SaverMode.Preview:
                    StartPreview(args.WindowHandle);
                    break;
                case SaverMode.Settings:
                    StartSettings(args.WindowHandle);
                    break;
                default:
                    Shutdown();
                    break;
            }
        }

        private void StartFullScreen()
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            ScreenSaverSettings settings = SettingsStore.Load(SettingsStore.GetFilePath(SettingsStore.GetDefaultFolder()));

            // マウス位置の基準は起動した瞬間の位置。全ウィンドウで同じ判定器を共有する
            MouseMoveDetector detector = new MouseMoveDetector();
            System.Drawing.Point cursor = Forms.Cursor.Position;
            detector.SetOrigin(cursor.X, cursor.Y);

            int seed = Environment.TickCount;
            foreach (Forms.Screen screen in Forms.Screen.AllScreens)
            {
                // モニターごとに乱数の種を変えて、同じ絵が並ばないようにする
                SaverWindow window = new SaverWindow(settings, screen, detector, seed++);
                window.ExitRequested += (s, e) => ExitAll();
                window.Closed += (s, e) => ExitAll();
                _saverWindows.Add(window);
                if (screen.Primary)
                {
                    MainWindow = window;
                }
            }
            foreach (SaverWindow window in _saverWindows)
            {
                window.Show();
            }
            // キー入力を受けられるように、メインモニターのウィンドウを前に出す
            MainWindow?.Activate();
        }

        private void ExitAll()
        {
            if (_isExiting)
            {
                return;
            }
            _isExiting = true;
            Shutdown();
        }

        private void StartPreview(IntPtr parent)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            ScreenSaverSettings settings = SettingsStore.Load(SettingsStore.GetFilePath(SettingsStore.GetDefaultFolder()));
            if (!PreviewHost.TryStart(parent, settings, () => Shutdown(), out _previewHost))
            {
                Shutdown();
            }
        }

        private void StartSettings(IntPtr owner)
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            SettingsWindow window = new SettingsWindow();
            if (owner != IntPtr.Zero)
            {
                // 「スクリーンセーバーの設定」画面から開かれたときは、その画面の手前に出す
                new WindowInteropHelper(window).Owner = owner;
            }
            MainWindow = window;
            window.Show();
        }
    }
}
