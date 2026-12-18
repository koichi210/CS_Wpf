using System.Windows;

namespace ListViewFilter
{
    /// <summary>
    /// App.xaml の相互作用ロジック
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(System.Windows.StartupEventArgs e)
        {
            // 画面が小さく重い描画も無いので、GPU(Direct3D)を使わずソフトウェアで描く。
            // GPUドライバーの読み込みだけで専用メモリが20〜30MB増え、起動も遅くなるため(描画結果はほぼ同じ)。
            // ウィンドウを作る前に設定する必要があるので、base.OnStartup(StartupUriのウィンドウ生成)より前に置く
            System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            base.OnStartup(e);
        }
    }
}
