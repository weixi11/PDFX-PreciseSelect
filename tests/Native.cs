using System;
namespace PreciseSelect
{
    internal static class Native
    {
        static int checks;
        static void Check(bool ok, string msg)
        {
            if (!ok)
                throw new Exception(msg);
            checks++;
        }
        static void Main()
        {
            var p = new Point(0, 0);
            var end = new Point(10, 10);
            var window = new Query(ActionKind.Window, p, end, 0);
            var crossing = new Query(ActionKind.Crossing, end, p, 0);
            var line = new[] { new Point(1, 2), new Point(9, 2) };
            var outer = new[] { new Point(-2, 15), new Point(-2, -3), new Point(13, -3), new Point(13, 15) };
            var diagonal = new[] { new Point(-3, 5), new Point(4, 12) };
            var off = new[] { new Point(-4, 9), new Point(2, 15) };
            var through = new[] { new Point(-5, 5), new Point(15, 5) };
            Check(window.Path(line, false) == 0, "contained");
            Check(crossing.Path(line, false) == 0, "contained crossing");
            Check(window.Path(outer, false) > 0, "outer perimeter");
            Check(crossing.Path(outer, false) > 0, "no exterior perimeter");
            Check(crossing.Path(outer, true) > 0, "no empty interior");
            Check(crossing.Path(diagonal, false) == 0, "cuts corner");
            Check(crossing.Path(off, false) > 0, "missed corner");
            Check(window.Path(through, false) > 0, "partial window");
            Check(crossing.Path(through, false) == 0, "passing segment");
            Check(crossing.Path(new[] { new Point(-3, 0), new Point(0, 0) }, false) == 0, "touch");
            Check(crossing.Path(new[] { new Point(2, 2) }, false) == 0, "ink dot");
            var tri = new[] { new Point(-1, 4), new Point(-1, 11), new Point(12, 11) };
            Check(crossing.Path(tri, false) > 0 && crossing.Path(tri, true) == 0, "polygon closure");
            Check(window.Combine(0, double.PositiveInfinity) > 0, "all strokes");
            Check(crossing.Combine(0, double.PositiveInfinity) == 0, "any stroke");
            var oval = new Box(new Point(-5, -5), new Point(15, 15));
            Check(crossing.Oval(oval) > 0, "hollow");
            Check(crossing.Oval(new Box(new Point(10, 0), new Point(20, 10))) == 0, "tangent");
            Check(window.Oval(new Box(p, end)) == 0, "ellipse contained");
            Check(window.Area(oval) > 0 && crossing.Area(oval) == 0, "stamp");
            var center = new Point(5, 5);
            var click = new Query(ActionKind.Click, center, center, 1);
            Check(click.Path(line, false) == 3, "point to segment");
            Check(click.Path(through, false) == 0, "on line");
            Check(click.Path(new[] { p, p }, false) == Math.Sqrt(50), "degenerate");
            Check(click.Oval(oval) > 7, "ellipse center");
            Check(click.Area(oval) == 0, "area center");
            for (int i = 0; i <= 100; i++)
            {
                var box = new Box(new Point(i, -4), new Point(i + 1, 4));
                Check(box.Crosses(new Point(-1, 0), new Point(102, 0)), "translation");
                Check(!box.Crosses(new Point(-1, 5), new Point(102, 5)), "parallel");
            }
            Console.WriteLine("PASS " + checks + " checks");
        }
    }
}
