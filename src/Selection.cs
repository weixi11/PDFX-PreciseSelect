using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using PDFXEdit;

namespace PreciseSelect
{
    internal static class Selection
    {
        const double Miss = double.PositiveInfinity;
        internal static Box Rect(PXC_Rect r)
        {
            return new Box(new Point(r.left, r.bottom), new Point(r.right, r.top));
        }
        static double Number(IPXS_PDFVariant list, uint i)
        {
            double n = list.Arr_GetDouble(i, double.NaN);
            if (!(Math.Abs(n) < 1e9))
                throw new InvalidDataException();
            return n;
        }
        static Point[] Points(IPXS_PDFVariant list, int minimum)
        {
            if (list == null || list.Count < minimum * 2 || list.Count > 1000000 || list.Count % 2 != 0)
                throw new InvalidDataException();
            var path = new Point[list.Count / 2];
            for (uint i = 0; i < path.Length; i++)
                path[i] = new Point(Number(list, 2 * i), Number(list, 2 * i + 1));
            return path;
        }
        static double Test(Query q, IPXS_PDFVariant a, Box bounds)
        {
            var subtype = a.Dict_GetName("Subtype", "");
            switch (subtype)
            {
            case "Line":
                return q.Path(Points(a.Dict_Get("L"), 2), false);
            case "PolyLine":
            case "Polygon":
                return q.Path(Points(a.Dict_Get("Vertices"), 2), subtype == "Polygon");
            case "Square":
            case "Circle":
                if (a.Dict_GetDouble("Rotate", 0) % 360 != 0)
                    return Miss;
                var rd = a.Dict_Get("RD");
                if (rd != null && rd.Count != 4)
                    return Miss;
                double l = bounds.Left, b = bounds.Bottom, r = bounds.Right, t = bounds.Top;
                if (rd != null)
                {
                    l += Number(rd, 0);
                    b += Number(rd, 1);
                    r -= Number(rd, 2);
                    t -= Number(rd, 3);
                }
                if (l >= r || b >= t)
                    return Miss;
                if (subtype == "Circle")
                    return q.Oval(new Box(new Point(l, b), new Point(r, t)));
                return q.Path(new[] { new Point(l, b), new Point(l, t), new Point(r, t), new Point(r, b) }, true);
            case "Ink":
                var strokes = a.Dict_Get("InkList");
                if (strokes == null || strokes.Count == 0)
                    return Miss;
                double d = q.Path(Points(strokes[0], 1), false);
                for (uint i = 1; i < strokes.Count; i++)
                    d = q.Combine(d, q.Path(Points(strokes[i], 1), false));
                return d;
            case "Text":
            case "FreeText":
            case "Stamp":
            case "FileAttachment":
            case "Sound":
                return q.Area(bounds);
            case "Highlight":
            case "Underline":
            case "Squiggly":
            case "StrikeOut":
                var quads = Points(a.Dict_Get("QuadPoints"), 4);
                if (quads.Length % 4 != 0)
                    return Miss;
                double match = q.Kind == ActionKind.Window ? 0 : Miss;
                for (int i = 0; i < quads.Length; i += 4)
                {
                    double x = quads[i].X, y = quads[i].Y, x2 = x, y2 = y;
                    for (int j = i + 1; j < i + 4; j++)
                    {
                        x = Math.Min(x, quads[j].X);
                        y = Math.Min(y, quads[j].Y);
                        x2 = Math.Max(x2, quads[j].X);
                        y2 = Math.Max(y2, quads[j].Y);
                    }
                    match = q.Combine(match, q.Area(new Box(new Point(x, y), new Point(x2, y2))));
                }
                return match;
            default:
                return Miss;
            }
        }
        internal static List<IPXC_Annotation> Find(IPXV_PagesView view, uint pageIndex, Query q)
        {
            var page = view.Doc.CoreDoc.Pages[pageIndex];
            var result = new List<IPXC_Annotation>();
            double closest = Miss;
            var broad = q.Bounds.Expand(q.Tolerance);
            // Rect only rejects distant objects. Line/measurement hits always use their actual paths.
            for (int i = (int)page.GetAnnotsCount() - 1; i >= 0; i--)
            {
                try
                {
                    var a = page.GetAnnot((uint)i);
                    var bounds = Rect(a.get_Rect());
                    if (!broad.Intersects(bounds) || (a.Flags & (1 | 2 | 32)) != 0 || !view.IsAnnotVisible(a))
                        continue;
                    var raw = a.PDFObject;
                    double d = Test(q, raw, bounds);
                    if (d == Miss)
                        continue;
                    if (q.Kind == ActionKind.Click)
                    {
                        var bs = raw.Dict_Get("BS");
                        var border = raw.Dict_Get("Border");
                        double width = bs != null                            ? bs.Dict_GetDouble("W", 1)
                                       : border != null && border.Count >= 3 ? Number(border, 2)
                                                                             : 1;
                        if (d > q.Tolerance + Math.Max(0, width / 2) || d >= closest - 1e-8)
                            continue;
                        closest = d;
                        result.Clear();
                    }
                    result.Add(a);
                    if (closest == 0)
                        break;
                }
                catch (InvalidDataException)
                {
                }
                catch (COMException)
                {
                }
            }
            return result;
        }
        internal static void Apply(IPXV_Inst app, IPXV_Document doc, List<IPXC_Annotation> hits, bool ctrl)
        {
            if (ctrl && hits.Count == 0)
                return;
            int id = app.Str2ID("selection.annots", false);
            var old = doc.ActiveSel as IPXV_AnnotSelection;
            var sel = old ?? (IPXV_AnnotSelection)(doc.GetSel(id) ?? doc.CreateStdSel((uint)id));
            if (old == null && hits.Count == 0)
                return;
            if (!ctrl || old == null)
                sel.Items.Clear();
            foreach (var mark in hits)
            {
                if (ctrl && sel.Items.Find(mark) >= 0)
                    sel.Items.Remove2(mark);
                else
                    sel.Items.Insert(mark, sel.Items.Count);
            }
            doc.ActiveSel = sel;
            doc.FireSelChangedEvent(id);
            sel.Show(sel.Items.Count > 0, false);
            sel.Redraw();
        }
    }
}
