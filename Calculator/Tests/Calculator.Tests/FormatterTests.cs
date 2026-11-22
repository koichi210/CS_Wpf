using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Calculator.Tests
{
    /// <summary>NumberFormatter(表示用の整形・貼り付けの読み取り)のテスト</summary>
    [TestClass]
    public class FormatterTests
    {
        [TestMethod]
        public void Format_桁区切り()
        {
            Assert.AreEqual("0", NumberFormatter.Format(0m));
            Assert.AreEqual("999", NumberFormatter.Format(999m));
            Assert.AreEqual("1,000", NumberFormatter.Format(1000m));
            Assert.AreEqual("-1,234,567.89", NumberFormatter.Format(-1234567.89m));
        }

        [TestMethod]
        public void Format_桁区切りなし()
        {
            Assert.AreEqual("-1234567.89", NumberFormatter.Format(-1234567.89m, false));
        }

        [TestMethod]
        public void Format_末尾の0は消す()
        {
            Assert.AreEqual("1.5", NumberFormatter.Format(1.500m));
            Assert.AreEqual("2", NumberFormatter.Format(2.000m));
        }

        [TestMethod]
        public void Format_有効16桁に丸める()
        {
            Assert.AreEqual("3.141592653589793", NumberFormatter.Format(3.14159265358979323846m));
            Assert.AreEqual("0.0001234567890123457", NumberFormatter.Format(0.00012345678901234567m));
        }

        [TestMethod]
        public void Format_大きい数と小さい数は指数表示()
        {
            Assert.AreEqual("9,999,999,999,999,999", NumberFormatter.Format(9999999999999999m));
            Assert.AreEqual("1e+16", NumberFormatter.Format(10000000000000000m));
            Assert.AreEqual("1.5e+20", NumberFormatter.Format(150000000000000000000m));
            Assert.AreEqual("-1.5e+20", NumberFormatter.Format(-150000000000000000000m));
            Assert.AreEqual("1e-20", NumberFormatter.Format(0.00000000000000000001m));
        }

        [TestMethod]
        public void Format_丸めで桁が繰り上がると指数表示になる()
        {
            Assert.AreEqual("1e+16", NumberFormatter.Format(9999999999999999.9m));
        }

        [TestMethod]
        public void FormatEntry_入力途中の形を残す()
        {
            Assert.AreEqual("1,234.", NumberFormatter.FormatEntry("1234."));
            Assert.AreEqual("-1,234.500", NumberFormatter.FormatEntry("-1234.500"));
            Assert.AreEqual("0.", NumberFormatter.FormatEntry("0."));
        }

        [TestMethod]
        public void GetExponent_桁の位置()
        {
            Assert.AreEqual(0, NumberFormatter.GetExponent(5m));
            Assert.AreEqual(3, NumberFormatter.GetExponent(1234m));
            Assert.AreEqual(-1, NumberFormatter.GetExponent(0.5m));
            Assert.AreEqual(-3, NumberFormatter.GetExponent(0.00999m));
        }

        [TestMethod]
        public void TryParseLoose_いろいろな書き方()
        {
            decimal value;
            Assert.IsTrue(NumberFormatter.TryParseLoose("1,234", out value));
            Assert.AreEqual(1234m, value);
            Assert.IsTrue(NumberFormatter.TryParseLoose("１，２３４．５", out value));
            Assert.AreEqual(1234.5m, value);
            Assert.IsTrue(NumberFormatter.TryParseLoose("1e3", out value));
            Assert.AreEqual(1000m, value);
            Assert.IsTrue(NumberFormatter.TryParseLoose("-0.5", out value));
            Assert.AreEqual(-0.5m, value);
        }

        [TestMethod]
        public void TryParseLoose_読めないもの()
        {
            decimal value;
            Assert.IsFalse(NumberFormatter.TryParseLoose("12a", out value));
            Assert.IsFalse(NumberFormatter.TryParseLoose("   ", out value));
            Assert.IsFalse(NumberFormatter.TryParseLoose("1e100", out value));
        }
    }
}
