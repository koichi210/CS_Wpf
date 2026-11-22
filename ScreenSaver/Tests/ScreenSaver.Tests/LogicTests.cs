using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ScreenSaver.Tests
{
    /// <summary>動き・色・時計の文字・終了判定など、描画以外のロジックのテスト</summary>
    [TestClass]
    public class LogicTests
    {
        // ---- マウス移動での終了判定 ----

        [TestMethod]
        public void マウス_少しの揺れでは終わらない()
        {
            MouseMoveDetector detector = new MouseMoveDetector(10);
            detector.SetOrigin(100, 100);

            Assert.IsFalse(detector.IsMovedEnough(100, 100));
            Assert.IsFalse(detector.IsMovedEnough(106, 108));
        }

        [TestMethod]
        public void マウス_しきい値を超えたら終わる()
        {
            MouseMoveDetector detector = new MouseMoveDetector(10);
            detector.SetOrigin(100, 100);

            Assert.IsTrue(detector.IsMovedEnough(111, 100));
            Assert.IsTrue(detector.IsMovedEnough(92, 92));
        }

        [TestMethod]
        public void マウス_基準が無ければ最初の位置が基準になる()
        {
            MouseMoveDetector detector = new MouseMoveDetector(10);

            Assert.IsFalse(detector.IsMovedEnough(500, 500));
            Assert.IsFalse(detector.IsMovedEnough(505, 505));
            Assert.IsTrue(detector.IsMovedEnough(520, 500));
        }

        // ---- 跳ね返る動き ----

        [TestMethod]
        public void 跳ね返り_範囲内ならまっすぐ進む()
        {
            BounceMover mover = new BounceMover(10, 20, 5, -3);
            mover.Step(1, 100, 100, 10, 10);

            Assert.AreEqual(15, mover.X, 1e-9);
            Assert.AreEqual(17, mover.Y, 1e-9);
        }

        [TestMethod]
        public void 跳ね返り_右の壁で向きが反転する()
        {
            BounceMover mover = new BounceMover(85, 50, 10, 0);
            // 動ける範囲は 0〜90 (100 - 10)。85 + 10 = 95 → 90 で跳ね返って 85
            mover.Step(1, 100, 100, 10, 10);

            Assert.AreEqual(85, mover.X, 1e-9);
            Assert.IsTrue(mover.VelocityX < 0);
        }

        [TestMethod]
        public void 跳ね返り_上の壁で向きが反転する()
        {
            BounceMover mover = new BounceMover(50, 3, 0, -5);
            mover.Step(1, 100, 100, 10, 10);

            Assert.AreEqual(2, mover.Y, 1e-9);
            Assert.IsTrue(mover.VelocityY > 0);
        }

        [TestMethod]
        public void 跳ね返り_長く動かしても必ず範囲内にいる()
        {
            BounceMover mover = new BounceMover(0, 0, 37, 23);
            for (int i = 0; i < 1000; i++)
            {
                mover.Step(0.37, 200, 120, 50, 30);
                Assert.IsTrue(mover.X >= 0 && mover.X <= 150, "X=" + mover.X);
                Assert.IsTrue(mover.Y >= 0 && mover.Y <= 90, "Y=" + mover.Y);
            }
        }

        [TestMethod]
        public void 跳ね返り_物が範囲より大きいときは左上に固定()
        {
            BounceMover mover = new BounceMover(30, 30, 5, 5);
            mover.Step(1, 100, 100, 200, 200);

            Assert.AreEqual(0, mover.X);
            Assert.AreEqual(0, mover.Y);
        }

        [TestMethod]
        public void 跳ね返り_急に範囲が縮んでも範囲内に戻る()
        {
            BounceMover mover = new BounceMover(900, 700, 1, 1);
            mover.Step(0.1, 160, 90, 40, 20);

            Assert.IsTrue(mover.X >= 0 && mover.X <= 120);
            Assert.IsTrue(mover.Y >= 0 && mover.Y <= 70);
        }

        // ---- 星空 ----

        [TestMethod]
        public void 星空_星は手前に近づく()
        {
            StarfieldModel model = new StarfieldModel(1, new Random(1));
            model.Stars[0] = new Star { X = 0.01, Y = 0.01, Z = 0.8 };
            model.Step(0.1, 1.0);

            Assert.AreEqual(0.8 - 0.1 * StarfieldModel.BaseSpeed, model.Stars[0].Z, 1e-9);
        }

        [TestMethod]
        public void 星空_速さの設定で進み方が変わる()
        {
            StarfieldModel slow = new StarfieldModel(1, new Random(1));
            StarfieldModel fast = new StarfieldModel(1, new Random(1));
            slow.Stars[0] = new Star { X = 0, Y = 0, Z = 0.9 };
            fast.Stars[0] = new Star { X = 0, Y = 0, Z = 0.9 };
            slow.Step(0.1, 0.2);
            fast.Step(0.1, 2.0);

            Assert.IsTrue(fast.Stars[0].Z < slow.Stars[0].Z);
        }

        [TestMethod]
        public void 星空_手前まで来た星は奥に戻る()
        {
            StarfieldModel model = new StarfieldModel(1, new Random(1));
            model.Stars[0] = new Star { X = 0, Y = 0, Z = StarfieldModel.NearZ + 0.001 };
            model.Step(0.1, 1.0);

            Assert.AreEqual(1.0, model.Stars[0].Z, 1e-9);
        }

        [TestMethod]
        public void 星空_画面の外へ出た星は奥に戻る()
        {
            StarfieldModel model = new StarfieldModel(1, new Random(1));
            model.Stars[0] = new Star { X = 0.9, Y = 0, Z = 0.5 };
            model.Step(0.1, 1.0);

            Assert.AreEqual(1.0, model.Stars[0].Z, 1e-9);
        }

        [TestMethod]
        public void 星空_長く動かしても星はいつも奥行きの範囲内()
        {
            StarfieldModel model = new StarfieldModel(200, new Random(7));
            for (int i = 0; i < 600; i++)
            {
                model.Step(1 / 60.0, 2.0);
            }
            foreach (Star star in model.Stars)
            {
                Assert.IsTrue(star.Z > StarfieldModel.NearZ && star.Z <= 1.0);
                Assert.IsTrue(star.X >= -1 && star.X <= 1);
            }
        }

        [TestMethod]
        public void 星空_中心の星は画面の中心に投影される()
        {
            double x;
            double y;
            Boolean visible = StarfieldModel.TryProject(new Star { X = 0, Y = 0, Z = 0.5 }, 800, 600, out x, out y);

            Assert.IsTrue(visible);
            Assert.AreEqual(400, x, 1e-9);
            Assert.AreEqual(300, y, 1e-9);
        }

        [TestMethod]
        public void 星空_手前の星ほど中心から離れて見える()
        {
            double farX;
            double nearX;
            double y;
            StarfieldModel.TryProject(new Star { X = 0.1, Y = 0, Z = 1.0 }, 800, 600, out farX, out y);
            StarfieldModel.TryProject(new Star { X = 0.1, Y = 0, Z = 0.2 }, 800, 600, out nearX, out y);

            Assert.IsTrue(nearX > farX);
            Assert.IsFalse(StarfieldModel.TryProject(new Star { X = 0.5, Y = 0, Z = 0.1 }, 800, 600, out nearX, out y));
        }

        // ---- バブル ----

        [TestMethod]
        public void バブル_上へ昇る()
        {
            BubbleModel model = new BubbleModel(1, 16.0 / 9.0, new Random(3));
            model.Bubbles[0].Y = 0.5;
            double before = model.Bubbles[0].Y;
            model.Step(0.5, 1.0);

            Assert.IsTrue(model.Bubbles[0].Y < before);
        }

        [TestMethod]
        public void バブル_上に抜けたら下から出直す()
        {
            BubbleModel model = new BubbleModel(1, 16.0 / 9.0, new Random(3));
            model.Bubbles[0].Y = -1;
            model.Step(0.01, 1.0);

            Assert.IsTrue(model.Bubbles[0].Y > 1.0);
        }

        [TestMethod]
        public void バブル_横位置は画面の横幅の範囲()
        {
            BubbleModel model = new BubbleModel(300, 2.0, new Random(5));
            foreach (Bubble bubble in model.Bubbles)
            {
                Assert.IsTrue(bubble.X >= 0 && bubble.X <= 2.0);
                Assert.IsTrue(bubble.Radius > 0);
            }
        }

        // ---- 色 ----

        [TestMethod]
        public void 色_HSVからRGB()
        {
            AssertRgb(255, 0, 0, 0, 1, 1);
            AssertRgb(0, 255, 0, 120, 1, 1);
            AssertRgb(0, 0, 255, 240, 1, 1);
            AssertRgb(255, 255, 255, 0, 0, 1);
            AssertRgb(0, 0, 0, 200, 1, 0);
            // 360度を超えた色相・マイナスの色相も回り込む
            AssertRgb(255, 0, 0, 360, 1, 1);
            AssertRgb(0, 0, 255, -120, 1, 1);
        }

        private static void AssertRgb(byte r, byte g, byte b, double hue, double saturation, double value)
        {
            byte actualR;
            byte actualG;
            byte actualB;
            ColorMath.HsvToRgb(hue, saturation, value, out actualR, out actualG, out actualB);
            Assert.AreEqual(r, actualR, "R hue=" + hue);
            Assert.AreEqual(g, actualG, "G hue=" + hue);
            Assert.AreEqual(b, actualB, "B hue=" + hue);
        }

        // ---- 時計の文字 ----

        [TestMethod]
        public void 時計_24時間表示()
        {
            DateTime time = new DateTime(2026, 11, 22, 13, 5, 9);
            Assert.AreEqual("13:05:09", ClockFormatter.FormatTime(time, true, true));
            Assert.AreEqual("13:05", ClockFormatter.FormatTime(time, true, false));
            Assert.AreEqual("00:00", ClockFormatter.FormatTime(new DateTime(2026, 1, 1, 0, 0, 0), true, false));
        }

        [TestMethod]
        public void 時計_12時間表示は午前午後()
        {
            Assert.AreEqual("午後 1:05:09", ClockFormatter.FormatTime(new DateTime(2026, 11, 22, 13, 5, 9), false, true));
            Assert.AreEqual("午前 12:00", ClockFormatter.FormatTime(new DateTime(2026, 11, 22, 0, 0, 0), false, false));
            Assert.AreEqual("午後 12:30", ClockFormatter.FormatTime(new DateTime(2026, 11, 22, 12, 30, 0), false, false));
            Assert.AreEqual("午前 11:59", ClockFormatter.FormatTime(new DateTime(2026, 11, 22, 11, 59, 0), false, false));
        }

        [TestMethod]
        public void 時計_日付と曜日()
        {
            Assert.AreEqual("2026年11月22日(日)", ClockFormatter.FormatDate(new DateTime(2026, 11, 22)));
            Assert.AreEqual("2026年1月1日(木)", ClockFormatter.FormatDate(new DateTime(2026, 1, 1)));
        }

        // ---- 設定 ----

        [TestMethod]
        public void 設定_速さは1から10に丸める()
        {
            ScreenSaverSettings settings = new ScreenSaverSettings();
            settings.Speed = 0;
            Assert.AreEqual(1, settings.Speed);
            settings.Speed = 99;
            Assert.AreEqual(10, settings.Speed);
        }

        [TestMethod]
        public void 設定_速さ5が等倍()
        {
            ScreenSaverSettings settings = new ScreenSaverSettings { Speed = 5 };
            Assert.AreEqual(1.0, settings.SpeedFactor, 1e-9);
            settings.Speed = 10;
            Assert.AreEqual(2.0, settings.SpeedFactor, 1e-9);
            settings.Speed = 1;
            Assert.AreEqual(0.2, settings.SpeedFactor, 1e-9);
        }

        [TestMethod]
        public void 設定_複製は別物()
        {
            ScreenSaverSettings settings = new ScreenSaverSettings { Scene = SceneKind.Bubbles, Speed = 8 };
            ScreenSaverSettings clone = settings.Clone();
            clone.Speed = 2;

            Assert.AreEqual(SceneKind.Bubbles, clone.Scene);
            Assert.AreEqual(8, settings.Speed);
        }
    }
}
