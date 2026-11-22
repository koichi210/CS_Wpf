using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows.Input;

namespace Calculator
{
    /// <summary>
    /// 電卓のボタン・キーに対応する操作。
    /// Copy/Paste はクリップボードを使うので画面側(MainWindow)で処理し、それ以外は CalculatorEngine.Execute に渡す。
    /// </summary>
    internal enum CalcCommand
    {
        Digit0,
        Digit1,
        Digit2,
        Digit3,
        Digit4,
        Digit5,
        Digit6,
        Digit7,
        Digit8,
        Digit9,
        DecimalPoint,
        Add,
        Subtract,
        Multiply,
        Divide,
        Equals,
        Percent,
        Negate,
        SquareRoot,
        Square,
        Reciprocal,
        ClearEntry,
        Clear,
        Backspace,
        MemoryClear,
        MemoryRecall,
        MemoryAdd,
        MemorySubtract,
        MemoryStore,
        Copy,
        Paste,
    }

    /// <summary>計算履歴の1件(「12 + 3 =」と、その答え)</summary>
    internal sealed class HistoryEntry
    {
        public HistoryEntry(String expression, decimal result)
        {
            Expression = expression;
            Result = result;
        }

        public String Expression { get; private set; }
        public decimal Result { get; private set; }

        // 履歴一覧に出す答え(桁区切り付き)
        public String ResultText
        {
            get { return NumberFormatter.Format(Result); }
        }
    }

    /// <summary>
    /// Windows 標準電卓の「標準」モードと同じ考え方で動く計算エンジン(画面には依存しない)。
    /// ・優先順位は付けず、押した順に計算する(2 + 3 × 4 = 20)
    /// ・= を続けて押すと直前の演算を繰り返す(2 + 3 = = → 8)
    /// ・% は + − のときは「左の値の○%」、× ÷ のときは「÷100」、演算子が無いときは 0
    /// ・数値はすべて decimal で持つので 0.1 + 0.2 がちゃんと 0.3 になる
    /// </summary>
    internal sealed class CalculatorEngine
    {
        // 入力できる桁数(Windows 標準電卓と同じ16桁)
        public const int MaxDigits = 16;

        public const String DivideByZeroMessage = "0 で割ることはできません";
        public const String UndefinedMessage = "結果が定義されていません";
        public const String InvalidInputMessage = "無効な入力です";
        public const String OverflowMessage = "オーバーフローしました";

        private enum Operator
        {
            None,
            Add,
            Subtract,
            Multiply,
            Divide,
        }

        // 今表示している値(入力中なら _entry を数値にしたもの)
        private decimal _value;
        // 入力中の文字列("12.50" など)。入力中でなければ null
        private String _entry;
        // 演算子の左側の値
        private decimal _accumulator;
        private Operator _pendingOperator = Operator.None;
        // 演算子を押したあとに、新しい値(数字入力・√・MR など)が入ったか。
        // 入っていないまま演算子を押し直したら、計算せずに演算子だけ差し替える
        private Boolean _hasNewOperand;
        // = の連打用に覚えておく、直前の演算と右側の値
        private Operator _lastOperator = Operator.None;
        private decimal _lastOperand;
        // 今の値を作った式(「√(9)」など)。数値をそのまま出すときは null
        private String _operandExpression;
        // 上段に出す式
        private String _expression = "";
        // エラー表示中のメッセージ(エラーでなければ null)
        private String _error;
        private decimal _memory;
        private Boolean _hasMemory;
        // 新しいものが先頭
        private readonly List<HistoryEntry> _history = new List<HistoryEntry>();

        /// <summary>下段の大きな表示(桁区切り付き)。エラー中はエラーメッセージ</summary>
        public String DisplayText
        {
            get
            {
                if (_error != null)
                {
                    return _error;
                }
                return (_entry != null) ? NumberFormatter.FormatEntry(_entry) : NumberFormatter.Format(_value);
            }
        }

        /// <summary>上段の式表示(「12 + 3 =」など)</summary>
        public String ExpressionText
        {
            get { return _expression; }
        }

        public decimal CurrentValue
        {
            get { return _value; }
        }

        public Boolean IsError
        {
            get { return _error != null; }
        }

        public Boolean HasMemory
        {
            get { return _hasMemory; }
        }

        public decimal MemoryValue
        {
            get { return _memory; }
        }

        /// <summary>計算履歴(新しいものが先頭)</summary>
        public IReadOnlyList<HistoryEntry> History
        {
            get { return _history; }
        }

