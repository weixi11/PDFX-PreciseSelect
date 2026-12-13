using System;
using System.Linq;
using System.Collections.Generic;
using PDFXEdit;
namespace PreciseSelect
{
    public sealed partial class Plugin
    {
        int ticks;
        bool tested;
        void HostTest()
        {
            var target = Environment.GetEnvironmentVariable("PRECISESELECT_FIXTURE");
            if (tested || ++ticks < 4 || Current == null || string.IsNullOrEmpty(target) ||
                !String.Equals(Current.CoreDoc.SrcInfo.ActualFileName, target, StringComparison.OrdinalIgnoreCase))
                return;
            tested = true;
            var testDoc = Current;
            try
            {
                Run(testDoc);
                Log("END OK");
            }
            catch (Exception ex)
            {
                Log("FAILED " + ex);
            }
            finally
            {
                testDoc.Modified = false;
            }
        }
        void Assert(bool value, string label)
        {
            if (!value)
                throw new Exception(label);
            Log("PASS " + label);
        }
        string Names(IPXV_Document d)
        {
            var s = d.ActiveSel as IPXV_AnnotSelection;
            if (s == null)
                return "";
            var names = new List<string>();
            for (uint i = 0; i < s.Items.Count; i++)
                names.Add(s.Items[i].Name);
            return String.Join(",", names.OrderBy(x => x));
        }
        void Run(IPXV_Document d)
        {
            bool wasModified = d.Modified;
            try
            {
                d.Modified = true;
                bool blocked = false;
                try { CheckSaved(); } catch (System.IO.IOException) { blocked = true; }
                Assert(blocked, "update refuses unsaved PDF");
            }
            finally { d.Modified = wasModified; }
            CheckSaved();
            using (var popup = new UpdateDialog(this))
            {
                popup.Show();
                popup.Display(new ReleaseInfo {tag_name="v1.0.1",body="已安装当前版本",assets=new[] {
                    new ReleaseInfo.Asset {name=UpdatePackage.Id+"-v1.0.1-x64.zip",size=53660}}});
                Assert(!popup.CanInstall, "no downgrade");
                popup.Display(new ReleaseInfo {tag_name="v1.0.2",body="测试版本说明",assets=new[] {
                    new ReleaseInfo.Asset {name=UpdatePackage.Id+"-v1.0.2-x64.zip",size=53660}}});
                Assert(popup.CanInstall,"new release enables update");
                using(var bmp=new System.Drawing.Bitmap(popup.Width,popup.Height))
                {
                    popup.DrawToBitmap(bmp,new System.Drawing.Rectangle(0,0,bmp.Width,bmp.Height));
                    bmp.Save(System.IO.Path.Combine(Data,"update.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                popup.Close();
            }
            var v = d.ActiveView.PagesView;
            v.SetZoom(PXV_ZoomMode.PXV_ZoomMode_FitPage, 100, false);
            var bar = Instance.get_MainFrm(0).View.CmdPaneTop.QABar;
            var item = bar.FindFirstItemByCmdID(command.ID);
            Assert(item != null, "toolbar");
            var neighbor = bar.FindFirstItemByCmdName("cmd.pipeSplit.panel");
            if (neighbor != null)
                Assert(item.FlatIndex == neighbor.FlatIndex + 1, "next to PipeSplit");
            var before = d.Modified;
            var history = d.OperationHistory.Current;
            OnNotify((int)UIX_CmdNotifyCodes.UIX_CmdNotify_Exec, command, item, null, 0);
            Assert(IsActive(d), "active");
            Action<int, double, double, bool> send = (code, x, y, ctrl) =>
            {
                var pt = new PXC_Point { x = x, y = y };
                var device = v.Layout.PagePointToDevicePoint(0, ref pt, true);
                var evt = new UIX_RawEvent { nCode = code, pt = device,
                                             nParam1 = (code == 514 ? 0UL : 1UL) | (ctrl ? 8UL : 0UL),
                                             nParam2 = (uint)((device.y << 16) | (device.x & 65535)) };
                v.Obj.SendRawEvent(ref evt);
            };
            Action<int, int, int, int, bool> drag = (x, y, u, w, ctrl) =>
            {
                send(513, x, y, ctrl);
                send(512, u, w, ctrl);
                send(514, u, w, ctrl);
            };
            Action<string, string> check = (names, label) =>
            {
                string actual = Names(d);
                if (actual != "" && !((IPXV_AnnotSelection)d.ActiveSel).IsVisible)
                    throw new Exception("selection not visible " + label);
                Assert(actual == names, label + " [" + actual + "]");
            };
            drag(260, 360, 340, 240, false);
            check("a,b,c", "inside red only");
            drag(40, 400, 140, 210, false);
            check("oval,rect", "closed shapes");
            drag(100, 300, 60, 285, false);
            check("", "hollow shapes");
            drag(100, 385, 100, 385, false);
            check("rect", "rectangle edge");
            drag(80, 340, 80, 340, false);
            check("oval", "ellipse edge");
            drag(90, 300, 90, 300, false);
            check("", "hollow center");
            drag(455, 315, 510, 290, false);
            check("", "ink partial");
            drag(510, 315, 455, 290, false);
            check("ink", "ink crossing");
            drag(520, 280, 452, 270, false);
            check("", "no artificial ink connection");
            drag(530, 410, 460, 390, false);
            check("diag", "diagonal");
            drag(535, 455, 510, 420, false);
            check("", "diagonal bbox");
            drag(260, 360, 340, 240, false);
            check("a,b,c", "reset");
            drag(310, 360, 285, 240, false);
            check("a,b,c", "cross red only");
            drag(285, 240, 310, 360, false);
            check("", "partial window rejected");
            drag(300, 300, 300, 300, false);
            check("b", "line click");
            drag(300, 340, 300, 340, true);
            check("a,b", "ctrl add");
            drag(300, 300, 300, 300, true);
            check("a", "ctrl remove");
            drag(306, 320, 306, 320, false);
            check("", "empty interior");
            drag(200, 300, 200, 300, false);
            check("outer", "outer stroke");
            drag(260, 360, 340, 240, true);
            check("a,b,c,outer", "ctrl window");
            drag(260, 360, 340, 240, true);
            check("outer", "ctrl window toggle");
            drag(260, 360, 340, 240, false);
            send(513, 150, 150, false);
            send(512, 420, 420, false);
            var esc = new UIX_RawEvent { nCode = 256, nParam1 = 27 };
            v.Obj.SendRawEvent(ref esc);
            check("a,b,c", "cancel drag");
            Assert(IsActive(d), "still active");
            var enter = new UIX_RawEvent { nCode = 256, nParam1 = 13 };
            v.Obj.SendRawEvent(ref enter);
            Log("exit " + Instance.ID2Str(d.ActiveTool.ID));
            check("a,b,c", "selection handed off");
            Assert(!IsActive(d) && Instance.ID2Str(d.ActiveTool.ID) == "tool.editAnnots", "native tool");
            Toggle();
            check("a,b,c", "reenter preserves selection");
            Toggle();
            check("a,b,c", "button exit");
            Toggle();
            send(516, 300, 300, false);
            check("a,b,c", "right exit");
            Toggle();
            var center = new PXC_Point { x = 300, y = 300 };
            var deviceCenter = v.Layout.PagePointToDevicePoint(0, ref center, true);
            var dest = deviceCenter;
            v.ZoomToPoint(600, ref deviceCenter, ref dest, false);
            var m = v.Layout.GetPageToDeviceMatrix(0, true);
            Log("zoom matrix " + m.a + " " + m.d);
            drag(268, 345, 332, 255, false);
            check("a,b,c", "600% window");
            drag(315, 345, 285, 255, false);
            check("a,b,c", "600% crossing");
            Toggle();
            Assert(before == d.Modified && history == d.OperationHistory.Current, "no PDF edits");
            var op = Instance.CreateOp(Instance.Str2ID("op.annots.delete", false));
            var marks = ((IPXV_AnnotSelection)d.ActiveSel).Items;
            for (uint i = 0; i < marks.Count; i++)
                op.Params.Root["Input"].Add(CabDataTypeID.dt_Invalid).v = marks[i];
            var pg = d.CoreDoc.Pages[0];
            uint count = pg.GetAnnotsCount();
            op.Do(0);
            Assert(pg.GetAnnotsCount() == count - 3 && pg.GetAnnot(0).Name == "inner" &&
                       pg.GetAnnot(1).Name == "outer",
                   "native delete red only");
            d.OperationHistory.Undo(1, 0);
            Assert(pg.GetAnnotsCount() == count, "native undo");
            d.Modified = false;
        }
    }
}
