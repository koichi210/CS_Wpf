using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Calculator.Tests
{
    /// <summary>
    /// CalculatorEngine(計算ロジック)のテスト。期待値は Windows 標準電卓(標準モード)の挙動に合わせてある。
    ///
    /// キー操作は文字列で書く: 数字・. + - * / = % はそのキー、[ ] で囲んだものは特別なボタン
    /// ([C] [CE] [BS] [neg] [sqrt] [sqr] [inv] [MC] [MR] [M+] [M-] [MS])。
    /// </summary>
    [TestClass]
    public class EngineTests
    {
        private static readonly Dictionary<String, CalcCommand> _specialKeys = new Dictionary<String, CalcCommand>
        {
            { "C", CalcCommand.Clear },
            { "CE", CalcCommand.ClearEntry },
            { "BS", CalcCommand.Backspace },
            { "neg", CalcCommand.Negate },
            { "sqrt", CalcCommand.SquareRoot },
            { "sqr", CalcCommand.Square },
            { "inv", CalcCommand.Reciprocal },
            { "MC", CalcCommand.MemoryClear },
            { "MR", CalcCommand.MemoryRecall },
            { "M+", CalcCommand.MemoryAdd },
            { "M-", CalcCommand.MemorySubtract },
            { "MS", CalcCommand.MemoryStore },
        };

        private static CalculatorEngine Press(String keys, CalculatorEngine engine = null)
        {
            engine = engine ?? new CalculatorEngine();
            for (int i = 0; i < keys.Length; i++)
            {
                char c = keys[i];
                if (c == ' ')
                {
                    continue;
                }
                if (c == '[')
                {
                    int end = keys.IndexOf(']', i);
                    engine.Execute(_specialKeys[keys.Substring(i + 1, end - i - 1)]);
                    i = end;
                    continue;
                }
                CalcCommand? command = KeyMap.FromChar(c);
                Assert.IsTrue(command.HasValue, "テストのキー指定が不正: " + c);
                engine.Execute(command.Value);
            }
            return engine;
        }

        private static void AssertDisplay(String expected, String keys)
        {
            Assert.AreEqual(expected, Press(keys).DisplayText, "キー操作: " + keys);
        }

        // ---- 基本の入力 ----

        [TestMethod]
        public void 起動直後は0()
        {
            CalculatorEngine engine = new CalculatorEngine();
            Assert.AreEqual("0", engine.DisplayText);
            Assert.AreEqual("", engine.ExpressionText);
        }

        [TestMethod]
        public void 数字入力_先頭の0は置き換わる()
        {
            AssertDisplay("5", "005");
        }

        [TestMethod]
        public void 数字入力_桁区切りが付く()
        {
            AssertDisplay("1,234,567", "1234567");
        }

        [TestMethod]
        public void 数字入力_入力中の小数点と末尾の0は残る()
        {
            AssertDisplay("1,234.", "1234.");
            AssertDisplay("0.50", ".50");
            AssertDisplay("0.", ".");
        }

        [TestMethod]
        public void 数字入力_小数点は1つだけ()
        {
            AssertDisplay("1.23", "1.2.3");
        }

        [TestMethod]
        public void 数字入力_16桁まで()
        {
            AssertDisplay("1,234,567,890,123,456", "12345678901234567");
            AssertDisplay("0.1234567890123456", "0.12345678901234567");
        }

        // ---- 四則演算 ----

        [TestMethod]
        public void 足し算()
        {
            AssertDisplay("5", "2+3=");
        }

        [TestMethod]
        public void 小数の足し算は誤差が出ない()
        {
            AssertDisplay("0.3", ".1+.2=");
            AssertDisplay("0.3", "0.1+0.2=");
        }

        [TestMethod]
        public void 引き算でマイナスになる()
        {
            AssertDisplay("-7", "3-10=");
        }

        [TestMethod]
        public void 掛け算と割り算()
        {
            AssertDisplay("56", "7*8=");
            AssertDisplay("2.5", "10/4=");
        }

        [TestMethod]
        public void 割り切れない割り算は16桁に丸めて表示()
        {
            AssertDisplay("0.3333333333333333", "1/3=");
            AssertDisplay("0.6666666666666667", "2/3=");
        }

        [TestMethod]
        public void 割って掛け戻すと1に戻る()
        {
            AssertDisplay("1", "1/3=*3=");
        }

        [TestMethod]
        public void 演算子の優先順位はなく押した順に計算する()
        {
            AssertDisplay("20", "2+3*4=");
        }

        [TestMethod]
        public void 演算子を続けて押すとそこまでの結果を表示する()
        {
            CalculatorEngine engine = Press("2+3*");
            Assert.AreEqual("5", engine.DisplayText);
            Assert.AreEqual("5 × ", engine.ExpressionText);
        }

        [TestMethod]
        public void 演算子を押し直すと差し替えになる()
        {
            CalculatorEngine engine = Press("6+*");
            Assert.AreEqual("6 × ", engine.ExpressionText);
            Press("2=", engine);
            Assert.AreEqual("12", engine.DisplayText);
        }

        [TestMethod]
        public void 式表示は演算子と右側と等号()
        {
            CalculatorEngine engine = Press("12+3");
            Assert.AreEqual("12 + ", engine.ExpressionText);
            Press("=", engine);
            Assert.AreEqual("12 + 3 =", engine.ExpressionText);
        }

        [TestMethod]
        public void 引き算の記号は全角のマイナス()
        {
            Assert.AreEqual("9 − 4 =", Press("9-4=").ExpressionText);
            Assert.AreEqual("8 ÷ 2 =", Press("8/2=").ExpressionText);
        }

        // ---- = の連打・右側の省略 ----

        [TestMethod]
        public void イコール連打で直前の演算を繰り返す()
        {
            AssertDisplay("8", "2+3==");
            AssertDisplay("11", "2+3===");
            AssertDisplay("20", "5*2==");
            AssertDisplay("40", "5*2===");
            AssertDisplay("-4", "10-7==");
            AssertDisplay("-18", "10-7====");
        }

        [TestMethod]
        public void イコール連打の式表示は今の値と直前の演算()
        {
            Assert.AreEqual("5 + 3 =", Press("2+3==").ExpressionText);
        }

        [TestMethod]
        public void イコールのあと数字を入れて再度イコールすると新しい値に直前の演算をかける()
        {
            AssertDisplay("10", "2+3=7=");
        }

        [TestMethod]
        public void 右側を入れずにイコールすると表示中の値を右側に使う()
        {
            AssertDisplay("10", "5+=");
            AssertDisplay("15", "5+==");
            AssertDisplay("25", "5*=");
            AssertDisplay("125", "5*==");
        }

        [TestMethod]
        public void 数字だけでイコールしても値はそのまま()
        {
            CalculatorEngine engine = Press("7=");
            Assert.AreEqual("7", engine.DisplayText);
            Assert.AreEqual("7 =", engine.ExpressionText);
            Assert.AreEqual(0, engine.History.Count);
        }

        [TestMethod]
        public void イコールのあと演算子を押すと結果から続けられる()
        {
            AssertDisplay("50", "2+3=*10=");
        }

        // ---- % ----

        [TestMethod]
        public void パーセント_足し算では左の値の何パーセントになる()
        {
            CalculatorEngine engine = Press("50+10%");
            Assert.AreEqual("5", engine.DisplayText);
            Assert.AreEqual("50 + 5", engine.ExpressionText);
            Press("=", engine);
            Assert.AreEqual("55", engine.DisplayText);
        }

        [TestMethod]
        public void パーセント_引き算では左の値の何パーセントを引く()
        {
            AssertDisplay("1,800", "2000-10%=");
        }

        [TestMethod]
        public void パーセント_掛け算では100で割った値になる()
        {
            AssertDisplay("0.1", "50*10%");
            AssertDisplay("5", "50*10%=");
            AssertDisplay("500", "50/10%=");
        }

        [TestMethod]
        public void パーセント_演算子が無いときは0()
        {
            AssertDisplay("0", "50%");
        }

        // ---- 単項演算 ----

        [TestMethod]
        public void 平方根()
        {
            CalculatorEngine engine = Press("9[sqrt]");
            Assert.AreEqual("3", engine.DisplayText);
            Assert.AreEqual("√(9)", engine.ExpressionText);
        }

        [TestMethod]
        public void 平方根_割り切れないものは16桁()
        {
            AssertDisplay("1.414213562373095", "2[sqrt]");
            AssertDisplay("0.3", "0.09[sqrt]");
        }

        [TestMethod]
        public void 平方根_負の数は無効な入力()
        {
            CalculatorEngine engine = Press("4[neg][sqrt]");
            Assert.IsTrue(engine.IsError);
            Assert.AreEqual(CalculatorEngine.InvalidInputMessage, engine.DisplayText);
        }

        [TestMethod]
        public void 二乗と逆数()
        {
            AssertDisplay("144", "12[sqr]");
            AssertDisplay("0.25", "4[inv]");
            Assert.AreEqual("sqr(12)", Press("12[sqr]").ExpressionText);
            Assert.AreEqual("1/(4)", Press("4[inv]").ExpressionText);
        }

        [TestMethod]
        public void 単項演算は重ねられて式も入れ子になる()
        {
            CalculatorEngine engine = Press("16[sqrt][sqrt]");
            Assert.AreEqual("2", engine.DisplayText);
            Assert.AreEqual("√(√(16))", engine.ExpressionText);
        }

        [TestMethod]
        public void 単項演算は右側の値にかかる()
        {
            CalculatorEngine engine = Press("10+9[sqrt]");
            Assert.AreEqual("10 + √(9)", engine.ExpressionText);
            Press("=", engine);
            Assert.AreEqual("13", engine.DisplayText);
            Assert.AreEqual("10 + √(9) =", engine.ExpressionText);
        }

        [TestMethod]
        public void 単項演算のあと数字を打つと右側を打ち直せる()
        {
            CalculatorEngine engine = Press("10+9[sqrt]5");
            Assert.AreEqual("10 + ", engine.ExpressionText);
            Press("=", engine);
            Assert.AreEqual("15", engine.DisplayText);
        }

        [TestMethod]
        public void 演算子の直後の単項演算は左の値を右側に使う()
        {
            AssertDisplay("13", "4+[sqr]-7=");
        }

        [TestMethod]
        public void 結果に単項演算をかけて続けられる()
        {
            AssertDisplay("5", "20+5=[sqrt]");
            AssertDisplay("30", "2+3=[sqr]+5=");
        }

        [TestMethod]
        public void 符号反転_入力中はそのまま入力を続けられる()
        {
            AssertDisplay("-12", "1[neg]2");
            AssertDisplay("12", "12[neg][neg]");
            AssertDisplay("-3", "5-8=");
        }

        [TestMethod]
        public void 符号反転_結果にかけると式に出る()
        {
            CalculatorEngine engine = Press("2+3=[neg]");
            Assert.AreEqual("-5", engine.DisplayText);
            Assert.AreEqual("negate(5)", engine.ExpressionText);
        }

        [TestMethod]
        public void 符号反転_0はマイナスにならない()
        {
            AssertDisplay("0", "0[neg]");
            AssertDisplay("0", "[neg]");
        }

        // ---- エラー ----

        [TestMethod]
        public void ゼロ除算はエラー表示()
        {
            CalculatorEngine engine = Press("5/0=");
            Assert.IsTrue(engine.IsError);
            Assert.AreEqual(CalculatorEngine.DivideByZeroMessage, engine.DisplayText);
            Assert.AreEqual("5 ÷ 0 =", engine.ExpressionText);
        }

        [TestMethod]
        public void ゼロ割るゼロは結果が定義されていない()
        {
            Assert.AreEqual(CalculatorEngine.UndefinedMessage, Press("0/0=").DisplayText);
        }

        [TestMethod]
        public void ゼロの逆数はエラー()
        {
            Assert.AreEqual(CalculatorEngine.DivideByZeroMessage, Press("0[inv]").DisplayText);
        }

        [TestMethod]
        public void 演算子の連続でゼロ除算になってもエラー()
        {
            Assert.AreEqual(CalculatorEngine.DivideByZeroMessage, Press("5/0+").DisplayText);
        }

        [TestMethod]
        public void エラー中は演算子を受け付けない()
        {
            CalculatorEngine engine = Press("5/0=");
            Press("+", engine);
            Assert.IsTrue(engine.IsError);
            Assert.IsFalse(engine.CanExecute(CalcCommand.Add));
            Assert.IsFalse(engine.CanExecute(CalcCommand.SquareRoot));
            Assert.IsTrue(engine.CanExecute(CalcCommand.Digit1));
            Assert.IsTrue(engine.CanExecute(CalcCommand.Clear));
        }

        [TestMethod]
        public void エラー中に数字を押すと最初からやり直し()
        {
            CalculatorEngine engine = Press("5/0=");
            Press("7", engine);
            Assert.IsFalse(engine.IsError);
            Assert.AreEqual("7", engine.DisplayText);
            Assert.AreEqual("", engine.ExpressionText);
            Press("+1=", engine);
            Assert.AreEqual("8", engine.DisplayText);
        }

        [TestMethod]
        public void エラー中にCかCEかBSでリセット()
        {
            foreach (String key in new[] { "[C]", "[CE]", "[BS]" })
            {
                CalculatorEngine engine = Press("5/0=" + key);
                Assert.IsFalse(engine.IsError, key);
                Assert.AreEqual("0", engine.DisplayText, key);
            }
        }

        [TestMethod]
        public void 桁あふれはオーバーフロー()
        {
            CalculatorEngine engine = Press("9999999999999999*=*=");
            Assert.AreEqual(CalculatorEngine.OverflowMessage, engine.DisplayText);
            Assert.AreEqual(CalculatorEngine.OverflowMessage, Press("9999999999999999[sqr][sqr]").DisplayText);
        }

        [TestMethod]
        public void 大きな数は指数で表示()
        {
            AssertDisplay("9.999999999999999e+16", "9999999999999999*10=");
            AssertDisplay("1e+20", "10000000000*10000000000=");
        }

        // ---- クリア・BS ----

        [TestMethod]
        public void BSで1文字ずつ消える()
        {
            AssertDisplay("12", "123[BS]");
            AssertDisplay("0", "1[BS]");
            AssertDisplay("0", "1[BS][BS]");
            AssertDisplay("0", "-[BS]");
            AssertDisplay("1", "1.[BS]");
            AssertDisplay("0", "5[neg][BS]");
        }

        [TestMethod]
        public void BSは計算結果を消さないが式表示は消す()
        {
            CalculatorEngine engine = Press("2+3=[BS]");
            Assert.AreEqual("5", engine.DisplayText);
            Assert.AreEqual("", engine.ExpressionText);
        }

        [TestMethod]
        public void CEは入力中の値だけ消して演算は残る()
        {
            CalculatorEngine engine = Press("12+99[CE]");
            Assert.AreEqual("0", engine.DisplayText);
            Assert.AreEqual("12 + ", engine.ExpressionText);
            Press("3=", engine);
            Assert.AreEqual("15", engine.DisplayText);
        }

        [TestMethod]
        public void Cは全部消すがメモリーと履歴は残る()
        {
            CalculatorEngine engine = Press("2+3=[MS]12+3[C]");
            Assert.AreEqual("0", engine.DisplayText);
            Assert.AreEqual("", engine.ExpressionText);
            Assert.IsTrue(engine.HasMemory);
            Assert.AreEqual(1, engine.History.Count);
            Press("4=", engine);
            Assert.AreEqual("4", engine.DisplayText);
        }

        [TestMethod]
        public void Cのあとはイコール連打の記憶も消える()
        {
            AssertDisplay("7", "2+3=[C]7=");
        }

        // ---- メモリー ----

        [TestMethod]
        public void メモリー_足し引きと呼び出し()
        {
            CalculatorEngine engine = Press("10[M+]5[M+]3[M-]");
            Assert.IsTrue(engine.HasMemory);
            Assert.AreEqual(12m, engine.MemoryValue);
            Press("[C][MR]", engine);
            Assert.AreEqual("12", engine.DisplayText);
        }

        [TestMethod]
        public void メモリー_呼び出した値で計算できる()
        {
            AssertDisplay("107", "7[MS][C]100+[MR]=");
        }

        [TestMethod]
        public void メモリー_Mプラスのあと数字は新しい入力になる()
        {
            AssertDisplay("9", "5[M+]9");
        }

        [TestMethod]
        public void メモリー_MCで消える()
        {
            CalculatorEngine engine = Press("5[MS][MC]");
            Assert.IsFalse(engine.HasMemory);
            Assert.IsFalse(engine.CanExecute(CalcCommand.MemoryRecall));
            Assert.IsFalse(engine.CanExecute(CalcCommand.MemoryClear));
            Press("[MR]", engine);
            Assert.AreEqual("5", engine.DisplayText);
        }

        [TestMethod]
        public void メモリー_最初は空でMRとMCは押せない()
        {
            CalculatorEngine engine = new CalculatorEngine();
            Assert.IsFalse(engine.CanExecute(CalcCommand.MemoryRecall));
            Assert.IsFalse(engine.CanExecute(CalcCommand.MemoryClear));
            Assert.IsTrue(engine.CanExecute(CalcCommand.MemoryAdd));
        }

        // ---- 履歴 ----

        [TestMethod]
        public void 履歴_イコールごとに新しい順で残る()
        {
            CalculatorEngine engine = Press("2+3=[C]10*4=");
            Assert.AreEqual(2, engine.History.Count);
            Assert.AreEqual("10 × 4 =", engine.History[0].Expression);
            Assert.AreEqual(40m, engine.History[0].Result);
            Assert.AreEqual("2 + 3 =", engine.History[1].Expression);
            Assert.AreEqual("5", engine.History[1].ResultText);
        }

        [TestMethod]
        public void 履歴_イコール連打も1件ずつ残る()
        {
            Assert.AreEqual(3, Press("1+1===").History.Count);
        }

        [TestMethod]
        public void 履歴_エラーは残らない()
        {
            Assert.AreEqual(0, Press("1/0=").History.Count);
        }

        [TestMethod]
        public void 履歴_呼び戻した値で計算を続けられる()
        {
            CalculatorEngine engine = Press("2+3=[C]100+");
            engine.RecallHistory(0);
            Assert.AreEqual("5", engine.DisplayText);
            Press("=", engine);
            Assert.AreEqual("105", engine.DisplayText);
        }

        [TestMethod]
        public void 履歴_範囲外の番号は無視()
        {
            CalculatorEngine engine = Press("2+3=");
            engine.RecallHistory(5);
            engine.RecallHistory(-1);
            Assert.AreEqual("5", engine.DisplayText);
        }

        [TestMethod]
        public void 履歴_消去できる()
        {
            CalculatorEngine engine = Press("2+3=");
            engine.ClearHistory();
            Assert.AreEqual(0, engine.History.Count);
        }

        [TestMethod]
        public void 履歴_エラー中に呼び戻すとエラーが解除される()
        {
            CalculatorEngine engine = Press("2+3=1/0=");
            engine.RecallHistory(0);
            Assert.IsFalse(engine.IsError);
            Assert.AreEqual("5", engine.DisplayText);
        }

        // ---- コピー・貼り付け ----

        [TestMethod]
        public void コピーは桁区切りなし()
        {
            Assert.AreEqual("1234567.5", Press("1234567.5").GetCopyText());
            Assert.AreEqual("1234567.5", Press("1234567.5=").GetCopyText());
            Assert.AreEqual("12", Press("12.").GetCopyText());
            Assert.AreEqual("0.3333333333333333", Press("1/3=").GetCopyText());
        }

        [TestMethod]
        public void コピーはエラー中はnull()
        {
            Assert.IsNull(Press("1/0=").GetCopyText());
        }

        [TestMethod]
        public void 貼り付け_桁区切りや全角も読める()
        {
            CalculatorEngine engine = new CalculatorEngine();
            Assert.IsTrue(engine.TryPaste(" 1,234.5 \r\n"));
            Assert.AreEqual("1,234.5", engine.DisplayText);
            Assert.IsTrue(engine.TryPaste("１２３"));
            Assert.AreEqual("123", engine.DisplayText);
            Assert.IsTrue(engine.TryPaste("−８"));
            Assert.AreEqual("-8", engine.DisplayText);
        }

        [TestMethod]
        public void 貼り付け_数値でなければ何もしない()
        {
            CalculatorEngine engine = Press("42");
            Assert.IsFalse(engine.TryPaste("abc"));
            Assert.IsFalse(engine.TryPaste(""));
            Assert.IsFalse(engine.TryPaste(null));
            Assert.IsFalse(engine.TryPaste("1.2.3"));
            Assert.AreEqual("42", engine.DisplayText);
        }

        [TestMethod]
        public void 貼り付け_演算の右側として使える()
        {
            CalculatorEngine engine = Press("10*");
            engine.TryPaste("2.5");
            Press("=", engine);
            Assert.AreEqual("25", engine.DisplayText);
        }

        [TestMethod]
        public void 貼り付けた値に続けて数字を打つと新しい入力になる()
        {
            CalculatorEngine engine = new CalculatorEngine();
            engine.TryPaste("99");
            Press("5", engine);
            Assert.AreEqual("5", engine.DisplayText);
        }

        // ---- 内部の部品 ----

        [TestMethod]
        public void 入力桁数の数え方()
        {
            Assert.AreEqual(0, CalculatorEngine.CountEntryDigits("0"));
            Assert.AreEqual(3, CalculatorEngine.CountEntryDigits("0.123"));
            Assert.AreEqual(4, CalculatorEngine.CountEntryDigits("-12.34"));
            Assert.AreEqual(2, CalculatorEngine.CountEntryDigits("-0.05"));
        }

        [TestMethod]
        public void 平方根の精度()
        {
            Assert.AreEqual(3m, CalculatorEngine.Sqrt(9m));
            Assert.AreEqual(0m, CalculatorEngine.Sqrt(0m));
            decimal root2 = CalculatorEngine.Sqrt(2m);
            Assert.IsTrue(Math.Abs(root2 * root2 - 2m) < 0.0000000000000000000001m);
        }
    }
}
