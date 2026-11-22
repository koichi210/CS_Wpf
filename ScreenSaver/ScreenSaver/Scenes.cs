using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace ScreenSaver
{
    /// <summary>
    /// 絵柄を毎フレーム描く要素。全画面ウィンドウ・プレビュー・設定画面の見本のどれにもこれを置く。
    /// 位置の計算は Logic.cs の各モデル、ここは描くだけ。
    /// </summary>
    internal sealed class SceneHost : FrameworkElement
    {
        // 1フレームの経過時間の上限(スリープ復帰などで大きく飛んだときに、動きが一気に進まないように)
        private const double _maxFrameSeconds = 0.1;

        private readonly Stopwatch _stopwatch = new Stopwatch();
        private readonly int _seed;
        private SceneBase _scene;
        private TimeSpan _lastTime;
        private Boolean _isRendering;

        public SceneHost(ScreenSaverSettings settings, int seed)
        {
            _seed = seed;
            ChangeSettings(settings);
            Loaded += (s, e) => StartRendering();
            Unloaded += (s, e) => StopRendering();
        }

        /// <summary>今の絵柄(テスト用)</summary>
        internal SceneBase Scene
        {
            get { return _scene; }
        }

        /// <summary>設定を変えたら絵柄を作り直す(設定画面の見本用)</summary>
        public void ChangeSettings(ScreenSaverSettings settings)
        {
            _scene = SceneBase.Create(settings.Clone(), new Random(_seed));
            InvalidateVisual();
        }

        private void StartRendering()
        {
            if (_isRendering)
            {
                return;
            }
            _isRendering = true;
            _stopwatch.Restart();
            _lastTime = TimeSpan.Zero;
            CompositionTarget.Rendering += OnRendering;
        }

        private void StopRendering()
        {
            if (!_isRendering)
            {
                return;
            }
            _isRendering = false;
            CompositionTarget.Rendering -= OnRendering;
            _stopwatch.Stop();
        }

        private void OnRendering(object sender, EventArgs e)
        {
            TimeSpan now = _stopwatch.Elapsed;
            double dt = (now - _lastTime).TotalSeconds;
            if (dt <= 0)
            {
                return;
            }
            _lastTime = now;
            _scene.Update(Math.Min(dt, _maxFrameSeconds), RenderSize);
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            Size size = RenderSize;
            if (size.Width <= 0 || size.Height <= 0)
            {
                return;
            }
            dc.PushClip(new RectangleGeometry(new Rect(size)));
            _scene.Render(dc, size, DateTime.Now);
            dc.Pop();
        }
    }

    /// <summary>絵柄の共通部分</summary>
    internal abstract class SceneBase
    {
        protected SceneBase(ScreenSaverSettings settings, Random random)
        {
            Settings = settings;
            Random = random;
        }

        public ScreenSaverSettings Settings { get; private set; }
        protected Random Random { get; private set; }

        public static SceneBase Create(ScreenSaverSettings settings, Random random)
        {
            switch (settings.Scene)
            {
                case SceneKind.Starfield:
                    return new StarfieldScene(settings, random);
                case SceneKind.Bubbles:
                    return new BubblesScene(settings, random);
                default:
                    return new ClockScene(settings, random);
            }
        }

        public abstract void Update(double dt, Size size);

        public abstract void Render(DrawingContext dc, Size size, DateTime now);

        protected static Color FromHsv(double hue, double saturation, double value, byte alpha = 255)
        {
            byte r;
            byte g;
            byte b;
            ColorMath.HsvToRgb(hue, saturation, value, out r, out g, out b);
            return Color.FromArgb(alpha, r, g, b);
        }

        protected static Brush Freeze(Brush brush)
        {
            brush.Freeze();
            return brush;
        }
    }

    /// <summary>
    /// 時計の文字(時刻＋日付)。画面の中を跳ね返りながらゆっくり動く(焼き付き防止)。
    /// 時計の絵柄では大きく、星空・バブルでは小さく重ねる。
    /// </summary>
    internal sealed class ClockOverlay
    {
        private static readonly Typeface _timeTypeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Light, FontStretches.Normal);
        private static readonly Typeface _dateTypeface = new Typeface(new FontFamily("Yu Gothic UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        private static readonly Brush _textBrush = CreateFrozen(Color.FromArgb(235, 255, 255, 255));
        private static readonly Brush _shadowBrush = CreateFrozen(Color.FromArgb(90, 0, 0, 0));

        private readonly ScreenSaverSettings _settings;
        // 画面の短い辺に対する時刻の文字の大きさ
        private readonly double _sizeRatio;
        private readonly BounceMover _mover;
        private Size _lastTextSize;

        public ClockOverlay(ScreenSaverSettings settings, double sizeRatio, Random random)
        {
            _settings = settings;
            _sizeRatio = sizeRatio;
            // 位置は 0〜1 の割合で持たず、ピクセルで動かす(最初の1フレームで範囲内に収まる)
            double angle = random.NextDouble() * Math.PI * 2;
            _mover = new BounceMover(random.NextDouble() * 400, random.NextDouble() * 300, Math.Cos(angle), Math.Sin(angle));
        }

        public void Update(double dt, Size size)
        {
            // 速さ1倍で、短い辺の 1/25 を1秒で進む(ゆっくり)
            double pixelsPerSecond = Math.Min(size.Width, size.Height) / 25 * _settings.SpeedFactor;
            _mover.Step(dt * pixelsPerSecond, size.Width, size.Height, _lastTextSize.Width, _lastTextSize.Height);
        }

        public void Render(DrawingContext dc, Size size, DateTime now)
        {
            double shortSide = Math.Min(size.Width, size.Height);
            FormattedText time = CreateText(ClockFormatter.FormatTime(now, _settings.Use24Hour, _settings.ShowSeconds),
                _timeTypeface, Math.Max(6, shortSide * _sizeRatio));
            FormattedText date = _settings.ShowDate
                ? CreateText(ClockFormatter.FormatDate(now), _dateTypeface, Math.Max(4, shortSide * _sizeRatio * 0.28))
                : null;

            double width = Math.Max(time.Width, date == null ? 0 : date.Width);
            double height = time.Height + (date == null ? 0 : date.Height);
            _lastTextSize = new Size(width, height);

            double x = _mover.X;
            double y = _mover.Y;
            double shadow = Math.Max(1, shortSide * 0.004);
            DrawCentered(dc, time, x, y, width, shadow);
            if (date != null)
            {
                DrawCentered(dc, date, x, y + time.Height, width, shadow);
            }
        }

        private static void DrawCentered(DrawingContext dc, FormattedText text, double x, double y, double width, double shadow)
        {
            double left = x + (width - text.Width) / 2;
            text.SetForegroundBrush(_shadowBrush);
            dc.DrawText(text, new Point(left + shadow, y + shadow));
            text.SetForegroundBrush(_textBrush);
            dc.DrawText(text, new Point(left, y));
        }

        private static FormattedText CreateText(String text, Typeface typeface, double emSize)
        {
            return new FormattedText(text, CultureInfo.GetCultureInfo("ja-JP"), FlowDirection.LeftToRight, typeface, emSize, _textBrush);
        }

        private static Brush CreateFrozen(Color color)
        {
            SolidColorBrush brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }

    /// <summary>時計＋色が移り変わるグラデーション</summary>
    internal sealed class ClockScene : SceneBase
    {
        // 速さ1倍のときに色相が1秒で回る角度(2分で一周)
        private const double _hueDegreesPerSecond = 3;

        private readonly ClockOverlay _clock;
        private double _hue;
        private double _angle;

        public ClockScene(ScreenSaverSettings settings, Random random) : base(settings, random)
        {
            _clock = new ClockOverlay(settings, 0.2, random);
            _hue = random.NextDouble() * 360;
        }

        public override void Update(double dt, Size size)
        {
            _hue = (_hue + dt * _hueDegreesPerSecond * Settings.SpeedFactor) % 360;
            _angle += dt * 0.15 * Settings.SpeedFactor;
            _clock.Update(dt, size);
        }

        public override void Render(DrawingContext dc, Size size, DateTime now)
        {
            // グラデーションの向きもゆっくり回す
            double dx = Math.Cos(_angle) * 0.5;
            double dy = Math.Sin(_angle) * 0.5;
            LinearGradientBrush background = new LinearGradientBrush
            {
                StartPoint = new Point(0.5 - dx, 0.5 - dy),
                EndPoint = new Point(0.5 + dx, 0.5 + dy),
            };
            background.GradientStops.Add(new GradientStop(FromHsv(_hue, 0.65, 0.45), 0));
            background.GradientStops.Add(new GradientStop(FromHsv(_hue + 50, 0.6, 0.35), 0.5));
            background.GradientStops.Add(new GradientStop(FromHsv(_hue + 110, 0.7, 0.25), 1));
            background.Freeze();
            dc.DrawRectangle(background, null, new Rect(size));

            _clock.Render(dc, size, now);
        }
    }

    /// <summary>星空ワープ</summary>
    internal sealed class StarfieldScene : SceneBase
    {
        private const int _starCount = 400;

        // 星の線のペンは毎フレーム作ると数が多いので、手前さ(0〜1)を段階に分けて作り置きする
        private const int _penLevels = 32;

        private readonly StarfieldModel _model;
        private readonly ClockOverlay _clock;
        private readonly Brush _background;
        private Pen[] _pens;
        private double _pensBaseThickness;

        public StarfieldScene(ScreenSaverSettings settings, Random random) : base(settings, random)
        {
            _model = new StarfieldModel(_starCount, random);
            _clock = settings.ShowClockOverlay ? new ClockOverlay(settings, 0.08, random) : null;
            RadialGradientBrush background = new RadialGradientBrush(Color.FromRgb(18, 16, 48), Color.FromRgb(2, 2, 8));
            _background = Freeze(background);
        }

        internal StarfieldModel Model
        {
            get { return _model; }
        }

        public override void Update(double dt, Size size)
        {
            _model.Step(dt, Settings.SpeedFactor);
            if (_clock != null)
            {
                _clock.Update(dt, size);
            }
        }

        public override void Render(DrawingContext dc, Size size, DateTime now)
        {
            dc.DrawRectangle(_background, null, new Rect(size));
            double baseThickness = Math.Max(0.6, Math.Min(size.Width, size.Height) / 400);

            foreach (Star star in _model.Stars)
            {
                double x;
                double y;
                if (!StarfieldModel.TryProject(star, size.Width, size.Height, out x, out y))
                {
                    continue;
                }
                // 手前ほど明るく太く、尾を引く(少し奥の位置から今の位置へ線を引く)
                Star tail = star;
                tail.Z = Math.Min(1, star.Z + 0.02 + 0.03 * Settings.SpeedFactor);
                double tailX;
                double tailY;
                StarfieldModel.TryProject(tail, size.Width, size.Height, out tailX, out tailY);
                dc.DrawLine(GetPen(1 - star.Z, baseThickness), new Point(tailX, tailY), new Point(x, y));
            }

            if (_clock != null)
            {
                _clock.Render(dc, size, now);
            }
        }

        private Pen GetPen(double nearness, double baseThickness)
        {
            if (_pens == null || _pensBaseThickness != baseThickness)
            {
                _pensBaseThickness = baseThickness;
                _pens = new Pen[_penLevels];
                for (int i = 0; i < _penLevels; i++)
                {
                    double level = i / (double)(_penLevels - 1);
                    Pen pen = new Pen(new SolidColorBrush(Color.FromArgb((byte)(60 + 195 * level), 220, 230, 255)), baseThickness * (0.5 + level * 2.5));
                    pen.StartLineCap = PenLineCap.Round;
                    pen.EndLineCap = PenLineCap.Round;
                    pen.Freeze();
                    _pens[i] = pen;
                }
            }
            int index = (int)Math.Round(Math.Max(0, Math.Min(1, nearness)) * (_penLevels - 1));
            return _pens[index];
        }
    }

    /// <summary>ふわふわ昇っていくシャボン玉</summary>
    internal sealed class BubblesScene : SceneBase
    {
        private const int _bubbleCount = 40;

        private readonly BubbleModel _model;
        private readonly ClockOverlay _clock;
        private readonly Brush _background;

        public BubblesScene(ScreenSaverSettings settings, Random random) : base(settings, random)
        {
            _model = new BubbleModel(_bubbleCount, 16.0 / 9.0, random);
            _clock = settings.ShowClockOverlay ? new ClockOverlay(settings, 0.08, random) : null;
            LinearGradientBrush background = new LinearGradientBrush(Color.FromRgb(10, 40, 80), Color.FromRgb(4, 10, 30), 90);
            _background = Freeze(background);
        }

        internal BubbleModel Model
        {
            get { return _model; }
        }

        public override void Update(double dt, Size size)
        {
            if (size.Height > 0)
            {
                _model.Aspect = size.Width / size.Height;
            }
            _model.Step(dt, Settings.SpeedFactor);
            if (_clock != null)
            {
                _clock.Update(dt, size);
            }
        }

        public override void Render(DrawingContext dc, Size size, DateTime now)
        {
            dc.DrawRectangle(_background, null, new Rect(size));
            double unit = size.Height;
            foreach (Bubble bubble in _model.Bubbles)
            {
                double radius = bubble.Radius * unit;
                Point center = new Point(BubbleModel.GetWobbledX(bubble) * unit, bubble.Y * unit);

                RadialGradientBrush fill = new RadialGradientBrush
                {
                    GradientOrigin = new Point(0.35, 0.3),
                    Center = new Point(0.5, 0.5),
                };
                fill.GradientStops.Add(new GradientStop(Color.FromArgb(150, 255, 255, 255), 0));
                fill.GradientStops.Add(new GradientStop(FromHsv(bubble.Hue, 0.5, 1, 40), 0.55));
                fill.GradientStops.Add(new GradientStop(FromHsv(bubble.Hue + 40, 0.7, 1, 110), 1));
                fill.Freeze();
                Pen rim = new Pen(new SolidColorBrush(FromHsv(bubble.Hue, 0.3, 1, 120)), Math.Max(0.5, radius * 0.04));
                rim.Freeze();
                dc.DrawEllipse(fill, rim, center, radius, radius);
            }

            if (_clock != null)
            {
                _clock.Render(dc, size, now);
            }
        }
    }
}
