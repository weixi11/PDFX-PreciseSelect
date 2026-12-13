using System;
using System.Collections.Generic;

namespace PreciseSelect
{
    internal struct Point
    {
        internal readonly double X, Y;
        internal Point(double x, double y)
        {
            X = x;
            Y = y;
        }
        internal double Distance(Point b)
        {
            double dx = X - b.X, dy = Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
        internal double ToSegment(Point a, Point b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, length = dx * dx + dy * dy;
            if (length == 0)
                return Distance(a);
            double u = Math.Max(0, Math.Min(1, ((X - a.X) * dx + (Y - a.Y) * dy) / length));
            return Distance(new Point(a.X + u * dx, a.Y + u * dy));
        }
    }

    internal struct Box
    {
        internal readonly double Left, Bottom, Right, Top;
        internal Box(Point a, Point b)
        {
            Left = Math.Min(a.X, b.X);
            Right = Math.Max(a.X, b.X);
            Bottom = Math.Min(a.Y, b.Y);
            Top = Math.Max(a.Y, b.Y);
        }
        internal Box Expand(double d)
        {
            return new Box(new Point(Left - d, Bottom - d), new Point(Right + d, Top + d));
        }
        internal bool Contains(Point a) { return a.X >= Left && a.X <= Right && a.Y >= Bottom && a.Y <= Top; }
        internal bool Contains(Box b)
        {
            return Left <= b.Left && Right >= b.Right && Bottom <= b.Bottom && Top >= b.Top;
        }
        internal bool Intersects(Box b)
        {
            return Left <= b.Right && Right >= b.Left && Bottom <= b.Top && Top >= b.Bottom;
        }
        // Clip the segment's parameter interval to both coordinate slabs.
        static bool Clip(double x, double delta, double lo, double hi, ref double start, ref double end)
        {
            if (delta == 0)
                return x >= lo && x <= hi;
            double a = (lo - x) / delta, b = (hi - x) / delta;
            start = Math.Max(start, Math.Min(a, b));
            end = Math.Min(end, Math.Max(a, b));
            return start <= end;
        }
        internal bool Crosses(Point a, Point b)
        {
            double start = 0, end = 1;
            return Clip(a.X, b.X - a.X, Left, Right, ref start, ref end) &&
                   Clip(a.Y, b.Y - a.Y, Bottom, Top, ref start, ref end);
        }
        internal Point Nearest(Point p)
        {
            return new Point(Math.Min(Right, Math.Max(Left, p.X)), Math.Min(Top, Math.Max(Bottom, p.Y)));
        }
        internal bool CrossesEllipse(Box oval)
        {
            // The normalized squared radius spans 1 iff the outline touches this rectangle.
            double rx = (oval.Right - oval.Left) / 2, ry = (oval.Top - oval.Bottom) / 2;
            if (rx <= 0 || ry <= 0)
                return false;
            var center = new Point(oval.Left + rx, oval.Bottom + ry);
            var near = Nearest(center);
            double x = (near.X - center.X) / rx, y = (near.Y - center.Y) / ry;
            if (x * x + y * y > 1 + 1e-10)
                return false;
            x = Math.Max(Math.Abs(Left - center.X), Math.Abs(Right - center.X)) / rx;
            y = Math.Max(Math.Abs(Bottom - center.Y), Math.Abs(Top - center.Y)) / ry;
            return x * x + y * y >= 1 - 1e-10;
        }
    }

    internal enum ActionKind
    {
        Window,
        Crossing,
        Click
    }
    internal sealed class Query
    {
        internal readonly ActionKind Kind;
        internal readonly Box Bounds;
        internal readonly Point Cursor;
        internal readonly double Tolerance;
        internal Query(ActionKind kind, Point a, Point b, double tolerance)
        {
            Kind = kind;
            Bounds = new Box(a, b);
            Cursor = b;
            Tolerance = tolerance;
        }
        // For clicks rank all paths by geometric distance, resolving ties by stacking order.
        internal double Path(Point[] points, bool closed)
        {
            if (points.Length == 0)
                return double.PositiveInfinity;
            if (Kind == ActionKind.Window)
            {
                foreach (var p in points)
                    if (!Bounds.Contains(p))
                        return double.PositiveInfinity;
                return 0;
            }
            double distance = double.PositiveInfinity;
            Point prev = closed ? points[points.Length - 1] : points[0];
            foreach (var p in points)
            {
                if (Kind == ActionKind.Click)
                    distance = Math.Min(distance, Cursor.ToSegment(prev, p));
                else if (Bounds.Crosses(prev, p))
                    return 0;
                prev = p;
            }
            return distance;
        }
        internal double Oval(Box ellipse)
        {
            if (Kind == ActionKind.Window)
                return Bounds.Contains(ellipse) ? 0 : double.PositiveInfinity;
            if (Kind == ActionKind.Crossing)
                return Bounds.CrossesEllipse(ellipse) ? 0 : double.PositiveInfinity;
            // Binary search the smallest cursor-centered square touching the outline.
            double lo = 0, hi = Math.Max(ellipse.Right - ellipse.Left, ellipse.Top - ellipse.Bottom) +
                                Cursor.Distance(new Point(ellipse.Left, ellipse.Bottom));
            for (int i = 0; i < 36; i++)
            {
                double d = (lo + hi) * 0.5;
                if (Bounds.Expand(d).CrossesEllipse(ellipse))
                    hi = d;
                else
                    lo = d;
            }
            return hi;
        }
        internal double Area(Box rect)
        {
            if (Kind == ActionKind.Click)
                return Cursor.Distance(rect.Nearest(Cursor));
            return (Kind == ActionKind.Window ? Bounds.Contains(rect) : Bounds.Intersects(rect))
                       ? 0
                       : double.PositiveInfinity;
        }
        internal double Combine(double first, double second)
        {
            return Kind == ActionKind.Window ? Math.Max(first, second) : Math.Min(first, second);
        }
    }
}