        /// <summary>
        /// コマンドを実行する。Copy/Paste はここでは何もしない(画面側で GetCopyText/TryPaste を呼ぶ)。
        /// </summary>
        public void Execute(CalcCommand command)
        {
            switch (command)
            {
                case CalcCommand.Digit0:
                case CalcCommand.Digit1:
                case CalcCommand.Digit2:
                case CalcCommand.Digit3:
                case CalcCommand.Digit4:
                case CalcCommand.Digit5:
                case CalcCommand.Digit6:
                case CalcCommand.Digit7:
                case CalcCommand.Digit8:
                case CalcCommand.Digit9:
                    InputDigit(command - CalcCommand.Digit0);
                    break;
                case CalcCommand.DecimalPoint:
                    InputDecimalPoint();
                    break;
                case CalcCommand.Add:
                    InputOperator(Operator.Add);
                    break;
                case CalcCommand.Subtract:
                    InputOperator(Operator.Subtract);
                    break;
                case CalcCommand.Multiply:
                    InputOperator(Operator.Multiply);
                    break;
                case CalcCommand.Divide:
                    InputOperator(Operator.Divide);
                    break;
                case CalcCommand.Equals:
                    InputEquals();
                    break;
                case CalcCommand.Percent:
                    InputPercent();
                    break;
                case CalcCommand.Negate:
                    InputNegate();
                    break;
                case CalcCommand.SquareRoot:
                    InputSquareRoot();
                    break;
                case CalcCommand.Square:
                    InputSquare();
                    break;
                case CalcCommand.Reciprocal:
                    InputReciprocal();
                    break;
                case CalcCommand.ClearEntry:
                    ClearEntry();
                    break;
                case CalcCommand.Clear:
                    ClearAll();
                    break;
                case CalcCommand.Backspace:
                    Backspace();
                    break;
                case CalcCommand.MemoryClear:
                    _memory = 0m;
                    _hasMemory = false;
                    break;
                case CalcCommand.MemoryRecall:
                    MemoryRecall();
                    break;
                case CalcCommand.MemoryAdd:
                    MemoryAddOrSubtract(true);
                    break;
                case CalcCommand.MemorySubtract:
                    MemoryAddOrSubtract(false);
                    break;
                case CalcCommand.MemoryStore:
                    MemoryStore();
                    break;
            }
        }

        /// <summary>そのコマンドが今押せるか(エラー中は数字・C・CE・⌫ と MC だけ押せる。MR は記憶が無いと押せない)</summary>
        public Boolean CanExecute(CalcCommand command)
        {
            if (command == CalcCommand.MemoryRecall && !_hasMemory)
            {
                return false;
            }
            if (command == CalcCommand.MemoryClear)
            {
                return _hasMemory;
            }
            if (_error == null)
            {
                return true;
            }
            return (command >= CalcCommand.Digit0 && command <= CalcCommand.Digit9) ||
                   command == CalcCommand.ClearEntry || command == CalcCommand.Clear || command == CalcCommand.Backspace ||
                   command == CalcCommand.Paste;
        }

        /// <summary>Ctrl+C でコピーする文字列(桁区切りなし)。エラー中は null</summary>
        public String GetCopyText()
        {
            if (_error != null)
            {
                return null;
            }
            return (_entry != null) ? _entry.TrimEnd('.') : NumberFormatter.Format(_value, false);
        }

        /// <summary>
        /// 貼り付けた文字列を数値として取り込む。桁区切りのカンマ・空白・全角数字は受け付ける。
        /// 数値として読めなければ何もせず false
        /// </summary>
        public Boolean TryPaste(String text)
        {
            decimal parsed;
            if (!NumberFormatter.TryParseLoose(text, out parsed))
            {
                return false;
            }
            if (_error != null)
            {
                ClearAll();
            }
            SetOperandValue(parsed, null);
            return true;
        }

        /// <summary>履歴の答えを、今の値として呼び戻す</summary>
        public void RecallHistory(int index)
        {
            if (index < 0 || index >= _history.Count)
            {
                return;
            }
            if (_error != null)
            {
                ClearAll();
            }
            SetOperandValue(_history[index].Result, null);
        }

        public void ClearHistory()
        {
            _history.Clear();
        }

