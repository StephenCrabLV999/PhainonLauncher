using System;
using System.Windows;
using System.Windows.Media;

namespace Phainon
{
    internal sealed class HeroArt : FrameworkElement
    {
        private static readonly Point Center = new Point(0.5, 0.5);
        private readonly bool rail;

        public HeroArt(bool rail)
        {
            this.rail = rail;
            IsHitTestVisible = false;
        }

        protected override void OnRender(DrawingContext drawing)
        {
            double width = ActualWidth;
            double height = ActualHeight;
            if (width <= 0 || height <= 0) return;

            var bounds = new Rect(0, 0, width, height);
            var sky = new LinearGradientBrush(new GradientStopCollection {
                new GradientStop(ColorOf(rail ? "#0C1024" : "#0C1A26"), 0),
                new GradientStop(ColorOf(rail ? "#25244D" : "#194350"), .58),
                new GradientStop(ColorOf(rail ? "#231B3C" : "#1B515B"), 1)
            }, new Point(0, 1), new Point(1, 0));
            drawing.DrawRectangle(sky, null, bounds);
            drawing.PushClip(new RectangleGeometry(bounds));

            double scale = Math.Max(width / 910, height / 454);
            drawing.PushTransform(new TranslateTransform(width * 0.725 - 662 * scale, height * .49 - 220 * scale));
            drawing.PushTransform(new ScaleTransform(scale, scale));
            DrawSky(drawing);
            if (rail) DrawPlanet(drawing);
            else DrawMountains(drawing);
            drawing.Pop();
            drawing.Pop();

            var shade = new LinearGradientBrush(new GradientStopCollection {
                new GradientStop(ColorOf("#DF0B1322"), 0),
                new GradientStop(ColorOf("#8E0C1524"), .37),
                new GradientStop(ColorOf("#0010192A"), .73)
            }, new Point(0, 1), new Point(1, .35));
            drawing.DrawRectangle(shade, null, bounds);
            drawing.Pop();
        }

        private void DrawSky(DrawingContext drawing)
        {
            var glow = new RadialGradientBrush(ColorOf(rail ? "#916F71C4" : "#8867C0B4"), Colors.Transparent);
            drawing.DrawEllipse(glow, null, new Point(665, 196), 320, 300);
            var random = new Random(rail ? 2361 : 132);
            for (int index = 0; index < 170; index++)
            {
                var point = new Point(random.Next(80, 980), random.Next(10, 414));
                byte alpha = (byte)random.Next(18, index % 10 == 0 ? 222 : 100);
                double radius = index % 13 == 0 ? 1.8 : 0.7;
                var star = new SolidColorBrush(Color.FromArgb(alpha, 211, 237, 251));
                drawing.DrawEllipse(star, null, point, radius, radius);
            }
            var fine = new Pen(Fill(rail ? "#32BFBBFF" : "#30B7F5E5"), .8);
            var center = new Point(662, 206);
            for (int i = 0; i < 3; i++) drawing.DrawEllipse(null, fine, center, 164 + 20 * i, 164 + 20 * i);
            drawing.DrawLine(fine, new Point(443, 206), new Point(884, 206));
            drawing.DrawLine(fine, new Point(662, -16), new Point(662, 430));
            foreach (var point in new[] { new Point(499, 133), new Point(818, 74), new Point(845, 244), new Point(484, 317) })
            {
                var brush = Fill(rail ? "#DDDBD5FF" : "#D5DFFFF4");
                Polygon(drawing, brush, null, point + new Vector(0, -6), point + new Vector(2, -1), point + new Vector(6, 0),
                    point + new Vector(2, 1), point + new Vector(0, 6), point + new Vector(-2, 1),
                    point + new Vector(-6, 0), point + new Vector(-2, -1));
            }
        }

        private static void DrawMountains(DrawingContext drawing)
        {
            var sunlight = new RadialGradientBrush(new GradientStopCollection {
                new GradientStop(ColorOf("#E4F5DFA4"), 0),
                new GradientStop(ColorOf("#E0B3DFBC"), .86),
                new GradientStop(ColorOf("#EC8FCEB8"), 1)
            }) { GradientOrigin = new Point(.65, .28), Center = Center, RadiusX = .61, RadiusY = .61 };
            drawing.DrawEllipse(sunlight, new Pen(Fill("#82EBF4CD"), 1), new Point(662, 206), 105, 105);
            DrawGeometry(drawing, Gradient("#305F69", "#24404B"),
                "M 270,361 L 381,306 435,231 470,269 502,239 528,270 567,205 597,249 618,239 679,317 715,287 742,314 791,247 848,276 901,206 968,291 1050,261 1050,495 270,495 Z");
            DrawGeometry(drawing, Gradient("#44877F", "#183746"),
                "M 187,450 L 345,371 400,330 454,343 516,283 546,295 573,263 624,331 664,310 719,349 770,314 826,299 882,232 934,296 991,263 1050,338 1050,495 187,495 Z");
            DrawGeometry(drawing, Fill("#459BD0AC"),
                "M 516,283 L 546,295 573,263 571,288 554,302 544,324 518,320 486,335 Z M 882,232 L 934,296 907,280 884,274 856,297 826,299 Z");
            DrawGeometry(drawing, Gradient("#1D4A52", "#112831"),
                "M 230,468 L 418,410 457,390 534,377 584,392 651,351 698,357 728,340 814,370 869,324 926,340 1000,310 1070,360 1070,521 230,521 Z");
            DrawGeometry(drawing, Fill("#548DAD93"),
                "M 536,377 L 584,392 651,351 698,357 724,343 697,372 652,360 608,388 555,399 Z M 814,370 L 869,324 926,340 882,338 844,366 Z");
            DrawGeometry(drawing, Gradient("#254E51", "#10252D"),
                "M 225,501 L 439,463 529,444 584,458 644,424 713,431 761,400 811,406 866,389 954,394 1055,356 1070,521 225,521 Z");
            DrawGeometry(drawing, Fill("#73B8D9BB"),
                "M 870,325 L 877,329 873,357 879,369 876,383 869,382 874,365 867,350 Z M 652,355 L 659,357 656,375 659,389 655,398 651,397 653,388 648,375 Z");
            var ridge = new Pen(Fill("#5C7FC4A2"), .9);
            DrawGeometry(drawing, null, "M 453,390 L 535,374 584,390 651,349 697,354 729,337 813,367 869,322 925,337 1000,306", ridge);
        }

