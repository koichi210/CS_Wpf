using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StandardTemplate.Wpf.Tests;

namespace ScreenSaver.Tests
{
    /// <summary>
    /// 設定画面(SettingsWindow)と絵柄(SceneHost)を実際に生成して操作するテスト。
    /// 設定は一時フォルダへ保存し、「全画面で試す」は本当に起動しないよう LaunchFullScreen を差し替える。
    /// </summary>
    [TestClass]
    public class SettingsWindowTests
    {
        private String _folder;

        [TestInitialize]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "ScreenSaverWindowTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TestCleanup]
        public void TearDown()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        private static T Find<T>(Window window, String name) where T : class
        {
            T control = window.FindName(name) as T;
            Assert.IsNotNull(control, name + " が見つからない");
            return control;
        }

        private static void SelectScene(SettingsWindow window, SceneKind scene)
        {
            ComboBox comboBox = Find<ComboBox>(window, "comboBox_Scene");
            foreach (ComboBoxItem item in comboBox.Items)
            {
                if ((String)item.Tag == scene.ToString())
                {
                    comboBox.SelectedItem = item;
                }
            }
        }

        [TestMethod]
        public void 初回は既定値が画面に出る()
        {
            StaRunner.Run(() =>
            {
                SettingsWindow window = new SettingsWindow(_folder);

                Assert.AreEqual("ScreenSaver", window.Title);
                Assert.AreEqual("Clock", (String)((ComboBoxItem)Find<ComboBox>(window, "comboBox_Scene").SelectedItem).Tag);
                Assert.AreEqual(5, Find<Slider>(window, "slider_Speed").Value);
                Assert.AreEqual(true, Find<CheckBox>(window, "checkBox_Use24Hour").IsChecked);
                // 時計の絵柄では「時計を重ねる」は意味が無いので押せない
                Assert.IsFalse(Find<CheckBox>(window, "checkBox_ShowClockOverlay").IsEnabled);
            });
        }

        [TestMethod]
        public void 画面で変えた設定を保存すると次に開いたとき復元される()
        {
            StaRunner.Run(() =>
            {
                SettingsWindow window = new SettingsWindow(_folder);
                SelectScene(window, SceneKind.Bubbles);
                Find<Slider>(window, "slider_Speed").Value = 9;
                Find<CheckBox>(window, "checkBox_ShowSeconds").IsChecked = false;
                Find<CheckBox>(window, "checkBox_ShowClockOverlay").IsChecked = false;

                Assert.IsTrue(window.SaveSettings());

                SettingsWindow reopened = new SettingsWindow(_folder);
                Assert.AreEqual("Bubbles", (String)((ComboBoxItem)Find<ComboBox>(reopened, "comboBox_Scene").SelectedItem).Tag);
                Assert.AreEqual(9, Find<Slider>(reopened, "slider_Speed").Value);
                Assert.AreEqual(false, Find<CheckBox>(reopened, "checkBox_ShowSeconds").IsChecked);
                Assert.AreEqual(false, Find<CheckBox>(reopened, "checkBox_ShowClockOverlay").IsChecked);
                Assert.IsTrue(Find<CheckBox>(reopened, "checkBox_ShowClockOverlay").IsEnabled);

                ScreenSaverSettings loaded = SettingsStore.Load(SettingsStore.GetFilePath(_folder));
                Assert.AreEqual(SceneKind.Bubbles, loaded.Scene);
                Assert.AreEqual(9, loaded.Speed);
            });
        }

        [TestMethod]
        public void 変えた設定はすぐ見本に反映される()
        {
            StaRunner.Run(() =>
            {
                SettingsWindow window = new SettingsWindow(_folder);
                SceneHost preview = (SceneHost)Find<Border>(window, "border_Preview").Child;
                Assert.IsInstanceOfType(preview.Scene, typeof(ClockScene));

                SelectScene(window, SceneKind.Starfield);
                Assert.IsInstanceOfType(preview.Scene, typeof(StarfieldScene));

                Find<Slider>(window, "slider_Speed").Value = 2;
                Assert.AreEqual(2, preview.Scene.Settings.Speed);
                Assert.AreEqual("2", Find<TextBlock>(window, "textBlock_SpeedValue").Text);
            });
        }

        [TestMethod]
        public void 全画面で試すは保存してからスラッシュsで起動する()
        {
            StaRunner.Run(() =>
            {
                SettingsWindow window = new SettingsWindow(_folder);
                String launched = null;
                window.LaunchFullScreen = args => launched = args;
                SelectScene(window, SceneKind.Starfield);

                window.TestFullScreen();

                Assert.AreEqual("/s", launched);
                Assert.AreEqual(SceneKind.Starfield, SettingsStore.Load(SettingsStore.GetFilePath(_folder)).Scene);
            });
        }

        [TestMethod]
        public void どの絵柄も例外なく動かして描ける()
        {
            StaRunner.Run(() =>
            {
                foreach (SceneKind kind in new[] { SceneKind.Clock, SceneKind.Starfield, SceneKind.Bubbles })
                {
                    foreach (Boolean overlay in new[] { true, false })
                    {
                        ScreenSaverSettings settings = new ScreenSaverSettings { Scene = kind, ShowClockOverlay = overlay, Use24Hour = !overlay };
                        SceneHost host = new SceneHost(settings, 123);
                        Size size = new Size(320, 180);
                        host.Measure(size);
                        host.Arrange(new Rect(size));
                        for (int i = 0; i < 120; i++)
                        {
                            host.Scene.Update(1 / 30.0, size);
                        }

                        // 実際に画像へ描いてみて、真っ黒(何も描かれていない)でないことを確かめる
                        RenderTargetBitmap bitmap = new RenderTargetBitmap(320, 180, 96, 96, PixelFormats.Pbgra32);
                        bitmap.Render(host);
                        byte[] pixels = new byte[320 * 180 * 4];
                        bitmap.CopyPixels(pixels, 320 * 4, 0);
                        Boolean hasColor = false;
                        for (int p = 0; p < pixels.Length && !hasColor; p += 4)
                        {
                            hasColor = pixels[p] > 30 || pixels[p + 1] > 30 || pixels[p + 2] > 30;
                        }
                        Assert.IsTrue(hasColor, kind + " overlay=" + overlay + " が何も描かれていない");
                    }
                }
            });
        }

        [TestMethod]
        public void 絵柄の種類ごとに正しいクラスが作られる()
        {
            StaRunner.Run(() =>
            {
                Assert.IsInstanceOfType(SceneBase.Create(new ScreenSaverSettings { Scene = SceneKind.Clock }, new Random(1)), typeof(ClockScene));
                Assert.IsInstanceOfType(SceneBase.Create(new ScreenSaverSettings { Scene = SceneKind.Starfield }, new Random(1)), typeof(StarfieldScene));
                Assert.IsInstanceOfType(SceneBase.Create(new ScreenSaverSettings { Scene = SceneKind.Bubbles }, new Random(1)), typeof(BubblesScene));
            });
        }
    }
}
