using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ScreenSaver.Tests
{
    /// <summary>SettingsStore(設定の保存・読み込み)のテスト。一時フォルダに保存するので、ユーザーの実データには触れない</summary>
    [TestClass]
    public class SettingsTests
    {
        private String _folder;

        [TestInitialize]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "ScreenSaverTests_" + Guid.NewGuid().ToString("N"));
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

        private String FilePath
        {
            get { return SettingsStore.GetFilePath(_folder); }
        }

        [TestMethod]
        public void ファイルが無ければ既定値()
        {
            ScreenSaverSettings settings = SettingsStore.Load(FilePath);

            Assert.AreEqual(SceneKind.Clock, settings.Scene);
            Assert.AreEqual(ScreenSaverSettings.DefaultSpeed, settings.Speed);
            Assert.IsTrue(settings.Use24Hour);
            Assert.IsTrue(settings.ShowSeconds);
            Assert.IsTrue(settings.ShowDate);
            Assert.IsTrue(settings.ShowClockOverlay);
        }

        [TestMethod]
        public void 保存した設定をそのまま読める()
        {
            ScreenSaverSettings saved = new ScreenSaverSettings
            {
                Scene = SceneKind.Starfield,
                Speed = 8,
                Use24Hour = false,
                ShowSeconds = false,
                ShowDate = false,
                ShowClockOverlay = false,
            };

            Assert.IsTrue(SettingsStore.Save(FilePath, saved));
            ScreenSaverSettings loaded = SettingsStore.Load(FilePath);

            Assert.AreEqual(SceneKind.Starfield, loaded.Scene);
            Assert.AreEqual(8, loaded.Speed);
            Assert.IsFalse(loaded.Use24Hour);
            Assert.IsFalse(loaded.ShowSeconds);
            Assert.IsFalse(loaded.ShowDate);
            Assert.IsFalse(loaded.ShowClockOverlay);
        }

        [TestMethod]
        public void 保存ファイルはGenericProfile形式のJSON()
        {
            SettingsStore.Save(FilePath, new ScreenSaverSettings { Scene = SceneKind.Bubbles, Speed = 3 });
            String json = File.ReadAllText(FilePath);

            StringAssert.Contains(json, "\"Common|Scene\": \"Bubbles\"");
            StringAssert.Contains(json, "\"Common|Speed\": \"3\"");
        }

        [TestMethod]
        public void 壊れたファイルは既定値()
        {
            File.WriteAllText(FilePath, "{ これはJSONではない");

            ScreenSaverSettings settings = SettingsStore.Load(FilePath);

            Assert.AreEqual(SceneKind.Clock, settings.Scene);
            Assert.AreEqual(ScreenSaverSettings.DefaultSpeed, settings.Speed);
        }

        [TestMethod]
        public void おかしな値は既定値か範囲内に直す()
        {
            File.WriteAllText(FilePath,
                "{ \"Values\": { \"Common|Scene\": \"Rainbow\", \"Common|Speed\": \"500\", \"Common|Use24Hour\": \"yes\" } }");

            ScreenSaverSettings settings = SettingsStore.Load(FilePath);

            Assert.AreEqual(SceneKind.Clock, settings.Scene);
            Assert.AreEqual(ScreenSaverSettings.MaxSpeed, settings.Speed);
            Assert.IsTrue(settings.Use24Hour);
        }

        [TestMethod]
        public void 一部だけ書かれたファイルは残りが既定値()
        {
            File.WriteAllText(FilePath, "{ \"Values\": { \"Common|Scene\": \"Starfield\" } }");

            ScreenSaverSettings settings = SettingsStore.Load(FilePath);

            Assert.AreEqual(SceneKind.Starfield, settings.Scene);
            Assert.AreEqual(ScreenSaverSettings.DefaultSpeed, settings.Speed);
            Assert.IsTrue(settings.ShowDate);
        }

        [TestMethod]
        public void 絵柄名の読み取り()
        {
            Assert.AreEqual(SceneKind.Bubbles, SettingsStore.ParseScene("Bubbles", SceneKind.Clock));
            Assert.AreEqual(SceneKind.Bubbles, SettingsStore.ParseScene("bubbles", SceneKind.Clock));
            Assert.AreEqual(SceneKind.Clock, SettingsStore.ParseScene("99", SceneKind.Clock));
            Assert.AreEqual(SceneKind.Starfield, SettingsStore.ParseScene(null, SceneKind.Starfield));
        }
    }
}
