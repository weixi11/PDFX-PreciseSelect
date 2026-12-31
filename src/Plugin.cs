using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using PDFXEdit;

namespace PreciseSelect
{
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed partial class Plugin : IPXV_Plugin, IUIX_CmdHandler
    {
        internal IPXV_Inst Instance;
        IUIX_Cmd command;
        Timer timer;
        internal HotkeyService hotkey;
        PluginSettings settings;
        internal bool unloading;
        internal static readonly string Bin = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
        internal static readonly string Data = FindData();
        static string FindData()
        {
            var dir = Environment.GetEnvironmentVariable("PRECISESELECT_DATA_DIR");
            if (!string.IsNullOrEmpty(dir))
                return Path.GetFullPath(dir);
            var root = new DirectoryInfo(Bin);
            for (int i = 0; root != null && i < 5; i++, root = root.Parent)
                if (File.Exists(Path.Combine(root.FullName, "PDFXChangeEditorPlusPortable.exe")))
                    return Path.Combine(root.FullName, "Data", "PreciseSelect");
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                "PreciseSelect");
        }
        internal static void Log(string line)
        {
            try
            {
                var dir = Path.Combine(Data, "logs");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "plugin.log"),
                                   DateTime.Now.ToString("s") + " " + line + Environment.NewLine);
            }
            catch
            {
            }
        }
        public static int Create(uint api, IntPtr reserved, IntPtr result)
        {
            if (result == IntPtr.Zero)
                return unchecked((int)0x80004003);
            Marshal.WriteIntPtr(result, Marshal.GetComInterfaceForObject(new Plugin(), typeof(IPXV_Plugin)));
            return 0;
        }
        public void Setup(PXV_Inst instance) { Instance = instance; }
        public Guid _GUID
        {
            get {
                return new Guid("97ce53b7-22cb-4a14-8e1a-8b8972cc2392");
            }
        }
        public string Name
        {
            get {
                return "精准选择";
            }
        }
        public string Description
        {
            get {
                return "默认点选批注，逐条累加或取消；可切换框选或多边形框选，按回车编辑。";
            }
        }
        public string Publisher
        {
            get {
                return "weixi11";
            }
        }
        public string CopyrightInfo
        {
            get {
                return "weixi11";
            }
        }
        public string LegalInfo
        {
            get {
                return "";
            }
        }
        public string PresetsCollectionsNames
        {
            get {
                return "";
            }
        }
        public uint Features
        {
            get {
                return 0;
            }
        }
        public uint VendorID
        {
            get {
                return 0;
            }
        }
        public uint version
        {
            get {
                return (1U << 16) | (0U << 8) | 5U;
            }
        }
        public void ImportAdditionalData(IAFS_Name a, IAFS_Name b) {}
        public void ExportAdditionalData(IAFS_Name a, IAFS_Name b) {}
        public void ResetSettings(uint flags) {}
        public void ShowPrefsDlg(ulong parent) { ShowUpdates(); }
        public void RegisterExts()
        {
            var manager = ((IUIX_Inst)Instance.GetExtension("UIX")).get_CmdManager();
            command = manager.CreateNewCmd("cmd.preciseSelect.toggle", Name, this, null, Description + " Shift + 单击打开设置与更新。", 0);
            RegisterSelection();
        }
        public void FinalizeRegistering() {}
        public void Init()
        {
            unloading = false;
            settings = PluginSettings.Load(Path.Combine(Data, PluginSettings.FileName));
            hotkey = new HotkeyService(
                delegate { return !unloading && !DialogOpen && HotkeyScope.CanTrigger(Instance); },
                delegate { return !unloading && DialogOpen && updates.IsCapturingShortcut && HotkeyScope.CanCapture(updates); });
            hotkey.Triggered += OnHotkeyTriggered;
            hotkey.Captured += OnHotkeyCaptured;
            hotkey.Binding = settings.Hotkey;
            if (!hotkey.IsActive)
                Log("Hotkey unavailable: " + hotkey.Error);
            if (settings.Hotkey.IsEmpty)
                Log("Hotkey None");
            else if (hotkey.IsActive)
                Log("Hotkey " + settings.Hotkey.ToStorage() + " via hook");
            else
                Log("Hotkey cannot be applied: " + hotkey.Error);
            Log("Selection mode " + settings.Mode);
            timer = new Timer { Interval = 510 };
            timer.Tick += Tick;
            timer.Start();
            Log("Version " + UpdateService.VersionText + " Init OK");
        }
        bool DialogOpen
        {
            get {
                return updates != null && !updates.IsDisposed;
            }
        }
        void OnHotkeyTriggered()
        {
            try
            {
                if (unloading || DialogOpen)
                    return;
                Log("Hotkey fired");
                Toggle();
            }
            catch (Exception ex)
            {
                Log("Hotkey failed " + ex.GetType().Name);
            }
        }
        void OnHotkeyCaptured(HotkeyBinding value)
        {
            Log("Hotkey captured " + (value == null ? "(cancelled)" : value.ToStorage()));
            if (updates != null && !updates.IsDisposed)
                updates.CompleteHotkeyCapture(value);
        }
        internal HotkeyBinding CurrentHotkey
        {
            get {
                return settings == null ? HotkeyBinding.Default : settings.Hotkey;
            }
        }
        internal bool HotkeyHooked
        {
            get {
                return hotkey != null && hotkey.IsActive;
            }
        }
        internal SelectionMode CurrentMode
        {
            get {
                return settings == null ? SelectionMode.Point : settings.Mode;
            }
        }
        void SaveSettings()
        {
            try
            {
                settings.Save(Path.Combine(Data, PluginSettings.FileName));
            }
            catch (Exception ex)
            {
                Log("Settings save failed: " + ex.GetType().Name);
            }
        }
        internal void ApplyMode(SelectionMode mode)
        {
            if (unloading || settings == null)
                return;
            if (tool != null)
                tool.Cancel();
            settings.Mode = mode;
            SaveSettings();
            Log("Selection mode " + mode);
        }
        internal bool PolygonInsideOnly
        {
            get {
                return settings == null || settings.PolygonInsideOnly;
            }
        }
        internal void ApplyPolygonRule(bool insideOnly)
        {
            if (unloading || settings == null)
                return;
            settings.PolygonInsideOnly = insideOnly;
            SaveSettings();
            Log("Polygon rule " + (insideOnly ? "Inside" : "Touch"));
        }
        internal void ApplyHotkey(HotkeyBinding value)
        {
            if (unloading || settings == null)
                return;
            settings.Hotkey = value ?? HotkeyBinding.Empty;
            if (hotkey != null)
                hotkey.Binding = settings.Hotkey;
            SaveSettings();
            if (settings.Hotkey.IsEmpty)
                Log("Hotkey None");
            else if (hotkey == null || !hotkey.IsActive)
                Log("Hotkey cannot be applied: " + (hotkey == null ? "not initialized" : hotkey.Error));
            else
                Log("Hotkey " + settings.Hotkey.ToStorage() + " via hook");
        }
        internal IPXV_Document Current
        {
            get {
                var main = Instance.ActiveMainView;
                return main == null || main.ActiveDocView == null ? null : main.ActiveDocView.Doc;
            }
        }
        void Tick(object sender, EventArgs e)
        {
            try
            {
                for (uint i = 0; i < Instance.MainFrmCount; i++)
                {
                    var bar = Instance.get_MainFrm(i).View.CmdPaneTop.QABar;
                    if (bar != null && bar.FindFirstItemByCmdID(command.ID) == null)
                    {
                        var neighbor = bar.FindFirstItemByCmdName("cmd.pipeSplit.panel");
                        bar.FlatInsertItem(command, neighbor == null ? -1 : neighbor.FlatIndex + 1, 0, 0);
                    }
                }
                OnTick();
#if HOSTTEST
                HostTest();
#endif
            }
            catch (Exception ex)
            {
                Log("Tick " + ex);
            }
        }
        public void Unload()
        {
            unloading = true;
            if (timer != null)
                timer.Dispose();
            if (hotkey != null)
            {
                hotkey.Triggered -= OnHotkeyTriggered;
                hotkey.Captured -= OnHotkeyCaptured;
                hotkey.Dispose();
                hotkey = null;
            }
            Shutdown();
            if (updates != null) updates.Dispose();
            try
            {
                for (uint i = 0; i < Instance.MainFrmCount; i++)
                    Instance.get_MainFrm(i).View.CmdPaneTop.QABar.DeleteItemsByCmd(command, false, false);
            }
            catch
            {
            }
            Log("Unload");
        }
        public void OnNotify(int code, IUIX_Cmd cmd, IUIX_CmdItem item, IUIX_Obj owner, ulong parameter)
        {
            if (code == (int)UIX_CmdNotifyCodes.UIX_CmdNotify_Exec)
                try
                {
                    if ((Control.ModifierKeys & Keys.Shift) != 0 || Current == null) ShowUpdates(); else Toggle();
                }
                catch (Exception ex)
                {
                    Log(ex.GetType().Name);
                    MessageBox.Show("暂时无法切换工具，请先结束当前编辑。\n" + Data, "精准选择");
                }
        }
        public void OnCreateNewCtl(IUIX_Cmd cmd, IUIX_CmdBar bar, out IUIX_Obj control) { control = null; }
        public void OnGetCtlSizes(IUIX_CmdItem item, ref tagSIZE size, ref tagSIZE minimum, ref tagSIZE maximum) {}
        public void OnGetItemState(IUIX_Cmd cmd, IUIX_CmdItem item, IUIX_Obj owner, out int state)
        {
            state = State();
        }
        public void OnGetItemSubMenu(IUIX_CmdItem item, out IUIX_CmdMenu menu) { menu = null; }
        public void OnDrawItemIcon(IUIX_RenderContext context, IUIX_CmdItem item, ref tagRECT iconRect,
                                   ref tagRECT clipRect)
        {
        }
        partial void Toggle();
        partial void RegisterSelection();
        partial void OnTick();
        partial void Shutdown();
    }
}
