using System;

namespace PreciseSelect
{
    internal static class PolygonTests
    {
        private static int checkedCases;

        private static void Expect(bool condition, string description)
        {
            if (!condition)
                throw new Exception("Failed: " + description);
            checkedCases++;
        }

        private static Point[] P(params double[] values)
        {
            var points = new Point[values.Length / 2];
            for (int i = 0; i < points.Length; i++)
                points[i] = new Point(values[2 * i], values[2 * i + 1]);
            return points;
        }

        private static bool Path(Query query, bool closed, params double[] values)
        {
            return query.Path(P(values), closed) == 0;
        }

        private static bool Oval(Query query, double left, double bottom, double right, double top)
        {
            return query.Oval(new Box(new Point(left, bottom), new Point(right, top))) == 0;
        }

        private static bool Area(Query query, double left, double bottom, double right, double top)
        {
            return query.Area(new Box(new Point(left, bottom), new Point(right, top))) == 0;
        }

        public static int Main()
        {
            try
            {
                Point[] square = P(0, 0, 10, 0, 10, 10, 0, 10);
                var inside = new Query(square, true);
                var touch = new Query(square, false);
                Box bounds = inside.Bounds;
                Expect(bounds.Left == 0 && bounds.Bottom == 0 && bounds.Right == 10 && bounds.Top == 10,
                    "polygon bounds");
                Expect(Math.Abs(PolygonGeometry.Area(square) - 100) < 1e-9, "polygon area");
                Expect(PolygonGeometry.Contains(square, new Point(5, 5), false), "interior point");
                Expect(PolygonGeometry.Contains(square, new Point(0, 5), true), "boundary point inclusive");
                Expect(!PolygonGeometry.Contains(square, new Point(0, 5), false), "boundary point excluded");
                Expect(!PolygonGeometry.Contains(square, new Point(11, 5), true), "exterior point");

                Expect(Path(inside, false, 2, 2, 8, 8), "inside rule selects wholly internal path");
                Expect(Path(touch, false, 2, 2, 8, 8), "touch rule selects wholly internal path");
                Expect(!Path(inside, false, 5, 5, 15, 5), "inside rule rejects crossing path");
                Expect(Path(touch, false, 5, 5, 15, 5), "touch rule selects crossing path");
                Expect(!Path(inside, false, 11, 5, 15, 5), "outside path rejected by inside rule");
                Expect(!Path(touch, false, 11, 5, 15, 5), "outside path rejected by touch rule");
                Expect(!Path(inside, true, -1, -1, 11, -1, 11, 11, -1, 11),
                    "surrounding closed path is not contained");
                Expect(!Path(touch, true, -1, -1, 11, -1, 11, 11, -1, 11),
                    "surrounding closed path does not touch polygon boundary");
                Expect(!Path(inside, false, 2, 0, 8, 0), "path along boundary excluded by strict inside rule");
                Expect(Path(touch, false, 2, 0, 8, 0), "path along boundary accepted by touch rule");
                Expect(Path(inside, false, 5, 5, 5, 5), "single internal point");
                Expect(!Path(inside, false, 15, 5, 15, 5), "single exterior point");

                // A closed path that crosses the boundary twice is not contained even when every vertex is inside.
                Point[] concave = P(0, 0, 10, 0, 10, 3, 3, 3, 3, 7, 10, 7, 10, 10, 0, 10);
                var concaveInside = new Query(concave, true);
                var concaveTouch = new Query(concave, false);
                Expect(Path(concaveInside, false, 1, 4, 2, 5), "concave spine segment contained");
                Expect(Path(concaveInside, false, 1, 1, 9, 2), "concave bottom arm contained");
                Expect(!Path(concaveInside, false, 2, 2, 9, 8),
                    "all vertices inside but segment crosses concave notch");
                Expect(Path(concaveTouch, false, 2, 2, 9, 8), "segment enters concave region at endpoints");
                Expect(!Path(concaveInside, false, 9, 4, 9, 6), "path in concave notch is outside");
                Expect(!Path(concaveTouch, false, 9, 4, 9, 6), "notch path does not touch region");

                Point[] big = P(0, 0, 20, 0, 20, 20, 0, 20);
                var bigInside = new Query(big, true);
                var bigTouch = new Query(big, false);
                Expect(Oval(bigInside, 5, 5, 10, 10), "ellipse wholly inside polygon");
                Expect(Oval(bigTouch, 5, 5, 10, 10), "inside ellipse touches region");
                Expect(!Oval(bigInside, 15, 5, 25, 15), "crossing ellipse not fully contained");
                Expect(Oval(bigTouch, 15, 5, 25, 15), "ellipse crossing boundary touches region");
                Expect(!Oval(bigInside, 21, 5, 25, 9), "outside ellipse rejected by inside rule");
                Expect(!Oval(bigTouch, 21, 5, 25, 9), "outside ellipse rejected by touch rule");
                Expect(!Oval(bigInside, -20, -20, 40, 40), "surrounding ellipse is not contained");
                Expect(!Oval(bigTouch, -20, -20, 40, 40),
                    "ellipse surrounding polygon does not enter its hollow interior");
                Expect(!Oval(bigInside, 20, 7.5, 25, 12.5), "tangent ellipse excluded from strict containment");
                Expect(Oval(bigTouch, 20, 7.5, 25, 12.5), "tangent ellipse touches region");

                Expect(Area(bigInside, 2, 2, 8, 8), "rectangle area wholly inside polygon");
                Expect(Area(bigTouch, 2, 2, 8, 8), "rectangle area inside touches region");
                Expect(!Area(bigInside, 15, 5, 25, 10), "crossing rectangle area not contained");
                Expect(Area(bigTouch, 15, 5, 25, 10), "rectangle area crossing boundary touches region");
                Expect(!Area(bigInside, -1, -1, 21, 21), "rectangle enclosing polygon not contained");
                Expect(Area(bigTouch, -1, -1, 21, 21), "rectangle enclosing polygon overlaps region");
                Expect(!Area(bigInside, 21, 21, 25, 25), "outside rectangle area rejected");
                Expect(!Area(bigTouch, 21, 21, 25, 25), "outside rectangle area does not touch");
                Expect(!Area(bigInside, 0, 0, 5, 5), "rectangle on boundary excluded by strict containment");
                Expect(Area(bigTouch, 0, 0, 5, 5), "rectangle on boundary touches region");

                bool rejected = false;
                try
                {
                    new Query(P(0, 0, 1, 1), true);
                }
                catch (ArgumentException)
                {
                    rejected = true;
                }
                Expect(rejected, "fewer than three vertices rejected");

                Console.WriteLine("Polygon geometry: " + checkedCases + " cases passed.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }
    }
}