        private void InputDigit(int digit)
        {
            if (_error != null)
            {
                ClearAll();
            }
            BeginEntryIfNeeded();
            if (CountEntryDigits(_entry) >= MaxDigits)
            {
                return;
            }

            String d = digit.ToString(CultureInfo.InvariantCulture);
            if (_entry == "0")
            {
                _entry = d;
            }
            else if (_entry == "-0")
            {
                _entry = "-" + d;
            }
            else
            {
                _entry += d;
            }
            _value = ParseEntry(_entry);
        }

        private void InputDecimalPoint()
        {
            if (_error != null)
            {
                ClearAll();
            }
            BeginEntryIfNeeded();
            if (_entry.Contains("."))
            {
                return;
            }
            _entry += ".";
        }

        // 数字の入力を始める。= のあとなら上段の式も消す(Windows 標準電卓と同じ)
        private void BeginEntryIfNeeded()
        {
            if (_entry != null)
            {
                return;
            }
            _entry = "0";
            _value = 0m;
            _operandExpression = null;
            _hasNewOperand = true;
            _expression = Prefix();
        }

        private void InputOperator(Operator op)
        {
            if (_error != null)
            {
                return;
            }

            if (_pendingOperator != Operator.None && _hasNewOperand)
            {
                // 2 + 3 + のように続けたときは、ここまでを先に計算する
                decimal result;
                if (!TryCalculate(_accumulator, _pendingOperator, _value, out result))
                {
                    return;
                }
                _accumulator = result;
            }
            else if (_pendingOperator == Operator.None)
            {
                _accumulator = _value;
            }
            // 演算子を押し直しただけ(2 + ×)なら、演算子の差し替えだけ

            _pendingOperator = op;
            _value = _accumulator;
            _entry = null;
            _operandExpression = null;
            _hasNewOperand = false;
            _expression = Prefix();
        }

        private void InputEquals()
        {
            if (_error != null)
            {
                return;
            }

            decimal left;
            decimal right;
            Operator op;
            String leftText;
            String rightText;
            if (_pendingOperator != Operator.None)
            {
                // 5 + = のように右側を入れなかったときは、表示中の値(5)を右側に使う
                left = _accumulator;
                right = _value;
                op = _pendingOperator;
                leftText = NumberFormatter.Format(left);
                rightText = OperandText();
            }
            else if (_lastOperator != Operator.None)
            {
                // = の連打。表示中の値に直前の演算をもう一度かける
                left = _value;
                right = _lastOperand;
                op = _lastOperator;
                leftText = OperandText();
                rightText = NumberFormatter.Format(right);
            }
            else
            {
                _expression = OperandText() + " =";
                _entry = null;
                _operandExpression = null;
                _hasNewOperand = false;
                return;
            }

            String expression = leftText + " " + Symbol(op) + " " + rightText + " =";
            _expression = expression;
            decimal result;
            if (!TryCalculate(left, op, right, out result))
            {
                return;
            }

            _lastOperator = op;
            _lastOperand = right;
            _pendingOperator = Operator.None;
            _accumulator = result;
            _value = result;
            _entry = null;
            _operandExpression = null;
            _hasNewOperand = false;
            _history.Insert(0, new HistoryEntry(expression, result));
        }

        private void InputPercent()
        {
            if (_error != null)
            {
                return;
            }

            decimal result;
            try
            {
                if (_pendingOperator == Operator.Add || _pendingOperator == Operator.Subtract)
                {
                    // 50 + 10 % → 50 の 10% = 5
                    result = _accumulator * _value / 100m;
                }
                else if (_pendingOperator == Operator.Multiply || _pendingOperator == Operator.Divide)
                {
                    // 50 × 10 % → 0.1
                    result = _value / 100m;
                }
                else
                {
                    // 演算子が無いときは 0(Windows 標準電卓と同じ)
                    result = 0m;
                }
            }
            catch (OverflowException)
            {
                SetError(OverflowMessage);
                return;
            }
            SetOperandValue(result, NumberFormatter.Format(result));
        }

        private void InputNegate()
        {
            if (_error != null)
            {
                return;
            }

            if (_entry != null)
            {
                // 入力途中なら符号だけ反転して、そのまま入力を続けられるようにする(「0」は -0 にしない)
                if (_entry == "0")
                {
                    return;
                }
                _entry = _entry.StartsWith("-") ? _entry.Substring(1) : "-" + _entry;
                _value = ParseEntry(_entry);
                _hasNewOperand = true;
                return;
            }
            SetOperandValue(Normalize(0m - _value), "negate(" + OperandText() + ")");
        }

