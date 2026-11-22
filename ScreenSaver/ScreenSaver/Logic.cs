using System;
using System.Globalization;
using System.IO;
using StandardTemplate;
using StandardTemplate.Wpf;

namespace ScreenSaver
{
    /// <summary>Windows がスクリーンセーバーを起動するときの動作モード</summary>
    internal enum SaverMode
    {
        // 何もせずに終わる(/a のパスワード設定など、対応しないもの)
        None,
        // 設定画面(/c、引数なし)
        Settings,
        // 全画面で表示(/s)
        Show,
        // 「スクリーンセーバーの設定」画面の小さいプレビュー(/p HWND)
        Preview,
    }

    /// <summary>
    /// スクリーンセーバーの引数の解析。
    /// Windows は「/s」「/c:1234」「/p 1234」のように、コロン付き・スペース区切りのどちらでも渡してくるので両方受ける。
    /// 大文字・小文字(/S)や「-s」も受ける。
    /// </summary>
    internal sealed class ScreenSaverArgs
    {
        private ScreenSaverArgs(SaverMode mode, IntPtr windowHandle)
        {
            Mode = mode;
            WindowHandle = windowHandle;
        }

        public SaverMode Mode { get; private set; }

        /// <summary>/p のときはプレビューを描く親ウィンドウ、/c のときは設定画面の親(無ければ IntPtr.Zero)</summary>
        public IntPtr WindowHandle { get; private set; }

        public static ScreenSaverArgs Parse(String[] args)
        {
            if (args == null || args.Length == 0 || String.IsNullOrWhiteSpace(args[0]))
            {
                // 引数なし(エクスプローラーで .scr をダブルクリック・「設定」ボタン)は設定画面
                return new ScreenSaverArgs(SaverMode.Settings, IntPtr.Zero);
            }

            String first = args[0].Trim();
            if (first.Length < 2 || (first[0] != '/' && first[0] != '-'))
            {
                return new ScreenSaverArgs(SaverMode.Settings, IntPtr.Zero);
            }

            char option = Char.ToLowerInvariant(first[1]);
            // 「/c:1234」「/p1234」ならオプションの直後、「/p 1234」なら次の引数がウィンドウハンドル
            String handleText = first.Substring(2).TrimStart(':', ' ');
            if (handleText.Length == 0 && args.Length > 1)
            {
                handleText = args[1].Trim();
            }
            IntPtr handle = ParseHandle(handleText);

            switch (option)
            {
                case 's':
                    return new ScreenSaverArgs(SaverMode.Show, IntPtr.Zero);
                case 'c':
                    return new ScreenSaverArgs(SaverMode.Settings, handle);
                case 'p':
                case 'l':
                    // 親ウィンドウが分からないプレビューは描く場所が無いので何もしない
                    return new ScreenSaverArgs(handle == IntPtr.Zero ? SaverMode.None : SaverMode.Preview, handle);
                case 'a':
                    // 昔の Windows のパスワード設定。今は使われないので何もしない
                    return new ScreenSaverArgs(SaverMode.None, IntPtr.Zero);
                default:
                    return new ScreenSaverArgs(SaverMode.Settings, IntPtr.Zero);
            }
        }

