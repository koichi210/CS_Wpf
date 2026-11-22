using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ScreenSaver.Tests
{
    /// <summary>ScreenSaverArgs(起動引数の解析)のテスト</summary>
    [TestClass]
    public class ArgsTests
    {
        private static ScreenSaverArgs Parse(params String[] args)
        {
            return ScreenSaverArgs.Parse(args);
        }

        [TestMethod]
        public void 引数なしは設定画面()
        {
            Assert.AreEqual(SaverMode.Settings, Parse().Mode);
            Assert.AreEqual(SaverMode.Settings, ScreenSaverArgs.Parse(null).Mode);
            Assert.AreEqual(SaverMode.Settings, Parse("").Mode);
            Assert.AreEqual(IntPtr.Zero, Parse().WindowHandle);
        }

        [TestMethod]
        public void スラッシュsは全画面()
        {
            Assert.AreEqual(SaverMode.Show, Parse("/s").Mode);
            Assert.AreEqual(SaverMode.Show, Parse("/S").Mode);
            Assert.AreEqual(SaverMode.Show, Parse("-s").Mode);
            Assert.AreEqual(SaverMode.Show, Parse(" /s ").Mode);
        }

        [TestMethod]
        public void スラッシュcはコロン付きでもなしでも設定画面()
        {
            ScreenSaverArgs withColon = Parse("/c:1234");
            Assert.AreEqual(SaverMode.Settings, withColon.Mode);
            Assert.AreEqual(new IntPtr(1234), withColon.WindowHandle);

            ScreenSaverArgs separate = Parse("/c", "5678");
            Assert.AreEqual(SaverMode.Settings, separate.Mode);
            Assert.AreEqual(new IntPtr(5678), separate.WindowHandle);

            ScreenSaverArgs bare = Parse("/C");
            Assert.AreEqual(SaverMode.Settings, bare.Mode);
            Assert.AreEqual(IntPtr.Zero, bare.WindowHandle);
        }

        [TestMethod]
        public void スラッシュpは親ウィンドウ付きのプレビュー()
        {
            ScreenSaverArgs separate = Parse("/p", "987654");
            Assert.AreEqual(SaverMode.Preview, separate.Mode);
            Assert.AreEqual(new IntPtr(987654), separate.WindowHandle);

            ScreenSaverArgs withColon = Parse("/P:42");
            Assert.AreEqual(SaverMode.Preview, withColon.Mode);
            Assert.AreEqual(new IntPtr(42), withColon.WindowHandle);

            ScreenSaverArgs joined = Parse("/p42");
            Assert.AreEqual(SaverMode.Preview, joined.Mode);
            Assert.AreEqual(new IntPtr(42), joined.WindowHandle);
        }

        [TestMethod]
        public void 親ウィンドウが無いプレビューは何もしない()
        {
            Assert.AreEqual(SaverMode.None, Parse("/p").Mode);
            Assert.AreEqual(SaverMode.None, Parse("/p", "abc").Mode);
            Assert.AreEqual(SaverMode.None, Parse("/p:0").Mode);
        }

        [TestMethod]
        public void スラッシュaのパスワード設定は何もしない()
        {
            Assert.AreEqual(SaverMode.None, Parse("/a", "1234").Mode);
        }

        [TestMethod]
        public void 知らない引数は設定画面()
        {
            Assert.AreEqual(SaverMode.Settings, Parse("/x").Mode);
            Assert.AreEqual(SaverMode.Settings, Parse("hello").Mode);
            Assert.AreEqual(SaverMode.Settings, Parse("/").Mode);
        }

        [TestMethod]
        public void ウィンドウハンドルの読み取り()
        {
            Assert.AreEqual(IntPtr.Zero, ScreenSaverArgs.ParseHandle(null));
            Assert.AreEqual(IntPtr.Zero, ScreenSaverArgs.ParseHandle("xyz"));
            Assert.AreEqual(new IntPtr(1312), ScreenSaverArgs.ParseHandle("1312"));
            // 符号なしの大きい値(64bit の上位ビットが立っている)も受ける
            Assert.AreEqual(new IntPtr(-1), ScreenSaverArgs.ParseHandle("18446744073709551615"));
        }
    }
}