        private void InputSquareRoot()
        {
            if (_error != null)
            {
                return;
            }
            if (_value < 0m)
            {
                SetError(InvalidInputMessage, Prefix() + "√(" + OperandText() + ")");
                return;
            }
            SetOperandValue(Sqrt(_value), "√(" + OperandText() + ")");
        }

        private void InputSquare()
        {
            if (_error != null)
            {
                return;
            }
            String text = "sqr(" + OperandText() + ")";
            decimal result;
            try
            {
                result = _value * _value;
            }
            catch (OverflowException)
            {
                SetError(OverflowMessage, Prefix() + text);
                return;
            }
            SetOperandValue(result, text);
        }

        private void InputReciprocal()
        {
            if (_error != null)
            {
                return;
            }
            String text = "1/(" + OperandText() + ")";
            if (_value == 0m)
            {
                SetError(DivideByZeroMessage, Prefix() + text);
                return;
            }
            SetOperandValue(1m / _value, text);
        }

        private void ClearEntry()
        {
            if (_error != null)
            {
                ClearAll();
                return;
            }
            _entry = "0";
            _value = 0m;
            _operandExpression = null;
            _hasNewOperand = true;
            _expression = Prefix();
        }

        private void ClearAll()
        {
            _value = 0m;
            _entry = null;
            _accumulator = 0m;
            _pendingOperator = Operator.None;
            _hasNewOperand = false;
            _lastOperator = Operator.None;
            _lastOperand = 0m;
            _operandExpression = null;
            _expression = "";
            _error = null;
        }

        private void Backspace()
        {
            if (_error != null)
            {
                ClearAll();
                return;
            }
            if (_entry == null)
            {
                // 計算結果は消さない。= のあとなら上段の式だけ消す(Windows 標準電卓と同じ)
                if (_pendingOperator == Operator.None)
                {
                    _expression = "";
                }
                return;
            }

            _entry = _entry.Substring(0, _entry.Length - 1);
            if (_entry.Length == 0 || _entry == "-")
            {
                _entry = "0";
            }
            _value = ParseEntry(_entry);
        }

        private void MemoryRecall()
        {
            if (_error != null || !_hasMemory)
            {
                return;
            }
            SetOperandValue(_memory, null);
        }

        private void MemoryAddOrSubtract(Boolean isAdd)
        {
            if (_error != null)
            {
                return;
            }
            try
            {
                _memory = isAdd ? _memory + _value : _memory - _value;
            }
            catch (OverflowException)
            {
                SetError(OverflowMessage);
                return;
            }
            _hasMemory = true;
            // 次に数字を押したら新しい数の入力になる
            _entry = null;
        }

        private void MemoryStore()
        {
            if (_error != null)
            {
                return;
            }
            _memory = _value;
            _hasMemory = true;
            _entry = null;
        }

        // √・MR・履歴などで作った値を、今の値(演算子の右側)にする
        private void SetOperandValue(decimal value, String expressionText)
        {
            _value = value;
            _entry = null;
            _operandExpression = expressionText;
            _hasNewOperand = true;
            _expression = Prefix() + (expressionText ?? "");
        }

        private Boolean TryCalculate(decimal left, Operator op, decimal right, out decimal result)
        {
            result = 0m;
            try
            {
                switch (op)
                {
                    case Operator.Add:
                        result = left + right;
                        break;
                    case Operator.Subtract:
                        result = left - right;
                        break;
                    case Operator.Multiply:
                        result = left * right;
                        break;
                    case Operator.Divide:
                        if (right == 0m)
                        {
                            SetError(left == 0m ? UndefinedMessage : DivideByZeroMessage);
                            return false;
                        }
                        result = left / right;
                        break;
                }
            }
            catch (OverflowException)
            {
                SetError(OverflowMessage);
                return false;
            }
            result = Normalize(result);
            return true;
        }

        private void SetError(String message, String expression = null)
        {
            _error = message;
            _entry = null;
            if (expression != null)
            {
                _expression = expression;
            }
        }

        // 演算子が残っているときの上段の式(「12 + 」)
        private String Prefix()
        {
            if (_pendingOperator == Operator.None)
            {
                return "";
            }
            return NumberFormatter.Format(_accumulator) + " " + Symbol(_pendingOperator) + " ";
        }

        private String OperandText()
        {
            return _operandExpression ?? NumberFormatter.Format(_value);
        }

        private static String Symbol(Operator op)
        {
            switch (op)
            {
                case Operator.Add:
                    return "+";
                case Operator.Subtract:
                    return "−";
                case Operator.Multiply:
                    return "×";
                case Operator.Divide:
                    return "÷";
                default:
                    return "";
            }
        }

