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

    /// <summary>多边形选框的几何判断；使用批注实际路径，不以包围盒代替。</summary>
    internal static class PolygonGeometry
    {
        private const double Epsilon = 1e-9;

        internal static Box Bounds(Point[] polygon)
        {
            double left = polygon[0].X, right = left, bottom = polygon[0].Y, top = bottom;
            for (int i = 1; i < polygon.Length; i++)
            {
                Point p = polygon[i];
                if (p.X < left) left = p.X;
                if (p.X > right) right = p.X;
                if (p.Y < bottom) bottom = p.Y;
                if (p.Y > top) top = p.Y;
            }
            return new Box(new Point(left, bottom), new Point(right, top));
        }

        internal static double Area(Point[] polygon)
        {
            double twice = 0;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                twice += polygon[j].X * polygon[i].Y - polygon[i].X * polygon[j].Y;
            return Math.Abs(twice) * 0.5;
        }

        private static double Cross(Point a, Point b, Point c)
        {
            return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        }

        private static bool OnSegment(Point a, Point b, Point p)
        {
            return Math.Abs(Cross(a, b, p)) <= Epsilon &&
                p.X >= Math.Min(a.X, b.X) - Epsilon && p.X <= Math.Max(a.X, b.X) + Epsilon &&
                p.Y >= Math.Min(a.Y, b.Y) - Epsilon && p.Y <= Math.Max(a.Y, b.Y) + Epsilon;
        }

        internal static bool Contains(Point[] polygon, Point p, bool includeBoundary)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                Point a = polygon[j], b = polygon[i];
                if (OnSegment(a, b, p))
                    return includeBoundary;
                if ((a.Y > p.Y) != (b.Y > p.Y) &&
                    p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)
                    inside = !inside;
            }
            return inside;
        }

        private static bool Opposite(double a, double b)
        {
            return (a > Epsilon && b < -Epsilon) || (a < -Epsilon && b > Epsilon);
        }

        private static bool SegmentsIntersect(Point a, Point b, Point c, Point d)
        {
            double o1 = Cross(a, b, c), o2 = Cross(a, b, d);
            double o3 = Cross(c, d, a), o4 = Cross(c, d, b);
            if (Opposite(o1, o2) && Opposite(o3, o4))
                return true;
            return (Math.Abs(o1) <= Epsilon && OnSegment(a, b, c)) ||
                (Math.Abs(o2) <= Epsilon && OnSegment(a, b, d)) ||
                (Math.Abs(o3) <= Epsilon && OnSegment(c, d, a)) ||
                (Math.Abs(o4) <= Epsilon && OnSegment(c, d, b));
        }

        /// <summary>整条线段严格位于多边形内部（不接触边界）。</summary>
        internal static bool SegmentInside(Point[] polygon, Point a, Point b)
        {
            if (!Contains(polygon, a, false) || !Contains(polygon, b, false))
                return false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                if (SegmentsIntersect(a, b, polygon[j], polygon[i]))
                    return false;
            return true;
        }

        /// <summary>线段进入或接触多边形区域；仅包围多边形但未触碰时不算。</summary>
        internal static bool SegmentTouches(Point[] polygon, Point a, Point b)
        {
            if (Contains(polygon, a, true) || Contains(polygon, b, true))
                return true;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                if (SegmentsIntersect(a, b, polygon[j], polygon[i]))
                    return true;
            return false;
        }

        private static bool PointInRect(Box rect, Point p)
        {
            return p.X >= rect.Left - Epsilon && p.X <= rect.Right + Epsilon &&
                p.Y >= rect.Bottom - Epsilon && p.Y <= rect.Top + Epsilon;
        }

        private static Point[] Corners(Box rect)
        {
            return new[] {
                new Point(rect.Left, rect.Bottom), new Point(rect.Left, rect.Top),
                new Point(rect.Right, rect.Top), new Point(rect.Right, rect.Bottom)
            };
        }

        /// <summary>仅用于整块矩形范围的批注（文字、图章、高亮四边形等）。</summary>
        internal static bool RectTouches(Point[] polygon, Box rect)
        {
            Point[] corners = Corners(rect);
            for (int i = 0; i < corners.Length; i++)
            {
                if (Contains(polygon, corners[i], true))
                    return true;
                Point c = corners[i], d = corners[(i + 1) % corners.Length];
                for (int j = 0, k = polygon.Length - 1; j < polygon.Length; k = j++)
                    if (SegmentsIntersect(c, d, polygon[k], polygon[j]))
                        return true;
            }
            foreach (Point p in polygon)
                if (PointInRect(rect, p))
                    return true;
            return false;
        }

        internal static bool RectInside(Point[] polygon, Box rect)
        {
            Point[] corners = Corners(rect);
            for (int i = 0; i < corners.Length; i++)
                if (!SegmentInside(polygon, corners[i], corners[(i + 1) % corners.Length]))
                    return false;
            return true;
        }

        private static bool EdgeHitsEllipse(Point a, Point b, Box ellipse)
        {
            double cx = (ellipse.Left + ellipse.Right) * 0.5, cy = (ellipse.Bottom + ellipse.Top) * 0.5;
            double rx = (ellipse.Right - ellipse.Left) * 0.5, ry = (ellipse.Top - ellipse.Bottom) * 0.5;
            if (rx <= 0 || ry <= 0)
                return false;
            double ax = (b.X - a.X) / rx, ay = (b.Y - a.Y) / ry;
            double bx = (a.X - cx) / rx, by = (a.Y - cy) / ry;
            double A = ax * ax + ay * ay, B = 2 * (ax * bx + ay * by), C = bx * bx + by * by - 1;
            if (A <= 1e-24)
                return Math.Abs(C) <= 1e-12;
            double discriminant = B * B - 4 * A * C;
            if (discriminant < -1e-12)
                return false;
            double root = Math.Sqrt(Math.Max(0, discriminant));
            double t1 = (-B - root) / (2 * A), t2 = (-B + root) / (2 * A);
            return (t1 >= -Epsilon && t1 <= 1 + Epsilon) || (t2 >= -Epsilon && t2 <= 1 + Epsilon);
        }

        /// <summary>椭圆的实际轮廓进入或接触多边形区域；多边形整体在椭圆空心内部不算。</summary>
        internal static bool EllipseTouches(Point[] polygon, Box ellipse)
        {
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                if (EdgeHitsEllipse(polygon[j], polygon[i], ellipse))
                    return true;
            // 轮廓与多边形边界无交点时，它整体在内部或外部；任取轮廓上一点判断。
            return Contains(polygon, new Point(ellipse.Right, (ellipse.Top + ellipse.Bottom) * 0.5), true);
        }

        internal static bool EllipseInside(Point[] polygon, Box ellipse)
        {
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                if (EdgeHitsEllipse(polygon[j], polygon[i], ellipse))
                    return false;
            return Contains(polygon, new Point(ellipse.Right, (ellipse.Top + ellipse.Bottom) * 0.5), false);
        }
    }

    internal sealed class Query
    {
        internal readonly ActionKind Kind;
        internal readonly Box Bounds;
        internal readonly Point Cursor;
        internal readonly double Tolerance;
        internal readonly Point[] Polygon;
        internal Query(ActionKind kind, Point a, Point b, double tolerance)
        {
            Kind = kind;
            Bounds = new Box(a, b);
            Cursor = b;
            Tolerance = tolerance;
        }
        internal Query(Point[] polygon, bool insideOnly)
        {
            if (polygon == null)
                throw new ArgumentNullException("polygon");
            if (polygon.Length < 3)
                throw new ArgumentException("At least three vertices are required", "polygon");
            Polygon = polygon;
            Kind = insideOnly ? ActionKind.Window : ActionKind.Crossing;
            Bounds = PolygonGeometry.Bounds(polygon);
            Cursor = new Point(0, 0);
            Tolerance = 0;
        }
        // For clicks rank all paths by geometric distance, resolving ties by stacking order.
        internal double Path(Point[] points, bool closed)
        {
            if (points.Length == 0)
                return double.PositiveInfinity;
            if (Kind == ActionKind.Window)
            {
                if (Polygon != null)
                {
                    Point previous = closed ? points[points.Length - 1] : points[0];
                    foreach (var p in points)
                    {
                        if (!PolygonGeometry.SegmentInside(Polygon, previous, p))
                            return double.PositiveInfinity;
                        previous = p;
                    }
                    return 0;
                }
                foreach (var p in points)
                    if (!Bounds.Contains(p))
                        return double.PositiveInfinity;
                return 0;
            }
            double distance = double.PositiveInfinity;
            Point prev = closed ? points[points.Length - 1] : points[0];
            foreach (var p in points)
            {
                if (Polygon != null)
                {
                    if (PolygonGeometry.SegmentTouches(Polygon, prev, p))
                        return 0;
                    prev = p;
                    continue;
                }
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
                return (Polygon != null ? PolygonGeometry.EllipseInside(Polygon, ellipse) : Bounds.Contains(ellipse))
                    ? 0 : double.PositiveInfinity;
            if (Kind == ActionKind.Crossing)
                return (Polygon != null ? PolygonGeometry.EllipseTouches(Polygon, ellipse) : Bounds.CrossesEllipse(ellipse))
                    ? 0 : double.PositiveInfinity;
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
            if (Polygon != null)
                return (Kind == ActionKind.Window ? PolygonGeometry.RectInside(Polygon, rect)
                                                  : PolygonGeometry.RectTouches(Polygon, rect))
                    ? 0 : double.PositiveInfinity;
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
