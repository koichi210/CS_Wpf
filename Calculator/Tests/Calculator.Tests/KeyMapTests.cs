using System.Windows.Input;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Calculator.Tests
{
    /// <summary>KeyMap(キーボード操作とコマンドの対応)のテスト</summary>
    [TestClass]
    public class KeyMapTests
    {
        [TestMethod]
        public void FromChar_数字と記号()
        {
            Assert.AreEqual(CalcCommand.Digit0, KeyMap.FromChar('0'));
            Assert.AreEqual(CalcCommand.Digit9, KeyMap.FromChar('9'));
            Assert.AreEqual(CalcCommand.DecimalPoint, KeyMap.FromChar('.'));
            Assert.AreEqual(CalcCommand.Add, KeyMap.FromChar('+'));
            Assert.AreEqual(CalcCommand.Subtract, KeyMap.FromChar('-'));
            Assert.AreEqual(CalcCommand.Multiply, KeyMap.FromChar('*'));
            Assert.AreEqual(CalcCommand.Divide, KeyMap.FromChar('/'));
            Assert.AreEqual(CalcCommand.Equals, KeyMap.FromChar('='));
            Assert.AreEqual(CalcCommand.Percent, KeyMap.FromChar('%'));
        }

        [TestMethod]
        public void FromChar_関数のショートカット()
        {
            Assert.AreEqual(CalcCommand.SquareRoot, KeyMap.FromChar('@'));
            Assert.AreEqual(CalcCommand.Square, KeyMap.FromChar('q'));
            Assert.AreEqual(CalcCommand.Reciprocal, KeyMap.FromChar('R'));
        }

        [TestMethod]
        public void FromChar_関係ない文字と制御文字はnull()
        {
            Assert.IsNull(KeyMap.FromChar('a'));
            Assert.IsNull(KeyMap.FromChar('\r'));
            Assert.IsNull(KeyMap.FromChar('\b'));
            Assert.IsNull(KeyMap.FromChar('\u0003'));
        }

        [TestMethod]
        public void FromKey_特別なキー()
        {
            Assert.AreEqual(CalcCommand.Equals, KeyMap.FromKey(Key.Enter, ModifierKeys.None));
            Assert.AreEqual(CalcCommand.Clear, KeyMap.FromKey(Key.Escape, ModifierKeys.None));
            Assert.AreEqual(CalcCommand.ClearEntry, KeyMap.FromKey(Key.Delete, ModifierKeys.None));
            Assert.AreEqual(CalcCommand.Backspace, KeyMap.FromKey(Key.Back, ModifierKeys.None));
            Assert.AreEqual(CalcCommand.Negate, KeyMap.FromKey(Key.F9, ModifierKeys.None));
        }

        [TestMethod]
        public void FromKey_Ctrlの組み合わせ()
        {
            Assert.AreEqual(CalcCommand.Copy, KeyMap.FromKey(Key.C, ModifierKeys.Control));
            Assert.AreEqual(CalcCommand.Paste, KeyMap.FromKey(Key.V, ModifierKeys.Control));
            Assert.AreEqual(CalcCommand.Paste, KeyMap.FromKey(Key.Insert, ModifierKeys.Shift));
            Assert.AreEqual(CalcCommand.MemoryClear, KeyMap.FromKey(Key.L, ModifierKeys.Control));
            Assert.AreEqual(CalcCommand.MemoryRecall, KeyMap.FromKey(Key.R, ModifierKeys.Control));
            Assert.AreEqual(CalcCommand.MemoryAdd, KeyMap.FromKey(Key.P, ModifierKeys.Control));
            Assert.AreEqual(CalcCommand.MemorySubtract, KeyMap.FromKey(Key.Q, ModifierKeys.Control));
            Assert.AreEqual(CalcCommand.MemoryStore, KeyMap.FromKey(Key.M, ModifierKeys.Control));
        }

        [TestMethod]
        public void FromKey_文字キーはCtrlなしならnull()
        {
            // 数字や C は文字入力(FromChar)側で受けるので、ここでは扱わない
            Assert.IsNull(KeyMap.FromKey(Key.C, ModifierKeys.None));
            Assert.IsNull(KeyMap.FromKey(Key.D5, ModifierKeys.None));
            Assert.IsNull(KeyMap.FromKey(Key.A, ModifierKeys.Control));
        }
    }
}
