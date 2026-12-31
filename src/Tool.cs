using System;
using System.Runtime.InteropServices;
using PDFXEdit;
namespace PreciseSelect
{
    public sealed partial class Plugin
    {
        PrecisionTool tool;
        int prior;
        IPXV_Document active;
        partial void RegisterSelection()
        {
            tool = new PrecisionTool(this);
            Instance.RegisterTool(tool);
        }
        int State()
        {
            try
            {
                if (Current == null)
                    return 0; // With no PDF open, the command shows the updater.
                if (IsActive(Current))
                    return (int)UIX_CmdItemState.UIX_CmdItemState_Checked;
            }
            catch (Exception)
            {
            }
            return 0;
        }
        bool IsActive(IPXV_Document doc)
        {
            return doc != null && tool != null && doc.ActiveTool != null && doc.ActiveTool.ID == tool.ID;
        }
        // Tool activation can clear the native selection. Snapshot it across both transitions.
        void Switch(IPXV_Document d, int id)
        {
            var saved = new System.Collections.Generic.List<IPXC_Annotation>();
            var selection = d.ActiveSel as IPXV_AnnotSelection;
            if (selection != null)
                for (uint i = 0; i < selection.Items.Count; i++)
                    saved.Add(selection.Items[i]);
            d.ActivateTool(id);
            if (saved.Count != 0)
                Selection.Apply(Instance, d, saved, false);
        }
        partial void Toggle()
        {
            var doc = Current;
            if (doc == null || doc.ActiveTextEditor != null || doc.DelayedClose)
                return;
            if (IsActive(doc))
            {
                Leave(doc);
                return;
            }
            if (active != null)
                Leave(active);
            prior = doc.ActiveTool == null ? Instance.DefaultToolID : doc.ActiveTool.ID;
            active = doc;
            Switch(doc, tool.ID);
            var view = doc.ActiveView.PagesView;
            view.Obj.SetInputFocus(false);
            view.Cursor = (int)UIX_StdCursor.UIX_StdCursor_Cross;
        }
        internal void Deactivated(IPXV_Document d)
        {
            if (active != null && active.ID == d.ID)
                active = null;
        }
        internal void Leave(IPXV_Document d)
        {
            active = null;
            tool.Cancel();
            if (d == null || d.DelayedClose || !IsActive(d))
                return;
            int select = Instance.Str2ID("tool.editAnnots", false);
            Switch(d, select != 0 && Instance.GetTool(select) != null ? select : prior);
        }
        partial void OnTick()
        {
            if (active != null && (Current == null || Current.ID != active.ID))
                Leave(active);
        }
        partial void Shutdown()
        {
            try
            {
                if (tool != null)
                    Leave(active);
            }
            catch (Exception ex)
            {
                Log(ex.GetType().Name);
            }
        }
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class PrecisionTool : IPXV_Tool, IPXV_PagesViewDrawCallback
    {
        readonly Plugin plugin;
        IPXV_PagesView view;
        uint page;
        tagPOINT origin, end;
        tagRECT pageRect;
        bool ctrl, drag, registered, held;
        IUIX_Pen pen;
        IUIX_Brush brush;
        internal PrecisionTool(Plugin owner)
        {
            plugin = owner;
            ID = owner.Instance.Str2ID("PreciseSelect.Geometry", true);
        }
        public int ID { get; private set; }
        public string Name
        {
            get {
                return "精准选择";
            }
        }
        public string Description
        {
            get {
                return plugin.Description;
            }
        }
        public uint Features
        {
            get {
                return 0;
            }
        }
        public bool get_IsEnabled(IPXV_PagesView v) { return v != null && v.Doc != null; }
        public bool get_IsExclusive(IPXV_Document d) { return true; }
        public bool CanActivateForDocument(IPXV_Document d) { return d != null; }
        public bool get_IsGuidelinesAllowed(IPXV_PagesView v, ref tagPOINT p) { return false; }
        public void OnActivated(IPXV_Document d, uint flags) { Cancel(); }
        public void OnDeactivated(IPXV_Document d, uint flags)
        {
            Cancel();
            plugin.Deactivated(d);
        }
        public void OnFinalize() { Cancel(); }
        internal void Cancel()
        {
            var v = view;
            view = null;
            if (v == null)
                return;
            try
            {
                if (registered)
                    v.UnregisterDrawCallback(PXV_PagesViewDrawStage.PXV_PagesViewDraw_Foreground, this);
            }
            catch (Exception ex)
            {
                Plugin.Log("Unregister " + ex.GetType().Name);
            }
            try
            {
                if (held && v.Obj.HasMouseCapture)
                    v.Obj.ReleaseMouse();
                if (drag)
                    v.Redraw();
            }
            catch (Exception ex)
            {
                Plugin.Log("Release " + ex.GetType().Name);
            }
            held = registered = drag = false;
        }
        void Begin(IPXV_PagesView v, tagPOINT p, bool control)
        {
            Cancel();
            int n = v.Layout.GetNearestPage(ref p, false);
            if (n < 0)
                return;
            page = (uint)n;
            pageRect = v.Layout.GetPageRect(page);
            if (p.x < pageRect.left || p.x >= pageRect.right || p.y < pageRect.top || p.y >= pageRect.bottom)
                return;
            ctrl = control;
            origin = end = p;
            view = v;
            if (pen == null || brush == null)
            {
                var ui = (IUIX_Inst)plugin.Instance.GetExtension("UIX");
                pen = ui.CreateNewPen();
                brush = ui.CreateNewBrush();
                brush.Opacity = 0.14;
                pen.Brush.Opacity = 1;
                pen.Inside = true;
            }
            pen.Width = Math.Max(1, v.Obj.Px96toPx(1));
            v.RegisterDrawCallback(PXV_PagesViewDrawStage.PXV_PagesViewDraw_Foreground, this, 0);
            registered = true;
            v.Obj.CaptureMouse();
            held = true;
        }
        void Move(tagPOINT p)
        {
            end = p;
            // 点选模式不建立矩形：按下后无论移动多远，松开时都只按位置点选最近一条。
            if (plugin.CurrentMode == SelectionMode.Point)
            {
                drag = false;
                return;
            }
            int threshold = Math.Max(3, view.Obj.Px96toPx(3));
            bool moved = Math.Abs(end.x - origin.x) >= threshold || Math.Abs(end.y - origin.y) >= threshold;
            bool draw = moved || drag;
            drag = moved;
            if (draw)
                view.Redraw();
        }
        static Point ConvertPoint(IPXV_PagesView v, uint n, tagPOINT p)
        {
            var result = v.Layout.DevicePointToPagePoint(n, ref p, true);
            return new Point(result.x, result.y);
        }
        void Finish(IPXV_PagesView v, tagPOINT p)
        {
            Move(p);
            var r = v.Layout.GetPageRect(page);
            if (r.left != pageRect.left || r.right != pageRect.right || r.top != pageRect.top ||
                r.bottom != pageRect.bottom)
            {
                Cancel();
                return;
            }
            bool point = plugin.CurrentMode == SelectionMode.Point;
            var kind = point || !drag ? ActionKind.Click : end.x < origin.x ? ActionKind.Crossing : ActionKind.Window;
            Point b = ConvertPoint(v, page, end), a = drag ? ConvertPoint(v, page, origin) : b;
            var offset = end;
            offset.x += v.Obj.Px96toPx(4);
            double tolerance = b.Distance(ConvertPoint(v, page, offset));
            var q = new Query(kind, a, b, kind == ActionKind.Click ? tolerance : 0);
            Cancel();
            if (plugin.Current == null || plugin.Current.ID != v.Doc.ID || v.Doc.DelayedClose)
                return;
            var hits = Selection.Find(v, page, q);
            // 点选模式：单击在已有选区上累加或取消这一条，无需按 Ctrl；单击空白清空，Ctrl+单击空白保留。
            bool additive = ctrl || (point && hits.Count > 0);
            Selection.Apply(plugin.Instance, v.Doc, hits, additive);
            v.Redraw();
        }
        public void OnProcessViewEvent(IPXV_PagesView v, IUIX_Event e)
        {
            try
            {
                int code = e.Code;
                bool key = code == 0x100 || code == 0x104;
                if (code == 0x204 || key && ((e.Param1 & 65535) == 27 || (e.Param1 & 65535) == 13))
                {
                    e.Handled = true;
                    if (view != null)
                        Cancel();
                    else
                        plugin.Leave(v.Doc);
                    return;
                }
                if (code == 0x215 || code == (int)UIX_EventCodes.e_MouseCaptureLost ||
                    code == (int)UIX_EventCodes.e_ScrollChanged)
                {
                    Cancel();
                    return;
                }
                if (code < 0x200 || code > 0x203)
                    return;
                e.Handled = true;
                if (v.Doc.ActiveTextEditor != null || view != null && !Object.ReferenceEquals(v, view))
                {
                    Cancel();
                    return;
                }
                v.Cursor = (int)UIX_StdCursor.UIX_StdCursor_Cross;
                if (code == 0x201 || code == 0x203)
                    Begin(v, e.get_Pos(), (e.Param1 & 8) != 0);
                else if (view != null)
                {
                    if (code == 0x200)
                        Move(e.get_Pos());
                    if (code == 0x202)
                        Finish(v, e.get_Pos());
                }
            }
            catch (Exception ex)
            {
                Cancel();
                Plugin.Log("Select " + ex.GetType().Name + " " + ex.HResult);
            }
        }
        public void OnDrawPagesView(IPXV_PagesView v, PXV_PagesViewDrawStage stage, IUIX_RenderContext ctx,
                                    IPXV_PagesLayoutRegions regions)
        {
            if (!drag || view == null || stage != PXV_PagesViewDrawStage.PXV_PagesViewDraw_Foreground)
                return;
            try
            {
                uint color = end.x >= origin.x ? 0xFFDC7012u : 0xFF51952Au;
                brush.Color0 = color;
                pen.Brush.Color0 = color;
                var rect = new tagRECT { left = Math.Min(origin.x, end.x), top = Math.Min(origin.y, end.y),
                                         right = Math.Max(origin.x, end.x), bottom = Math.Max(origin.y, end.y) };
                var clip = pageRect;
                ctx.DrawRect(ref rect, brush, pen, ref clip, 1);
            }
            catch (Exception ex)
            {
                Plugin.Log("Preview " + ex.GetType().Name);
            }
        }
    }
}
