using System;
using System.Windows.Interop;
using System.Windows.Threading;

namespace ScreenSaver
{
    /// <summary>
    /// /p HWND のプレビュー。「スクリーンセーバーの設定」画面の小さいモニター絵の中(HWND)に、
    /// 子ウィンドウとして絵柄を描く。
    /// SetParent で後から親を付け替える代わりに、HwndSource を最初から親付きの子ウィンドウ(WS_CHILD)として作っている
    /// (作った瞬間に一瞬トップレベルで表示されるちらつきが無く、WPF でよく使われるやり方)。
    /// 親ウィンドウが消えたら(設定画面を閉じた・別の絵柄を選んだ)終了する。
    /// </summary>
    internal sealed class PreviewHost
    {
        private readonly IntPtr _parent;
        private readonly Action _onClosed;
        private HwndSource _source;
        private DispatcherTimer _watchTimer;
        private Boolean _isClosed;

        private PreviewHost(IntPtr parent, Action onClosed)
        {
            _parent = parent;
            _onClosed = onClosed;
        }

        /// <summary>プレビューを始める。親ウィンドウが無効なら false</summary>
        public static Boolean TryStart(IntPtr parent, ScreenSaverSettings settings, Action onClosed, out PreviewHost host)
        {
            host = null;
            NativeMethods.RECT rect;
            if (!NativeMethods.IsWindow(parent) || !NativeMethods.GetClientRect(parent, out rect))
            {
                return false;
            }

            host = new PreviewHost(parent, onClosed);
            host.Start(settings, rect);
            return true;
        }

        private void Start(ScreenSaverSettings settings, NativeMethods.RECT rect)
        {
            HwndSourceParameters parameters = new HwndSourceParameters("ScreenSaverPreview")
            {
                ParentWindow = _parent,
                WindowStyle = NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE | NativeMethods.WS_CLIPCHILDREN,
                PositionX = 0,
                PositionY = 0,
                Width = Math.Max(1, rect.Right - rect.Left),
                Height = Math.Max(1, rect.Bottom - rect.Top),
            };
            _source = new HwndSource(parameters);
            _source.Disposed += (s, e) => Close();
            _source.RootVisual = new SceneHost(settings, Environment.TickCount);

            // 親が消えると子(このウィンドウ)も壊されて Disposed が来るが、念のため定期的にも確かめる
            _watchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _watchTimer.Tick += (s, e) =>
            {
                if (!NativeMethods.IsWindow(_parent))
                {
                    Close();
                }
            };
            _watchTimer.Start();
        }

        private void Close()
        {
            if (_isClosed)
            {
                return;
            }
            _isClosed = true;
            _watchTimer?.Stop();
            if (_source != null && !_source.IsDisposed)
            {
                _source.Dispose();
            }
            _onClosed?.Invoke();
        }
    }
}