        private static void DrawPlanet(DrawingContext drawing)
        {
            var center = new Point(662, 206);
            drawing.PushTransform(new RotateTransform(-22, center.X, center.Y));
            var ring = new Pen(Gradient("#BCC8B0FF", "#246D8EC4"), 10);
            drawing.DrawEllipse(null, ring, center, 223, 49);
            drawing.DrawEllipse(null, new Pen(Fill("#8FBFB2E8"), 1), center, 246, 56);
            drawing.DrawEllipse(null, new Pen(Fill("#5ECCC2FF"), 1.3), center, 209, 41);
            drawing.Pop();

            var sphere = new RadialGradientBrush(new GradientStopCollection {
                new GradientStop(ColorOf("#DCD9FF"), 0),
                new GradientStop(ColorOf("#8193D6"), .35),
                new GradientStop(ColorOf("#46467B"), .64),
                new GradientStop(ColorOf("#272343"), 1)
            }) { GradientOrigin = new Point(.23, .23), RadiusX = .78, RadiusY = .84 };
            drawing.DrawEllipse(sphere, new Pen(Fill("#C5C0F9"), 1.1), center, 115, 115);
            drawing.PushClip(new EllipseGeometry(center, 114, 114));
            drawing.PushTransform(new RotateTransform(-22, center.X, center.Y));
            for (int stripe = 0; stripe < 9; stripe++)
            {
                double y = 105 + stripe * 22;
                var curve = new PathFigure { StartPoint = new Point(515, y) };
                curve.Segments.Add(new BezierSegment(new Point(584, y + 31), new Point(674, y - 28), new Point(792, y + 4), true));
                drawing.DrawGeometry(null, new Pen(Fill(stripe % 2 == 0 ? "#38DBC4FB" : "#478481C4"), 6 + stripe % 3 * 2),
                    new PathGeometry(new[] { curve }));
            }
            drawing.Pop();
            drawing.Pop();

            drawing.PushTransform(new RotateTransform(-22, center.X, center.Y));
            DrawGeometry(drawing, null, "M 439,206 C 439,273 885,273 885,206",
                new Pen(Gradient("#E1DFCFFF", "#696F8EC5"), 9));
            DrawGeometry(drawing, null, "M 416,206 C 416,283 908,283 908,206",
                new Pen(Fill("#A5D1C9F8"), 1.1));
            DrawGeometry(drawing, null, "M 453,206 C 453,262 871,262 871,206",
                new Pen(Fill("#8EA89DD9"), 1.1));
            drawing.Pop();

            DrawGeometry(drawing, null, "M 400,462 C 546,383 747,362 909,326",
                new Pen(Fill("#49A1C7EE"), 1.2));
            DrawGeometry(drawing, null, "M 361,490 C 506,407 774,382 967,321",
                new Pen(Fill("#2FA1C7EE"), 1));
        }

        private static void Polygon(DrawingContext drawing, Brush brush, Pen pen, params Point[] points)
        {
            var shape = new StreamGeometry();
            using (var context = shape.Open())
            {
                context.BeginFigure(points[0], brush != null, true);
                for (int index = 1; index < points.Length; index++)
                    context.LineTo(points[index], true, false);
            }
            drawing.DrawGeometry(brush, pen, shape);
        }

        private static void DrawGeometry(DrawingContext drawing, Brush brush, string path, Pen pen = null)
        {
            drawing.DrawGeometry(brush, pen, Geometry.Parse(path));
        }

        private static Color ColorOf(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        private static SolidColorBrush Fill(string hex)
        {
            return new SolidColorBrush(ColorOf(hex));
        }

        private static LinearGradientBrush Gradient(string start, string end)
        {
            return new LinearGradientBrush(ColorOf(start), ColorOf(end), new Point(.68, 0), new Point(.48, 1));
        }
    }
}