        // 入力中の文字列の桁数(「0.」の先頭の 0 と符号・小数点は数えない)
        internal static int CountEntryDigits(String entry)
        {
            String body = entry.TrimStart('-');
            if (body.StartsWith("0"))
            {
                body = body.Substring(1);
            }
            int count = 0;
            foreach (char c in body)
            {
                if (c >= '0' && c <= '9')
                {
                    count++;
                }
            }
            return count;
        }

        private static decimal ParseEntry(String entry)
        {
            String text = entry.TrimEnd('.');
            if (text.Length == 0 || text == "-")
            {
                return 0m;
            }
            return Normalize(decimal.Parse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture));
        }

        // -0 を 0 にそろえる
        private static decimal Normalize(decimal value)
        {
            return (value == 0m) ? 0m : value;
        }

        /// <summary>decimal の平方根(double で当たりを付けてからニュートン法で decimal の精度まで詰める)</summary>
        internal static decimal Sqrt(decimal value)
        {
            if (value < 0m)
            {
                throw new ArgumentOutOfRangeException("value");
            }
            if (value == 0m)
            {
                return 0m;
            }
            decimal x = (decimal)Math.Sqrt((double)value);
            if (x == 0m)
            {
                x = value;
            }
            for (int i = 0; i < 20; i++)
            {
                decimal next = (x + value / x) / 2m;
                if (next == x)
                {
                    break;
                }
                x = next;
            }
            return x;
        }
    }

    /// <summary>数値の表示用の整形(16桁に丸めて桁区切りを付ける)</summary>
    internal static class NumberFormatter
    {
        // 表示する有効桁数(Windows 標準電卓と同じ16桁)
        public const int SignificantDigits = 16;

        public static String Format(decimal value, Boolean grouping = true)
        {
            if (value == 0m)
            {
                return "0";
            }
            Boolean isNegative = value < 0m;
            decimal abs = Math.Abs(value);
            int exponent = GetExponent(abs);
            String body;

            if (exponent >= SignificantDigits || exponent <= -SignificantDigits - 1)
            {
                body = FormatScientific(abs, exponent);
            }
            else
            {
                int decimals = Math.Min(28, SignificantDigits - 1 - exponent);
                decimal rounded = Math.Round(abs, decimals, MidpointRounding.AwayFromZero);
                if (rounded >= Pow10(SignificantDigits))
                {
                    body = FormatScientific(abs, exponent);
                }
                else if (rounded == 0m)
                {
                    return "0";
                }
                else
                {
                    body = TrimZeros(rounded.ToString(CultureInfo.InvariantCulture));
                    if (grouping)
                    {
                        body = GroupIntegerPart(body);
                    }
                }
            }
            return isNegative ? "-" + body : body;
        }

        /// <summary>入力途中の文字列に桁区切りを付ける(末尾の「.」や「0」はそのまま残す)</summary>
        public static String FormatEntry(String entry)
        {
            Boolean isNegative = entry.StartsWith("-");
            String body = isNegative ? entry.Substring(1) : entry;
            body = GroupIntegerPart(body);
            return isNegative ? "-" + body : body;
        }

        /// <summary>
        /// 貼り付け用のゆるい数値の読み取り。桁区切り(,)・空白・全角数字・全角記号・「−」を受け付ける。
        /// </summary>
        public static Boolean TryParseLoose(String text, out decimal value)
        {
            value = 0m;
            if (text == null)
            {
                return false;
            }
            StringBuilder builder = new StringBuilder();
            foreach (char raw in text.Trim())
            {
                char c = raw;
                if (c >= '０' && c <= '９')
                {
                    c = (char)('0' + (c - '０'));
                }
                else if (c == '．')
                {
                    c = '.';
                }
                else if (c == '−' || c == '－')
                {
                    c = '-';
                }
                else if (c == '＋')
                {
                    c = '+';
                }

                if (c == ',' || c == '，' || c == ' ' || c == ' ' || c == '　' || c == '\t' || c == '\r' || c == '\n')
                {
                    continue;
                }
                builder.Append(c);
            }
            if (builder.Length == 0)
            {
                return false;
            }
            // 桁が大きすぎて decimal に入らないときも TryParse が false を返す
            return decimal.TryParse(builder.ToString(),
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
                CultureInfo.InvariantCulture, out value);
        }

        // 10の何乗の桁か(1234 → 3、0.05 → -2)。value は正の数
        internal static int GetExponent(decimal value)
        {
            if (value >= 1m)
            {
                return decimal.Truncate(value).ToString(CultureInfo.InvariantCulture).Length - 1;
            }
            int exponent = 0;
            decimal t = value;
            while (t < 1m)
            {
                t *= 10m;
                exponent--;
            }
            return exponent;
        }

        private static String FormatScientific(decimal abs, int exponent)
        {
            decimal mantissa = (exponent >= 0) ? abs / Pow10(exponent) : abs * Pow10(-exponent);
            mantissa = Math.Round(mantissa, SignificantDigits - 1, MidpointRounding.AwayFromZero);
            if (mantissa >= 10m)
            {
                mantissa /= 10m;
                exponent++;
            }
            String text = TrimZeros(mantissa.ToString(CultureInfo.InvariantCulture));
            return text + "e" + (exponent >= 0 ? "+" : "-") + Math.Abs(exponent).ToString(CultureInfo.InvariantCulture);
        }

        private static decimal Pow10(int n)
        {
            decimal result = 1m;
            for (int i = 0; i < n; i++)
            {
                result *= 10m;
            }
            return result;
        }

        private static String TrimZeros(String text)
        {
            if (!text.Contains("."))
            {
                return text;
            }
            return text.TrimEnd('0').TrimEnd('.');
        }

        private static String GroupIntegerPart(String body)
        {
            int dot = body.IndexOf('.');
            String integerPart = (dot < 0) ? body : body.Substring(0, dot);
            String rest = (dot < 0) ? "" : body.Substring(dot);
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < integerPart.Length; i++)
            {
                if (i > 0 && (integerPart.Length - i) % 3 == 0)
                {
                    builder.Append(',');
                }
                builder.Append(integerPart[i]);
            }
            return builder.ToString() + rest;
        }
    }

    /// <summary>キーボード操作とコマンドの対応(Windows 標準電卓のショートカットに合わせてある)</summary>
    internal static class KeyMap
    {
        /// <summary>文字入力(テンキー・記号キー)からコマンドへ。対応しない文字は null</summary>
        public static CalcCommand? FromChar(char c)
        {
            if (c >= '0' && c <= '9')
            {
                return CalcCommand.Digit0 + (c - '0');
            }
            switch (c)
            {
                case '.':
                    return CalcCommand.DecimalPoint;
                case '+':
                    return CalcCommand.Add;
                case '-':
                    return CalcCommand.Subtract;
                case '*':
                case '×':
                    return CalcCommand.Multiply;
                case '/':
                case '÷':
                    return CalcCommand.Divide;
                case '=':
                    return CalcCommand.Equals;
                case '%':
                    return CalcCommand.Percent;
                case '@':
                    return CalcCommand.SquareRoot;
                case 'q':
                case 'Q':
                    return CalcCommand.Square;
                case 'r':
                case 'R':
                    return CalcCommand.Reciprocal;
                default:
                    return null;
            }
        }

        /// <summary>
        /// 文字にならないキー(Enter・Esc など)と Ctrl の組み合わせからコマンドへ。対応しないキーは null。
        /// Ctrl を押しているときの文字入力は FromChar に来ないので、Ctrl+英字はここで受ける
        /// </summary>
        public static CalcCommand? FromKey(Key key, ModifierKeys modifiers)
        {
            Boolean ctrl = (modifiers & ModifierKeys.Control) != 0;
            if (ctrl)
            {
                switch (key)
                {
                    case Key.C:
                        return CalcCommand.Copy;
                    case Key.V:
                        return CalcCommand.Paste;
                    case Key.L:
                        return CalcCommand.MemoryClear;
                    case Key.R:
                        return CalcCommand.MemoryRecall;
                    case Key.P:
                        return CalcCommand.MemoryAdd;
                    case Key.Q:
                        return CalcCommand.MemorySubtract;
                    case Key.M:
                        return CalcCommand.MemoryStore;
                    case Key.Insert:
                        return CalcCommand.Copy;
                    default:
                        return null;
                }
            }
            if (key == Key.Insert && (modifiers & ModifierKeys.Shift) != 0)
            {
                return CalcCommand.Paste;
            }
            switch (key)
            {
                case Key.Enter:
                    return CalcCommand.Equals;
                case Key.Escape:
                    return CalcCommand.Clear;
                case Key.Delete:
                    return CalcCommand.ClearEntry;
                case Key.Back:
                    return CalcCommand.Backspace;
                case Key.F9:
                    return CalcCommand.Negate;
                default:
                    return null;
            }
        }
    }
}
