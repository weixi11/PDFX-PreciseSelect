using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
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
            Assert(hotkey != null && hotkey.IsActive, "hotkey hook active");
            Assert(CurrentHotkey.Equals(HotkeyBinding.Default), "default shortcut Ctrl+Alt+R");
            Assert(CurrentMode == SelectionMode.Point, "default point selection mode");
            Assert(PolygonInsideOnly, "default polygon rule is fully inside");
            using (var popup = new UpdateDialog(this))
            {
                updates = popup;
                popup.Show();
                Assert(popup.DisplayedMode == SelectionMode.Point, "dialog shows point mode by default");
                popup.Display(new ReleaseInfo {tag_name="v1.0.5",body="已安装当前版本",assets=new[] {
                    new ReleaseInfo.Asset {name=UpdatePackage.Id+"-v1.0.5-x64.zip",size=53660}}});
                Assert(!popup.CanInstall, "no downgrade");
                Assert(popup.HotkeyButtonText == "Ctrl+Alt+R", "dialog shows default shortcut");
                popup.BeginHotkeyCapture();
                Assert(popup.IsCapturingShortcut, "shortcut capture starts");
                OnHotkeyCaptured(new HotkeyBinding(Keys.F9, Keys.Control | Keys.Shift));
                hotkey.CancelCapture();
                Assert(CurrentHotkey.Equals(new HotkeyBinding(Keys.F9, Keys.Control | Keys.Shift)),
                    "captured shortcut is applied");
                Assert(hotkey.Binding.Equals(CurrentHotkey), "hook uses captured shortcut");
                Assert(popup.HotkeyButtonText == "Ctrl+Shift+F9", "dialog shows captured shortcut");
                Assert(popup.CanClearHotkey, "clear is available");
                Assert(System.IO.File.Exists(System.IO.Path.Combine(Data, "settings.xml")),
                    "shortcut is saved");
                popup.BeginHotkeyCapture();
                OnHotkeyCaptured(null);
                Assert(CurrentHotkey.Equals(new HotkeyBinding(Keys.F9, Keys.Control | Keys.Shift)),
                    "escape keeps shortcut");
                Assert(popup.HotkeyButtonText == "Ctrl+Shift+F9", "cancelled capture restores label");
                popup.BeginHotkeyCapture();
                OnHotkeyCaptured(HotkeyBinding.Empty);
                hotkey.CancelCapture();
                Assert(CurrentHotkey.IsEmpty && hotkey.Binding.IsEmpty, "delete clears shortcut");
                Assert(popup.HotkeyButtonText == "未设置（单击录入）" && !popup.CanClearHotkey,
                    "cleared shortcut is displayed");
                Assert(PluginSettings.Load(System.IO.Path.Combine(Data, "settings.xml")).Hotkey.IsEmpty,
                    "cleared shortcut is saved");
                popup.BeginHotkeyCapture();
                OnHotkeyCaptured(HotkeyBinding.Default);
                hotkey.CancelCapture();
                Assert(CurrentHotkey.Equals(HotkeyBinding.Default), "shortcut restored to default");
                popup.SelectMode(SelectionMode.Box);
                Assert(CurrentMode == SelectionMode.Box && popup.DisplayedMode == SelectionMode.Box,
                    "box mode selected from dialog");
                Assert(PluginSettings.Load(System.IO.Path.Combine(Data, "settings.xml")).Mode == SelectionMode.Box,
                    "box mode is saved");
                popup.SelectMode(SelectionMode.Point);
                Assert(CurrentMode == SelectionMode.Point && popup.DisplayedMode == SelectionMode.Point,
                    "point mode selected from dialog");
                Assert(!popup.PolygonRuleEnabled, "polygon rule hidden from other modes");
                popup.SelectMode(SelectionMode.Polygon);
                Assert(CurrentMode == SelectionMode.Polygon && popup.DisplayedMode == SelectionMode.Polygon,
                    "polygon mode selected from dialog");
                Assert(popup.PolygonRuleEnabled && popup.DisplayedPolygonInsideOnly,
                    "polygon rule enabled with inside default");
                Assert(PluginSettings.Load(System.IO.Path.Combine(Data, "settings.xml")).Mode == SelectionMode.Polygon,
                    "polygon mode is saved");
                popup.SelectPolygonRule(false);
                Assert(!PolygonInsideOnly && !popup.DisplayedPolygonInsideOnly, "polygon touch rule selected");
                Assert(!PluginSettings.Load(System.IO.Path.Combine(Data, "settings.xml")).PolygonInsideOnly,
                    "polygon touch rule is saved");
                popup.SelectPolygonRule(true);
                Assert(PolygonInsideOnly && popup.DisplayedPolygonInsideOnly, "polygon inside rule restored");
                popup.SelectMode(SelectionMode.Point);
                popup.Display(new ReleaseInfo {tag_name="v1.0.5",body="已安装当前版本",assets=new[] {
                    new ReleaseInfo.Asset {name=UpdatePackage.Id+"-v1.0.5-x64.zip",size=53660}}});
                Assert(!popup.CanInstall, "current release is not newer");
                popup.Display(new ReleaseInfo {tag_name="v1.0.6",body="测试版本说明",assets=new[] {
                    new ReleaseInfo.Asset {name=UpdatePackage.Id+"-v1.0.6-x64.zip",size=53660}}});
                Assert(popup.CanInstall,"new release enables update");
                popup.SelectMode(SelectionMode.Polygon);
                using(var bmp=new System.Drawing.Bitmap(popup.Width,popup.Height))
                {
                    popup.DrawToBitmap(bmp,new System.Drawing.Rectangle(0,0,bmp.Width,bmp.Height));
                    bmp.Save(System.IO.Path.Combine(Data,"update.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                popup.Close();
            }
            updates = null;
            ApplyMode(SelectionMode.Box);
            Assert(CurrentMode == SelectionMode.Box, "box mode enabled for marquee checks");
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
            OnHotkeyTriggered();
            Assert(IsActive(d), "hotkey activates tool");
            OnHotkeyTriggered();
            Assert(!IsActive(d), "hotkey toggles tool off");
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
            ApplyMode(SelectionMode.Point);
            Assert(CurrentMode == SelectionMode.Point, "point mode enabled");
            Toggle();
            Assert(IsActive(d), "point mode active");
            drag(306, 320, 306, 320, false);
            check("", "point blank clears");
            drag(300, 300, 300, 300, false);
            check("b", "point click selects nearest");
            drag(300, 340, 300, 340, false);
            check("a,b", "point click accumulates without Ctrl");
            drag(300, 300, 300, 300, false);
            check("a", "point click removes selected item");
            drag(306, 320, 306, 320, false);
            check("", "point blank clears again");
            drag(200, 300, 200, 300, false);
            check("outer", "point click selects outer line");
            drag(260, 360, 300, 300, false);
            check("b,outer", "point drag picks only release point");
            drag(306, 320, 306, 320, true);
            check("b,outer", "ctrl blank keeps point selection");
            Toggle();
            Assert(!IsActive(d), "point mode off");
            ApplyMode(SelectionMode.Polygon);
            Assert(CurrentMode == SelectionMode.Polygon && PolygonInsideOnly,
                "polygon mode with inside rule enabled");
            Toggle();
            Assert(IsActive(d), "polygon mode active");
            send(513, 300, 390, false);
            send(513, 380, 300, false);
            send(513, 300, 220, false);
            send(513, 230, 300, false);
            send(512, 310, 310, false);
            v.Obj.SendRawEvent(ref enter);
            check("a,b,c", "polygon inside selects contained strokes");
            Assert(IsActive(d), "polygon finish keeps tool active");
            send(513, 285, 250, false);
            send(513, 315, 250, false);
            send(513, 315, 270, false);
            send(515, 285, 270, false);
            check("", "polygon inside rejects partial stroke");
            ApplyPolygonRule(false);
            Assert(!PolygonInsideOnly, "polygon touch rule enabled");
            send(513, 285, 250, false);
            send(513, 315, 250, false);
            send(513, 315, 270, false);
            send(515, 285, 270, false);
            check("c", "polygon touch selects crossing stroke");
            send(513, 260, 330, false);
            send(513, 340, 330, false);
            send(513, 340, 350, false);
            send(515, 260, 350, true);
            check("a,c", "ctrl polygon adds contained stroke");
            send(513, 260, 360, false);
            send(512, 320, 330, false);
            send(513, 340, 300, false);
            v.Obj.SendRawEvent(ref esc);
            check("a,c", "escape cancels polygon preview");
            Assert(IsActive(d), "still active after polygon escape");
            send(513, 260, 360, false);
            send(512, 320, 330, false);
            send(513, 340, 300, false);
            send(516, 330, 320, false);
            check("a,c", "right click cancels polygon preview");
            Assert(IsActive(d), "still active after polygon right click");
            ApplyPolygonRule(true);
            Assert(PolygonInsideOnly, "polygon inside rule restored");
            Toggle();
            Assert(!IsActive(d), "polygon mode off");
            ApplyMode(SelectionMode.Box);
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