        // ウィンドウハンドルは10進数で来る(64bit 環境でも符号なしの大きい値で来ることがあるので ulong も試す)
        internal static IntPtr ParseHandle(String text)
        {
            if (String.IsNullOrEmpty(text))
            {
                return IntPtr.Zero;
            }
            long signedValue;
            if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out signedValue))
            {
                return new IntPtr(signedValue);
            }
            ulong unsignedValue;
            if (ulong.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out unsignedValue))
            {
                return new IntPtr(unchecked((long)unsignedValue));
            }
            return IntPtr.Zero;
        }
    }

    /// <summary>絵柄の種類</summary>
    internal enum SceneKind
    {
        // ゆっくり漂う時計＋色が移り変わるグラデーション
        Clock,
        // 星空ワープ
        Starfield,
        // ふわふわ昇っていくシャボン玉
        Bubbles,
    }

    /// <summary>スクリーンセーバーの設定</summary>
    internal sealed class ScreenSaverSettings
    {
        public const int MinSpeed = 1;
        public const int MaxSpeed = 10;
        public const int DefaultSpeed = 5;

        public SceneKind Scene { get; set; } = SceneKind.Clock;

        private int _speed = DefaultSpeed;

        /// <summary>動きの速さ(1〜10。範囲外は丸める)</summary>
        public int Speed
        {
            get { return _speed; }
            set { _speed = Math.Max(MinSpeed, Math.Min(MaxSpeed, value)); }
        }

        public Boolean Use24Hour { get; set; } = true;
        public Boolean ShowSeconds { get; set; } = true;
        public Boolean ShowDate { get; set; } = true;

        /// <summary>星空・バブルにも時計を重ねるか(時計の絵柄では常に表示)</summary>
        public Boolean ShowClockOverlay { get; set; } = true;

        /// <summary>速さ5を1倍として、1なら0.2倍、10なら2倍</summary>
        public double SpeedFactor
        {
            get { return Speed / (double)DefaultSpeed; }
        }

        public ScreenSaverSettings Clone()
        {
            return (ScreenSaverSettings)MemberwiseClone();
        }
    }

    /// <summary>
    /// 設定の保存・読み込み。_Common の WpfSaveRestore(GenericProfile 形式の JSON)を使い、
    /// コントロールではなく ScreenSaverSettings の値を直接登録している(/s では画面を作らずに設定だけ読むため)。
    /// 保存先は %LOCALAPPDATA%\ScreenSaver\ScreenSaver.json(UserDataLocation の仕組みで変更可能)。
    /// </summary>
    internal static class SettingsStore
    {
        public const String AppName = "ScreenSaver";
        public const String FileName = "ScreenSaver.json";

        private const String _attrName = "Common";

        public static String GetDefaultFolder()
        {
            return UserDataLocation.GetUserDataFolder(AppName);
        }

        public static String GetFilePath(String folder)
        {
            return Path.Combine(folder, FileName);
        }

        /// <summary>設定を読む。ファイルが無い・壊れているときは既定値</summary>
        public static ScreenSaverSettings Load(String filePath)
        {
            ScreenSaverSettings settings = new ScreenSaverSettings();
            CreateSaveRestore(settings).LoadOrDefault(filePath);
            return settings;
        }

        public static Boolean Save(String filePath, ScreenSaverSettings settings)
        {
            return CreateSaveRestore(settings).Save(filePath);
        }

        private static WpfSaveRestore CreateSaveRestore(ScreenSaverSettings settings)
        {
            ScreenSaverSettings defaults = new ScreenSaverSettings();
            WpfSaveRestore saveRestore = new WpfSaveRestore();
            saveRestore.RegisterValue(_attrName, "Scene",
                () => settings.Scene.ToString(),
                v => settings.Scene = ParseScene(v, defaults.Scene),
                defaults.Scene.ToString());
            saveRestore.RegisterValue(_attrName, "Speed",
                () => settings.Speed.ToString(CultureInfo.InvariantCulture),
                v => settings.Speed = ParseInt(v, defaults.Speed),
                defaults.Speed.ToString(CultureInfo.InvariantCulture));
            RegisterBoolean(saveRestore, "Use24Hour", () => settings.Use24Hour, v => settings.Use24Hour = v, defaults.Use24Hour);
            RegisterBoolean(saveRestore, "ShowSeconds", () => settings.ShowSeconds, v => settings.ShowSeconds = v, defaults.ShowSeconds);
            RegisterBoolean(saveRestore, "ShowDate", () => settings.ShowDate, v => settings.ShowDate = v, defaults.ShowDate);
            RegisterBoolean(saveRestore, "ShowClockOverlay", () => settings.ShowClockOverlay, v => settings.ShowClockOverlay = v, defaults.ShowClockOverlay);
            return saveRestore;
        }

        // WinForms 版の StcSaveRestore と同じく "True"/"False" の文字列で保存する
        private static void RegisterBoolean(WpfSaveRestore saveRestore, String key, Func<Boolean> getter, Action<Boolean> setter, Boolean defaultValue)
        {
            saveRestore.RegisterValue(_attrName, key,
                () => getter().ToString(),
                v => setter(ParseBoolean(v, defaultValue)),
                defaultValue.ToString());
        }

        internal static SceneKind ParseScene(String text, SceneKind defaultValue)
        {
            SceneKind scene;
            if (!String.IsNullOrEmpty(text) && Enum.TryParse(text, true, out scene) && Enum.IsDefined(typeof(SceneKind), scene))
            {
                return scene;
            }
            return defaultValue;
        }

        internal static int ParseInt(String text, int defaultValue)
        {
            int value;
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : defaultValue;
        }

        internal static Boolean ParseBoolean(String text, Boolean defaultValue)
        {
            Boolean value;
            return Boolean.TryParse(text, out value) ? value : defaultValue;
        }
    }

    /// <summary>
    /// 「マウスを少し以上動かしたら終了」の判定。
    /// 全画面ウィンドウを出した直後にも MouseMove が来るので、最初の位置からの距離で判定する。
    /// </summary>
    internal sealed class MouseMoveDetector
    {
        // これより大きく動いたら終了(画面上のピクセル)
        public const double DefaultThreshold = 10;

        private readonly double _threshold;
        private Boolean _hasOrigin;
        private double _originX;
        private double _originY;

        public MouseMoveDetector(double threshold = DefaultThreshold)
        {
            _threshold = threshold;
        }

        /// <summary>起動時のマウス位置を基準にする</summary>
        public void SetOrigin(double x, double y)
        {
            _originX = x;
            _originY = y;
            _hasOrigin = true;
        }

        /// <summary>マウスが動いたときに呼ぶ。基準から閾値を超えて動いたら true</summary>
        public Boolean IsMovedEnough(double x, double y)
        {
            if (!_hasOrigin)
            {
                SetOrigin(x, y);
                return false;
            }
            double dx = x - _originX;
            double dy = y - _originY;
            return dx * dx + dy * dy > _threshold * _threshold;
        }
    }

    /// <summary>四角い範囲の中を、壁で跳ね返りながらまっすぐ動くもの(時計の位置。焼き付き防止)</summary>
    internal sealed class BounceMover
    {
        public BounceMover(double x, double y, double velocityX, double velocityY)
        {
            X = x;
            Y = y;
            VelocityX = velocityX;
            VelocityY = velocityY;
        }

        public double X { get; private set; }
        public double Y { get; private set; }
        public double VelocityX { get; private set; }
        public double VelocityY { get; private set; }

        /// <summary>dt 秒ぶん進める。動ける範囲は 0〜(範囲 − 自分の大きさ)</summary>
        public void Step(double dt, double areaWidth, double areaHeight, double itemWidth, double itemHeight)
        {
            double maxX = Math.Max(0, areaWidth - itemWidth);
            double maxY = Math.Max(0, areaHeight - itemHeight);
            double vx = VelocityX;
            double vy = VelocityY;
            X = Reflect(X + vx * dt, maxX, ref vx);
            Y = Reflect(Y + vy * dt, maxY, ref vy);
            VelocityX = vx;
            VelocityY = vy;
        }

        private static double Reflect(double position, double max, ref double velocity)
        {
            if (max <= 0)
            {
                return 0;
            }
            if (position < 0)
            {
                position = -position;
                velocity = Math.Abs(velocity);
            }
            if (position > max)
            {
                position = 2 * max - position;
                velocity = -Math.Abs(velocity);
            }
            // 1フレームで大きく飛んだとき(ウィンドウサイズが急に縮んだ等)も範囲内に収める
            return Math.Max(0, Math.Min(max, position));
        }
    }

    /// <summary>星空ワープの星1つ。X/Y は -1〜1、Z は奥行き(1が一番奥、0に近いほど手前)</summary>
    internal struct Star
    {
        public double X;
        public double Y;
        public double Z;
    }

    /// <summary>星空ワープの動き(描画とは別に、位置の計算だけ)</summary>
    internal sealed class StarfieldModel
    {
        // ここまで手前に来たら奥へ戻す
        public const double NearZ = 0.03;
        // 速さ1倍のときに1秒で進む奥行き
        public const double BaseSpeed = 0.25;

        private readonly Random _random;

        public StarfieldModel(int count, Random random)
        {
            _random = random;
            Stars = new Star[count];
            for (int i = 0; i < count; i++)
            {
                // 最初は奥行きをばらけさせて、起動直後から画面全体に星がある状態にする
                Stars[i] = CreateStar(NearZ + _random.NextDouble() * (1 - NearZ));
            }
        }

        public Star[] Stars { get; private set; }

        public void Step(double dt, double speedFactor)
        {
            double dz = dt * BaseSpeed * speedFactor;
            for (int i = 0; i < Stars.Length; i++)
            {
                Stars[i].Z -= dz;
                if (Stars[i].Z <= NearZ || !IsInView(Stars[i]))
                {
                    Stars[i] = CreateStar(1.0);
                }
            }
        }

        /// <summary>画面座標へ投影する。画面の外なら false</summary>
        public static Boolean TryProject(Star star, double width, double height, out double screenX, out double screenY)
        {
            double scale = Math.Max(width, height) / 2;
            screenX = width / 2 + star.X / star.Z * scale;
            screenY = height / 2 + star.Y / star.Z * scale;
            return screenX >= 0 && screenX <= width && screenY >= 0 && screenY <= height;
        }

        // 画面の縦横比に関係なく、投影したときに中心から外れすぎていないか(1.5倍の正方形の中なら見えている扱い)
        private static Boolean IsInView(Star star)
        {
            return Math.Abs(star.X / star.Z) <= 1.5 && Math.Abs(star.Y / star.Z) <= 1.5;
        }

        private Star CreateStar(double z)
        {
            return new Star
            {
                X = _random.NextDouble() * 2 - 1,
                Y = _random.NextDouble() * 2 - 1,
                Z = z,
            };
        }
    }

    /// <summary>シャボン玉1つ。位置と半径は画面の高さを1とした割合</summary>
    internal sealed class Bubble
    {
        public double X;
        public double Y;
        public double Radius;
        // 速さ1倍のときに1秒で昇る量
        public double RiseSpeed;
        // 左右のゆらゆらの位相
        public double Phase;
        // 色相(0〜360)
        public double Hue;
    }

    /// <summary>シャボン玉の動き(描画とは別に、位置の計算だけ)</summary>
    internal sealed class BubbleModel
    {
        private readonly Random _random;

        public BubbleModel(int count, double aspect, Random random)
        {
            _random = random;
            Aspect = aspect;
            Bubbles = new Bubble[count];
            for (int i = 0; i < count; i++)
            {
                Bubbles[i] = CreateBubble(_random.NextDouble() * 1.2);
            }
        }

        public Bubble[] Bubbles { get; private set; }

        // 画面の横幅 ÷ 高さ(横方向の位置はこの範囲で散らばる)
        public double Aspect { get; set; }

        public void Step(double dt, double speedFactor)
        {
            for (int i = 0; i < Bubbles.Length; i++)
            {
                Bubble bubble = Bubbles[i];
                bubble.Y -= bubble.RiseSpeed * speedFactor * dt;
                bubble.Phase += dt * speedFactor;
                if (bubble.Y + bubble.Radius < 0)
                {
                    // 上に抜けたら下から出直す
                    Bubbles[i] = CreateBubble(1.0);
                    Bubbles[i].Y = 1.0 + Bubbles[i].Radius;
                }
            }
        }

        /// <summary>左右にゆらゆらさせた横位置</summary>
        public static double GetWobbledX(Bubble bubble)
        {
            return bubble.X + Math.Sin(bubble.Phase * 1.3) * bubble.Radius * 0.6;
        }

        private Bubble CreateBubble(double y)
        {
            double radius = 0.02 + _random.NextDouble() * 0.07;
            return new Bubble
            {
                X = _random.NextDouble() * Math.Max(0.1, Aspect),
                Y = y,
                Radius = radius,
                // 小さい玉ほど速い
                RiseSpeed = 0.05 + (0.09 - radius) * 0.6,
                Phase = _random.NextDouble() * Math.PI * 2,
                Hue = _random.NextDouble() * 360,
            };
        }
    }

    /// <summary>色の計算</summary>
    internal static class ColorMath
    {
        /// <summary>HSV(色相0〜360、彩度0〜1、明度0〜1)を RGB(0〜255)にする</summary>
        public static void HsvToRgb(double hue, double saturation, double value, out byte red, out byte green, out byte blue)
        {
            hue = ((hue % 360) + 360) % 360;
            saturation = Clamp01(saturation);
            value = Clamp01(value);

            double c = value * saturation;
            double x = c * (1 - Math.Abs((hue / 60) % 2 - 1));
            double m = value - c;
            double r;
            double g;
            double b;
            if (hue < 60) { r = c; g = x; b = 0; }
            else if (hue < 120) { r = x; g = c; b = 0; }
            else if (hue < 180) { r = 0; g = c; b = x; }
            else if (hue < 240) { r = 0; g = x; b = c; }
            else if (hue < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }

            red = ToByte(r + m);
            green = ToByte(g + m);
            blue = ToByte(b + m);
        }

        private static double Clamp01(double v)
        {
            return Math.Max(0, Math.Min(1, v));
        }

        private static byte ToByte(double v)
        {
            return (byte)Math.Round(Clamp01(v) * 255);
        }
    }

    /// <summary>時計の文字列</summary>
    internal static class ClockFormatter
    {
        private static readonly String[] _dayOfWeekNames = { "日", "月", "火", "水", "木", "金", "土" };

        public static String FormatTime(DateTime time, Boolean use24Hour, Boolean showSeconds)
        {
            String seconds = showSeconds ? ":" + time.Second.ToString("00", CultureInfo.InvariantCulture) : "";
            if (use24Hour)
            {
                return time.Hour.ToString("00", CultureInfo.InvariantCulture) + ":" +
                       time.Minute.ToString("00", CultureInfo.InvariantCulture) + seconds;
            }
            int hour12 = time.Hour % 12;
            if (hour12 == 0)
            {
                hour12 = 12;
            }
            String period = (time.Hour < 12) ? "午前" : "午後";
            return period + " " + hour12.ToString(CultureInfo.InvariantCulture) + ":" +
                   time.Minute.ToString("00", CultureInfo.InvariantCulture) + seconds;
        }

        public static String FormatDate(DateTime time)
        {
            return time.Year.ToString(CultureInfo.InvariantCulture) + "年" +
                   time.Month.ToString(CultureInfo.InvariantCulture) + "月" +
                   time.Day.ToString(CultureInfo.InvariantCulture) + "日(" +
                   _dayOfWeekNames[(int)time.DayOfWeek] + ")";
        }
    }
}
