using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace PreciseSelect
{
public sealed partial class Plugin
{
    UpdateDialog updates;
    internal void ShowUpdates()
    {
        if (updates != null && !updates.IsDisposed)
        {
            updates.Activate();
            return;
        }
        updates = new UpdateDialog(this);
        updates.Show(new UpdateDialog.DialogOwner { Handle = (IntPtr)(long)Instance.ActiveMainFrmWndHandle });
        updates.Query();
    }
    internal void CheckSaved()
    {
        if (Instance.MainFrmCount != 1)
            throw new IOException("请先保留一个编辑器主窗口。");
        for (uint i = 0; i < Instance.DocCount; i++)
        {
            var doc = Instance.get_Doc(i);
            if (doc == null || doc.Modified || doc.ActiveTextEditor != null || doc.DelayedClose)
                throw new IOException("请结束编辑并保存所有 PDF 后再更新。");
        }
    }
}
internal sealed class UpdateDialog : Form
{
    internal sealed class DialogOwner : IWin32Window
    {
        public IntPtr Handle { get; set; }
    }
    readonly Plugin plugin;
    readonly Label status;
    readonly TextBox notes;
    readonly Button check, install;
    readonly Button hotkeyButton, clearHotkeyButton;
    readonly RadioButton boxModeButton, pointModeButton, polygonModeButton;
    readonly CheckBox polygonInsideOnlyCheck;
    readonly Label hotkeyHint;
    ReleaseInfo latest;
    bool running;
    bool capturingHotkey;
    bool settingMode;
    int D(int value) { return (int)Math.Round(value * Font.Height / 17.0); }
    Button ButtonAt(string title, int x, Action action)
    {
        var b = new Button { Text = title, Bounds = new Rectangle(D(x), D(407), D(114), D(33)),
                             FlatStyle = FlatStyle.Flat };
        b.FlatAppearance.BorderColor = Color.FromArgb(176, 197, 207);
        b.Click += delegate
        {
            action();
        };
        Controls.Add(b);
        return b;
    }
    internal UpdateDialog(Plugin owner)
    {
        plugin = owner;
        Text = owner.Name + " · 设置与更新";
        Font = new Font("Microsoft YaHei UI", 9);
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        MaximizeBox = MinimizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        BackColor = Color.White;
        ForeColor = Color.FromArgb(24, 55, 75);
        ClientSize = new Size(D(390), D(456));
        StartPosition = FormStartPosition.CenterParent;
        Controls.Add(new Label { Text = owner.Name + "     当前版本  v" + UpdateService.VersionText,
                                 Bounds = new Rectangle(D(15), D(13), D(360), D(24)),
                                 Font = new Font(Font, FontStyle.Bold) });
        var options = new GroupBox { Text = "操作选项",
                                     Bounds = new Rectangle(D(15), D(43), D(360), D(164)) };
        Controls.Add(options);
        options.Controls.Add(new Label { Text = "选择方式",
                                         Bounds = new Rectangle(D(12), D(29), D(64), D(26)),
                                         TextAlign = ContentAlignment.MiddleLeft });
        boxModeButton = new RadioButton { Text = "框选",
                                          Bounds = new Rectangle(D(80), D(27), D(66), D(27)),
                                          AutoSize = false };
        boxModeButton.CheckedChanged += delegate {
            if (boxModeButton.Checked && !settingMode)
                ChooseMode(SelectionMode.Box);
        };
        options.Controls.Add(boxModeButton);
        pointModeButton = new RadioButton { Text = "点选",
                                            Bounds = new Rectangle(D(150), D(27), D(66), D(27)),
                                            AutoSize = false };
        pointModeButton.CheckedChanged += delegate {
            if (pointModeButton.Checked && !settingMode)
                ChooseMode(SelectionMode.Point);
        };
        options.Controls.Add(pointModeButton);
        polygonModeButton = new RadioButton { Text = "多边形框选",
                                              Bounds = new Rectangle(D(220), D(27), D(112), D(27)),
                                              AutoSize = false };
        polygonModeButton.CheckedChanged += delegate {
            if (polygonModeButton.Checked && !settingMode)
                ChooseMode(SelectionMode.Polygon);
        };
        options.Controls.Add(polygonModeButton);
        polygonInsideOnlyCheck = new CheckBox { Text = "多边形只选完全包含的批注",
                                                Bounds = new Rectangle(D(80), D(56), D(260), D(25)),
                                                AutoSize = false };
        polygonInsideOnlyCheck.CheckedChanged += delegate {
            if (settingMode)
                return;
            plugin.ApplyPolygonRule(polygonInsideOnlyCheck.Checked);
            if (plugin.CurrentMode == SelectionMode.Polygon)
                ShowModeHint();
        };
        options.Controls.Add(polygonInsideOnlyCheck);
        options.Controls.Add(new Label { Text = "快捷键",
                                         Bounds = new Rectangle(D(12), D(92), D(64), D(26)),
                                         TextAlign = ContentAlignment.MiddleLeft });
        hotkeyButton = new Button { Bounds = new Rectangle(D(80), D(88), D(174), D(32)),
                                    FlatStyle = FlatStyle.Flat,
                                    AutoEllipsis = true,
                                    TextAlign = ContentAlignment.MiddleCenter };
        hotkeyButton.FlatAppearance.BorderColor = Color.FromArgb(176, 197, 207);
        hotkeyButton.Click += delegate { BeginHotkeyCapture(); };
        options.Controls.Add(hotkeyButton);
        clearHotkeyButton = new Button { Text = "清除",
                                         Bounds = new Rectangle(D(262), D(88), D(84), D(32)),
                                         FlatStyle = FlatStyle.Flat };
        clearHotkeyButton.FlatAppearance.BorderColor = Color.FromArgb(176, 197, 207);
        clearHotkeyButton.Click += delegate { ClearHotkey(); };
        options.Controls.Add(clearHotkeyButton);
        hotkeyHint = new Label { Bounds = new Rectangle(D(12), D(128), D(336), D(26)),
                                 ForeColor = Color.FromArgb(78, 101, 115),
                                 AutoEllipsis = true };
        options.Controls.Add(hotkeyHint);
        status = new Label { Bounds = new Rectangle(D(15), D(216), D(360), D(42)),
                             ForeColor = Color.FromArgb(0, 103, 110) };
        Controls.Add(status);
        notes = new TextBox { Bounds = new Rectangle(D(15), D(260), D(360), D(132)),
                              Multiline = true,
                              ReadOnly = true,
                              BackColor = Color.FromArgb(244, 248, 250),
                              ScrollBars = ScrollBars.Vertical,
                              BorderStyle = BorderStyle.FixedSingle };
        Controls.Add(notes);
        check = ButtonAt("检查更新", 15, Query);
        ButtonAt("GitHub 发布页", 138, delegate {
            try
            {
                Process.Start(UpdateService.Page);
            }
            catch
            {
                notes.Text = UpdateService.Page;
            }
        });
        install = ButtonAt("立即更新", 261, Install);
        install.Enabled = false;
        Deactivate += delegate { CancelShortcutCapture(); };
        FormClosing += delegate { CancelShortcutCapture(); };
        RefreshMode();
        RefreshHotkey();
    }
    internal bool IsCapturingShortcut
    {
        get {
            return capturingHotkey;
        }
    }
    internal string HotkeyButtonText
    {
        get {
            return hotkeyButton.Text;
        }
    }
    internal bool CanClearHotkey
    {
        get {
            return clearHotkeyButton.Enabled;
        }
    }
    internal SelectionMode DisplayedMode
    {
        get {
            if (boxModeButton.Checked)
                return SelectionMode.Box;
            return pointModeButton.Checked ? SelectionMode.Point : SelectionMode.Polygon;
        }
    }
    internal bool DisplayedPolygonInsideOnly
    {
        get {
            return polygonInsideOnlyCheck.Checked;
        }
    }
    internal bool PolygonRuleEnabled
    {
        get {
            return polygonInsideOnlyCheck.Enabled;
        }
    }
    void RefreshMode()
    {
        settingMode = true;
        try
        {
            boxModeButton.Checked = plugin.CurrentMode == SelectionMode.Box;
            pointModeButton.Checked = plugin.CurrentMode == SelectionMode.Point;
            polygonModeButton.Checked = plugin.CurrentMode == SelectionMode.Polygon;
            polygonInsideOnlyCheck.Enabled = plugin.CurrentMode == SelectionMode.Polygon;
            polygonInsideOnlyCheck.Checked = plugin.PolygonInsideOnly;
        }
        finally
        {
            settingMode = false;
        }
    }
    internal void SelectMode(SelectionMode mode)
    {
        if (mode == SelectionMode.Box)
            boxModeButton.Checked = true;
        else if (mode == SelectionMode.Point)
            pointModeButton.Checked = true;
        else
            polygonModeButton.Checked = true;
    }
    internal void SelectPolygonRule(bool insideOnly)
    {
        polygonInsideOnlyCheck.Checked = insideOnly;
    }
    void ChooseMode(SelectionMode mode)
    {
        plugin.ApplyMode(mode);
        polygonInsideOnlyCheck.Enabled = mode == SelectionMode.Polygon;
        hotkeyHint.ForeColor = Color.FromArgb(78, 101, 115);
        ShowModeHint();
    }
    void ShowModeHint()
    {
        if (plugin.CurrentMode == SelectionMode.Point)
            hotkeyHint.Text = "点选：单击加入或取消，不用按 Ctrl。";
        else if (plugin.CurrentMode == SelectionMode.Box)
            hotkeyHint.Text = "框选：拖矩形，左向右完整包含，右向左选相交。";
        else if (plugin.PolygonInsideOnly)
            hotkeyHint.Text = "多边形：逐点单击，双击/回车完成，只选完全在框内的";
        else
            hotkeyHint.Text = "多边形：逐点单击，双击/回车完成，碰到或进入即选中";
    }
    void RefreshHotkey()
    {
        HotkeyBinding value = plugin.CurrentHotkey ?? HotkeyBinding.Empty;
        hotkeyButton.Text = capturingHotkey ? "请按组合键…" :
            value.IsEmpty ? "未设置（单击录入）" : value.ToDisplay();
        hotkeyButton.AccessibleName = "精准选择快捷键：" + (value.IsEmpty ? "未设置" : value.ToDisplay());
        clearHotkeyButton.Enabled = !value.IsEmpty && !capturingHotkey;
        hotkeyHint.ForeColor = Color.FromArgb(78, 101, 115);
        if (capturingHotkey)
            hotkeyHint.Text = "请按组合键… Esc 取消，Backspace / Delete 清除。";
        else
            hotkeyHint.Text = value.IsEmpty ? "单击上方按钮后按组合键，即可用键盘切换工具。" :
                "按 " + value.ToDisplay() + " 切换工具，可随时重新指定。";
    }
    internal void BeginHotkeyCapture()
    {
        if (capturingHotkey || plugin.unloading)
            return;
        if (plugin.hotkey == null || !plugin.hotkey.IsActive)
        {
            hotkeyHint.ForeColor = Color.FromArgb(183, 70, 48);
            hotkeyHint.Text = "快捷键不可用：" + (plugin.hotkey == null ? "插件尚未初始化" : plugin.hotkey.Error);
            return;
        }
        capturingHotkey = true;
        RefreshHotkey();
        plugin.hotkey.BeginCapture();
        Plugin.Log("Hotkey capture started");
    }
    internal void CancelShortcutCapture()
    {
        if (!capturingHotkey)
            return;
        capturingHotkey = false;
        if (plugin.hotkey != null)
            plugin.hotkey.CancelCapture();
        RefreshHotkey();
    }
    internal void CompleteHotkeyCapture(HotkeyBinding value)
    {
        if (!capturingHotkey)
            return;
        capturingHotkey = false;
        if (value != null)
            plugin.ApplyHotkey(value);
        RefreshHotkey();
        if (value == null)
            hotkeyHint.Text = "已取消快捷键设置。";
        else if (value.IsEmpty)
            hotkeyHint.Text = "快捷键已清除。";
        else if (plugin.hotkey != null && !plugin.hotkey.IsActive)
        {
            hotkeyHint.ForeColor = Color.FromArgb(183, 70, 48);
            hotkeyHint.Text = "快捷键不可用：" + plugin.hotkey.Error;
        }
        else
            hotkeyHint.Text = "已设为 " + value.ToDisplay() + "，按该组合键切换精准选择。";
    }
    void ClearHotkey()
    {
        if (capturingHotkey)
            CancelShortcutCapture();
        plugin.ApplyHotkey(HotkeyBinding.Empty);
        RefreshHotkey();
        hotkeyHint.Text = plugin.hotkey != null && plugin.hotkey.IsActive ? "快捷键已清除。" :
            "快捷键不可用：" + (plugin.hotkey == null ? "插件尚未初始化" : plugin.hotkey.Error);
    }
    void Run(Func<Action> work)
    {
        if (running)
            return;
        running = true;
        check.Enabled = install.Enabled = false;
        ThreadPool.QueueUserWorkItem(delegate {
            Action done;
            try
            {
                done = work();
            }
            catch (Exception e)
            {
                string message = e is IOException ? e.Message : "读取更新信息失败，请稍后重试。";
                done = delegate
                {
                    latest = null;
                    status.Text = message;
                };
            }
            try
            {
                BeginInvoke((Action)delegate {
                    if (IsDisposed || Disposing)
                        return;
                    running = false;
                    try
                    {
                        done();
                    }
                    catch (Exception e)
                    {
                        status.Text = e.Message;
                    }
                    if (!IsDisposed)
                    {
                        check.Enabled = true;
                        install.Enabled = latest != null && latest.Newer;
                    }
                });
            }
            catch (InvalidOperationException)
            {
            }
        });
    }
    internal void Query()
    {
        if (running)
            return;
        status.Text = "正在检查 GitHub 正式版本…";
        latest = null;
        notes.Clear();
        Run(delegate {
            var item = UpdateService.Check();
            return delegate
            {
                Display(item);
            };
        });
    }
    internal void Display(ReleaseInfo item)
    {
        latest = item;
        status.Text = (item.Newer ? "发现新版本  " : "当前无需更新。最新发布  ") + item.tag_name + "   ·   " +
                      Math.Ceiling(item.Zip.size / 1024.0) + " KB";
        notes.Text = (item.body ?? "暂无版本说明。").Replace("\r\n", "\n").Replace("\n", "\r\n");
        install.Enabled = item.Newer;
    }
    void Install()
    {
        if (running || latest == null || !latest.Newer)
            return;
        try
        {
            plugin.CheckSaved();
        }
        catch (Exception e)
        {
            status.Text = e.Message;
            return;
        }
        if (MessageBox.Show(this,
                            "更新到 " + latest.tag_name +
                                "？校验通过后将请求编辑器正常退出，备份插件并重新启动。请先结束当前工具操作。",
                            Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question,
                            MessageBoxDefaultButton.Button2) != DialogResult.OK)
            return;
        try
        {
            plugin.CheckSaved();
        }
        catch (Exception e)
        {
            status.Text = e.Message;
            return;
        }
        var item = latest;
        status.Text = "正在下载并校验 SHA-256，关闭此窗口可取消…";
        Run(delegate {
            string hash;
            byte[] zip = UpdateService.Download(item, out hash);
            return delegate
            {
                plugin.CheckSaved();
                Hide();
                try
                {
                    UpdateService.Install(zip, hash, plugin);
                    Close();
                }
                catch
                {
                    Show();
                    throw;
                }
            };
        });
    }
#if HOSTTEST
    protected override bool ShowWithoutActivation
    {
        get {
            return true;
        }
    }
    internal bool CanInstall
    {
        get {
            return install.Enabled;
        }
    }
#endif
}
}
