using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace ScreenSaver
{
    /// <summary>
    /// /s のときにモニター1枚ごとに出す全画面ウィンドウ。
    /// マウスを少し以上動かす・クリック・ホイール・キーのどれかで ExitRequested を出す(閉じるのは App 側でまとめて行う)。
    /// </summary>
    internal sealed class SaverWindow : Window
    {
        private readonly Forms.Screen _screen;
        private readonly MouseMoveDetector _mouseDetector;

        public SaverWindow(ScreenSaverSettings settings, Forms.Screen screen, MouseMoveDetector mouseDetector, int seed)
        {
            _screen = screen;
            _mouseDetector = mouseDetector;

            Title = "ScreenSaver";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Background = Brushes.Black;
            Cursor = Cursors.None;
            WindowStartupLocation = WindowStartupLocation.Manual;

            // まずはだいたいの位置(DPI 換算前)に置き、ウィンドウができた時点でピクセル単位で合わせ直す
            Left = screen.Bounds.Left;
            Top = screen.Bounds.Top;
            Width = screen.Bounds.Width;
            Height = screen.Bounds.Height;

            Content = new SceneHost(settings, seed);

            SourceInitialized += (s, e) => FitToScreen();
            MouseMove += OnMouseMove;
            PreviewMouseDown += (s, e) => RequestExit();
            PreviewMouseWheel += (s, e) => RequestExit();
            PreviewKeyDown += (s, e) => RequestExit();
        }

        public event EventHandler ExitRequested;

        // モニターの範囲(物理ピクセル)ぴったりに合わせる。DPI が違うモニターでも隙間ができないように Win32 で直接置く
        private void FitToScreen()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            System.Drawing.Rectangle bounds = _screen.Bounds;
            NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, bounds.Left, bounds.Top, bounds.Width, bounds.Height,
                NativeMethods.SWP_SHOWWINDOW);
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            // 位置は全モニター共通の画面座標で見る(どのウィンドウの上で動いても同じ基準で判定するため)
            System.Drawing.Point position = Forms.Cursor.Position;
            if (_mouseDetector.IsMovedEnough(position.X, position.Y))
            {
                RequestExit();
            }
        }

        private void RequestExit()
        {
            ExitRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
