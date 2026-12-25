using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AppBridgeUsb
{
    internal sealed class AppBridgeForm : Form
    {
        private const string XuperPackage = "com.msandroid.mobile";
        private const string DriverHelpUrl = "https://developer.android.com/studio/run/oem-usb";
        private const string NoPhoneItem = "No phone detected";

        private readonly RuntimeManager runtime = new RuntimeManager();
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly ComboBox devices = new ComboBox();
        private readonly TextBox appSearch = new TextBox();
        private readonly ListBox appList = new ListBox();
        private readonly ModeSwitch modes = new ModeSwitch("One app", "Whole phone");
        private readonly PillButton prepare = new PillButton(true);
        private readonly PillButton refresh = new PillButton(false);
        private readonly PillButton listApps = new PillButton(false);
        private readonly PillButton startSession = new PillButton(true);
        private readonly LinkLabel xuperProfile = new LinkLabel();
        private readonly LinkLabel driverHelp = new LinkLabel();
        private readonly Label runtimeDetail = new Label();
        private readonly Label deviceHelp = new Label();
        private readonly Label packageHelp = new Label();
        private readonly Label statusTitle = new Label();
        private readonly Label statusDetail = new Label();
        private readonly ProgressBar progress = new ProgressBar();
        private readonly Toggle fullscreen = new Toggle("&Fullscreen", false);
        private readonly Toggle screenOff = new Toggle("Turn phone screen &off", true);
        private readonly Toggle audio = new Toggle("Phone &audio on this PC", true);
        private readonly Toggle restart = new Toggle("R&estart app to apply scale", false);
        private readonly Font appFont = Theme.Strong(10F);
        private readonly ToolTip hints = new ToolTip();
        private readonly System.Windows.Forms.Timer watcher = new System.Windows.Forms.Timer { Interval = 3000 };
        private readonly Stage stage = new Stage();
        private Control setup, body, appView, phoneView;
        private bool busy, preparing, updating, closing, watching, scanFailed, usbChanged = true;
        private UsbFinding finding = UsbFinding.Unknown;
        private List<UsbDevice> shown = new List<UsbDevice>();
        private List<InstalledApp> apps = new List<InstalledApp>();
        private string packagesSerial;
        private bool appsRequested;
        private Process session;

        internal AppBridgeForm()
        {
            SuspendLayout();
            Text = Brand.Name + " " + Brand.Version;
            Icon = Brand.LoadIcon() ?? Icon;
            Font = Theme.Text(9.5F);
            ForeColor = Theme.Ink;
            BackColor = Theme.Canvas;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(980, 648);
            MinimumSize = new Size(860, 590);
            BuildInterface();
            WireEvents();
            ShowDevices(new List<UsbDevice>(), null);
            ShowApps(null);
            ResumeLayout(true);
            UpdateControls();
            ApplyIdleStatus();
        }

        private void BuildInterface()
        {
            TableLayoutPanel columns = Grid(2, Padding.Empty);
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 312));
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            stage.Dock = DockStyle.Fill;
            stage.Margin = Padding.Empty;
            columns.Controls.Add(stage, 0, 0);

            TableLayoutPanel right = Grid(1, Padding.Empty);
            right.BackColor = Theme.Canvas;
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
            // Setup and the normal view take turns in the same place.
            Panel views = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            views.Controls.Add(setup = BuildSetup());
            views.Controls.Add(body = BuildBody());
            right.Controls.Add(views, 0, 0);
            right.Controls.Add(BuildActions(), 0, 1);
            columns.Controls.Add(right, 1, 0);
            Controls.Add(columns);
        }

        // Only visible until the components are ready.
        private Control BuildSetup()
        {
            TableLayoutPanel panel = Grid(1, new Padding(48, 0, 48, 0));
            panel.RowCount = 6;
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            foreach (int height in new[] { 44, 72, 46, 34 }) panel.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            panel.Controls.Add(Words("One download and you are set", 18F, true), 0, 1);
            Style(runtimeDetail, 10.5F, false);
            panel.Controls.Add(runtimeDetail, 0, 2);
            SetUpButton(prepare, "&Prepare components");
            prepare.AccessibleName = "Prepare components";
            prepare.Dock = DockStyle.Left;
            prepare.Width = 220;
            panel.Controls.Add(prepare, 0, 3);
            progress.Dock = DockStyle.Fill;
            progress.Margin = new Padding(0, 22, 0, 0);
            progress.AccessibleName = "Component preparation progress";
            panel.Controls.Add(progress, 0, 4);
            hints.SetToolTip(prepare, "Download scrcpy 5.0.1 from its official release and verify its SHA-256 checksum.");
            return panel;
        }

        private Control BuildBody()
        {
            TableLayoutPanel panel = Grid(1, new Padding(28, 22, 28, 12));
            foreach (int height in new[] { 44, 84 }) panel.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
            modes.Dock = DockStyle.Fill;
            modes.Margin = Padding.Empty;
            modes.AccessibleName = "What to show";
            panel.Controls.Add(modes, 0, 0);
            panel.Controls.Add(BuildDevice(), 0, 1);
            Panel choice = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            choice.Controls.Add(appView = BuildApps());
            choice.Controls.Add(phoneView = BuildWholePhone());
            panel.Controls.Add(choice, 0, 2);
            panel.Controls.Add(BuildOptions(), 0, 3);
            return panel;
        }

        private Control BuildDevice()
        {
            TableLayoutPanel row = Grid(2, new Padding(0, 14, 0, 0));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 148));
            row.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            devices.DropDownStyle = ComboBoxStyle.DropDownList;
            devices.AccessibleName = "USB device";
            devices.Dock = DockStyle.Fill;
            devices.Margin = new Padding(0, 3, 10, 0);
            row.Controls.Add(devices, 0, 0);
            SetUpButton(refresh, "&Refresh devices");
            row.Controls.Add(refresh, 1, 0);
            Style(deviceHelp, 9F, false);
            deviceHelp.Margin = new Padding(0, 5, 0, 0);
            row.Controls.Add(deviceHelp, 0, 1);
            row.SetColumnSpan(deviceHelp, 2);
            Style(driverHelp, "Get the USB driver");
            driverHelp.Visible = false;
            driverHelp.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            driverHelp.Margin = new Padding(0, 5, 0, 0);
            row.Controls.Add(driverHelp, 1, 1);
            hints.SetToolTip(driverHelp, "Open Android's list of manufacturer USB drivers in your browser.");
            return row;
        }

        private Control BuildApps()
        {
            TableLayoutPanel panel = Grid(2, new Padding(0, 6, 0, 0));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 148));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            appSearch.MaxLength = 255;
            appSearch.BorderStyle = BorderStyle.None;
            appSearch.BackColor = Color.White;
            appSearch.AccessibleName = "Find an app by name";
            appSearch.HandleCreated += delegate {
                const int SetCueBanner = 0x1501;
                try { SendMessage(appSearch.Handle, SetCueBanner, new IntPtr(1), "Find an app by name"); }
                catch (EntryPointNotFoundException) { }
                catch (DllNotFoundException) { }
            };
            Frame search = new Frame(appSearch, true) { Margin = new Padding(0, 0, 10, 0) };
            panel.Controls.Add(search, 0, 0);
            SetUpButton(listApps, "Re&load apps");
            hints.SetToolTip(listApps, "Read the list of apps from the phone again.");
            hints.SetToolTip(appSearch, "Type part of an app's name.");
            panel.Controls.Add(listApps, 1, 0);

            appList.AccessibleName = "Installed apps";
            appList.IntegralHeight = false;
            appList.BorderStyle = BorderStyle.None;
            appList.DrawMode = DrawMode.OwnerDrawFixed;
            appList.ItemHeight = (int)(38 * Theme.Scale);
            appList.DrawItem += DrawApp;
            Frame list = new Frame(appList, false) { Margin = new Padding(0, 10, 0, 0) };
            panel.Controls.Add(list, 0, 1);
            panel.SetColumnSpan(list, 2);

            Style(packageHelp, 9F, false);
            packageHelp.Margin = new Padding(0, 6, 8, 0);
            panel.Controls.Add(packageHelp, 0, 2);
            Style(xuperProfile, "Use XuperTV");
            xuperProfile.Visible = false;
            xuperProfile.Margin = new Padding(0, 6, 0, 0);
            xuperProfile.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            hints.SetToolTip(xuperProfile, "Select the XuperTV package already installed on this phone.");
            panel.Controls.Add(xuperProfile, 1, 2);
            return panel;
        }

        private Control BuildWholePhone()
        {
            TableLayoutPanel panel = Grid(1, new Padding(0, 6, 0, 0));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            panel.Controls.Add(Words("Everything on your phone, live", 15F, true), 0, 0);
            panel.Controls.Add(Words("See and control the phone's own screen: home, camera, settings and every app.\n\n" +
                "What you do here happens on the phone. Your notifications and messages will be visible on this PC.", 10.5F, false), 0, 1);
            return panel;
        }

        private void DrawApp(object sender, DrawItemEventArgs args)
        {
            if (args.Index < 0) return;
            InstalledApp app = (InstalledApp)appList.Items[args.Index];
            Graphics g = args.Graphics;
            float s = Theme.Scale;
            Rectangle row = args.Bounds;
            using (SolidBrush paper = new SolidBrush(Color.White)) g.FillRectangle(paper, row);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if ((args.State & DrawItemState.Selected) != 0)
                Theme.Fill(g, appList.Enabled ? Theme.Yolk : Theme.YolkPale, new RectangleF(row.X + s, row.Y + s, row.Width - 2 * s, row.Height - 2 * s), 8 * s);
            Color ink = appList.Enabled ? Theme.Ink : Theme.Muted;
            const TextFormatFlags Format = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            int left = row.X + (int)(10 * s), width = row.Right - (int)(8 * s) - left, name = app.HasName ? width * 55 / 100 : width;
            TextRenderer.DrawText(g, app.Name, appFont, new Rectangle(left, row.Y, name, row.Height), ink, Format);
            if (app.HasName)
                TextRenderer.DrawText(g, app.Package, packageHelp.Font, new Rectangle(left + name, row.Y, width - name, row.Height),
                    (args.State & DrawItemState.Selected) != 0 ? ink : Theme.Muted, Format | TextFormatFlags.Right);
        }

        private Control BuildOptions()
        {
            TableLayoutPanel grid = Grid(2, new Padding(0, 10, 0, 0));
            for (int i = 0; i < 2; i++)
            {
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            }
            grid.Controls.Add(fullscreen, 0, 0);
            grid.Controls.Add(audio, 1, 0);
            grid.Controls.Add(screenOff, 0, 1);
            grid.Controls.Add(restart, 1, 1);
            hints.SetToolTip(fullscreen, "F12 enters fullscreen and Esc leaves it at any time.");
            hints.SetToolTip(screenOff, "Turn off the physical phone panel while you use it from here.");
            hints.SetToolTip(restart, "Force-stop the selected app before launching it so the new display scale takes effect. Unsaved app work may be lost.");
            hints.SetToolTip(audio, "Includes everything the phone plays. Audio availability depends on Android and the app.");
            return grid;
        }

        private Control BuildActions()
        {
            TableLayoutPanel bar = Grid(2, new Padding(28, 12, 28, 10));
            bar.BackColor = Color.White;
            bar.Paint += delegate(object sender, PaintEventArgs args) {
                using (Pen pen = new Pen(Theme.Border)) args.Graphics.DrawLine(pen, 0, 0, bar.Width, 0);
            };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 188));
            bar.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
            bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Style(statusTitle, 11F, true);
            Style(statusDetail, 9F, false);
            bar.Controls.Add(statusTitle, 0, 0);
            bar.Controls.Add(statusDetail, 0, 1);
            SetUpButton(startSession, "&Start USB session");
            startSession.Margin = new Padding(16, 7, 0, 7);
            bar.Controls.Add(startSession, 1, 0);
            bar.SetRowSpan(startSession, 2);
            return bar;
        }

        private static TableLayoutPanel Grid(int columns, Padding padding)
        {
            return new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = columns, Margin = Padding.Empty, Padding = padding };
        }

        private static Label Words(string text, float size, bool strong)
        {
            Label label = new Label { Text = text };
            Style(label, size, strong);
            return label;
        }

        private static void Style(Label label, float size, bool strong)
        {
            label.Dock = DockStyle.Fill;
            label.Margin = Padding.Empty;
            label.UseMnemonic = false;
            label.ForeColor = strong ? Theme.Ink : Theme.Muted;
            label.Font = strong ? Theme.Strong(size) : Theme.Text(size);
            label.AccessibleRole = AccessibleRole.StaticText;
        }

        private static void Style(LinkLabel link, string text)
        {
            link.Text = text;
            link.LinkColor = link.VisitedLinkColor = Theme.Screen;
            link.ActiveLinkColor = Theme.Ink;
            link.AutoSize = true;
            link.Margin = Padding.Empty;
        }

        private static void SetUpButton(Button button, string text)
        {
            button.Text = text;
            button.Dock = DockStyle.Fill;
            button.Margin = Padding.Empty;
        }

        private void WireEvents()
        {
            Load += delegate {
                Rectangle workArea = Screen.FromControl(this).WorkingArea;
                int availableWidth = Math.Max(320, workArea.Width - 32);
                int availableHeight = Math.Max(320, workArea.Height - 32);
                MinimumSize = new Size(Math.Min(MinimumSize.Width, availableWidth), Math.Min(MinimumSize.Height, availableHeight));
                if (Width > availableWidth || Height > availableHeight)
                {
                    Size = new Size(Math.Min(Width, availableWidth), Math.Min(Height, availableHeight));
                    Location = new Point(workArea.Left + (workArea.Width - Width) / 2, workArea.Top + (workArea.Height - Height) / 2);
                }
            };
            Shown += async delegate {
                watcher.Start();
                if (runtime.IsReady) await RefreshDevicesAsync(false);
            };
            watcher.Tick += async delegate { await WatchDevicesAsync(); };
            prepare.Click += async delegate { await PrepareAsync(); };
            refresh.Click += async delegate { await RefreshDevicesAsync(true); };
            listApps.Click += async delegate { await ListAppsAsync(); };
            startSession.Click += async delegate { await StartSessionAsync(); };
            devices.SelectedIndexChanged += async delegate {
                if (updating) return;
                KeepPackagesFor(SelectedDevice);
                UpdateControls();
                ApplyIdleStatus();
                await ListAppsOnceAsync();
            };
            modes.Changed += delegate {
                appView.Visible = !modes.SecondPicked;
                phoneView.Visible = modes.SecondPicked;
                AppPicked();
            };
            appSearch.TextChanged += delegate {
                if (updating) return;
                // Typing picks the best match; clearing the search keeps the app already picked.
                ShowApps(appSearch.Text.Trim().Length == 0 ? PickedPackage : null);
                AppPicked();
            };
            appSearch.KeyDown += delegate(object sender, KeyEventArgs args) {
                int step = args.KeyCode == Keys.Down ? 1 : args.KeyCode == Keys.Up ? -1 : 0;
                if (step == 0 || appList.Items.Count == 0) return;
                appList.SelectedIndex = Math.Max(0, Math.Min(appList.Items.Count - 1, appList.SelectedIndex + step));
                args.Handled = true;
            };
            appList.SelectedIndexChanged += delegate { if (!updating) AppPicked(); };
            xuperProfile.LinkClicked += delegate { appSearch.Text = XuperPackage; };
            driverHelp.LinkClicked += delegate {
                try { Process.Start(DriverHelpUrl); }
                catch (System.ComponentModel.Win32Exception) { SetStatus("Could not open the browser", DriverHelpUrl, true); }
            };
            FormClosing += delegate {
                closing = true;
                watcher.Stop();
                lifetime.Cancel();
                // The independent controller owns scrcpy until its window is closed.
                if (session != null)
                {
                    session.Exited -= SessionExited;
                    session.Dispose();
                    session = null;
                }
            };
            FormClosed += delegate { hints.Dispose(); watcher.Dispose(); appFont.Dispose(); };
        }

        // On Windows 11 the title bar takes the colour of the stage.
        protected override void OnHandleCreated(EventArgs args)
        {
            base.OnHandleCreated(args);
            const int CaptionColor = 35, TextColor = 36;
            int yolk = ColorTranslator.ToWin32(Theme.Yolk), ink = ColorTranslator.ToWin32(Theme.Ink);
            try
            {
                DwmSetWindowAttribute(Handle, CaptionColor, ref yolk, 4);
                DwmSetWindowAttribute(Handle, TextColor, ref ink, 4);
            }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wide, string text);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string type, string title);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        protected override void WndProc(ref Message message)
        {
            const int DeviceChange = 0x0219;
            if (message.Msg == DeviceChange) usbChanged = true;
            base.WndProc(ref message);
        }

        private async Task PrepareAsync()
        {
            if (busy || runtime.IsReady) return;
            busy = preparing = true;
            progress.Value = 0;
            UpdateControls();
            SetStatus("Preparing components", "Downloading and verifying the official scrcpy release. This may take a moment.", false);
            try
            {
                Progress<int> report = new Progress<int>(delegate(int value) {
                    if (closing) return;
                    progress.Value = Math.Max(0, Math.Min(100, value));
                    runtimeDetail.Text = "Downloading and checking components: " + progress.Value + "%";
                });
                await runtime.EnsureAsync(report, lifetime.Token);
                if (closing) return;
                progress.Value = 100;
                SetStatus("Components ready", "Connect an Android phone with a USB data cable.", false);
            }
            catch (OperationCanceledException) { if (!closing) SetStatus("Preparation cancelled", "Select Prepare components to try again.", false); }
            catch (Exception error) { ShowFailure("Could not prepare components", error); }
            finally
            {
                busy = preparing = false;
                UpdateControls();
            }
            if (!closing && runtime.IsReady) await RefreshDevicesAsync(false);
        }

        private async Task RefreshDevicesAsync(bool restartSilentServer)
        {
            if (closing || busy || !runtime.IsReady || session != null) return;
            busy = true;
            UpdateControls();
            SetStatus("Looking for USB devices", "Unlock the phone and accept its USB debugging prompt if it appears.", false);
            try
            {
                AdbService adb = new AdbService(runtime.AdbPath);
                UsbScan scan = await adb.ScanAsync(lifetime.Token);
                UsbFinding found = await ExplainAsync(scan);
                if (restartSilentServer && scan.AdbListIsEmpty && found == UsbFinding.AdbSilent)
                {
                    // Windows sees a working debugging interface but ADB lists nothing at all: its server is stuck.
                    await adb.StopServerAsync(lifetime.Token);
                    scan = await adb.ScanAsync(lifetime.Token);
                    found = await ExplainAsync(scan);
                }
                if (closing) return;
                finding = found;
                scanFailed = false;
                ShowDevices(scan.Devices, SelectedSerial);
                ApplyIdleStatus();
            }
            catch (OperationCanceledException) { }
            catch (Exception error) { scanFailed = true; ShowFailure("Could not refresh devices", error); }
            finally { busy = false; UpdateControls(); }
            await ListAppsOnceAsync();
        }

        // Fills the list when a phone becomes ready; a failure waits for the user or for a reconnection.
        private async Task ListAppsOnceAsync()
        {
            if (SelectedDevice == null || !SelectedDevice.IsReady) appsRequested = false;
            else if (!appsRequested && apps.Count == 0) await ListAppsAsync();
        }

        // Follows cable and permission changes without disabling the controls or taking focus.
        private async Task WatchDevicesAsync()
        {
            UsbDevice selected = SelectedDevice;
            bool settled = selected != null && selected.IsReady && !usbChanged;
            if (closing || busy || watching || settled || session != null || !runtime.IsReady ||
                devices.DroppedDown || WindowState == FormWindowState.Minimized) return;
            watching = true;
            bool explain = usbChanged;
            usbChanged = false;
            try
            {
                UsbScan scan = await new AdbService(runtime.AdbPath).ScanAsync(lifetime.Token);
                UsbFinding found = explain || scan.Devices.Count > 0 || scan.HasWireless ? await ExplainAsync(scan) : finding;
                if (closing || busy || session != null) return;
                bool changed = scanFailed || found != finding || !SameDevices(scan.Devices, shown);
                finding = found;
                scanFailed = false;
                if (!changed) return;
                ShowDevices(scan.Devices, SelectedSerial);
                UpdateControls();
                ApplyIdleStatus();
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                if (busy || session != null) return;
                scanFailed = true;
                ShowFailure("Could not refresh devices", error);
            }
            finally { watching = false; }
            await ListAppsOnceAsync();
        }

        private static async Task<UsbFinding> ExplainAsync(UsbScan scan)
        {
            if (scan.Devices.Count > 0) return UsbFinding.Unknown;
            UsbFinding found = await Task.Run((Func<UsbFinding>)UsbDiagnosis.Run);
            // A phone paired over Wi-Fi may also be charging from this PC with USB debugging off.
            return scan.HasWireless && found != UsbFinding.DriverProblem ? UsbFinding.WirelessOnly : found;
        }

        private static bool SameDevices(List<UsbDevice> left, List<UsbDevice> right)
        {
            if (left.Count != right.Count) return false;
            for (int i = 0; i < left.Count; i++)
                if (left[i].Serial != right[i].Serial || left[i].State != right[i].State || left[i].Transport != right[i].Transport) return false;
            return true;
        }

        private void ShowDevices(List<UsbDevice> found, string previous)
        {
            updating = true;
            try
            {
                shown = found;
                devices.Items.Clear();
                foreach (UsbDevice device in found) devices.Items.Add(device);
                if (found.Count == 0) devices.Items.Add(NoPhoneItem);
                int selected = found.FindIndex(device => String.Equals(device.Serial, previous, StringComparison.Ordinal));
                if (selected < 0) selected = found.FindIndex(device => device.IsReady);
                devices.SelectedIndex = Math.Max(0, selected);
                KeepPackagesFor(SelectedDevice);
            }
            finally { updating = false; }
        }

        // A loose cable must not erase the app already chosen; another phone must.
        private void KeepPackagesFor(UsbDevice device)
        {
            if (device == null || device.Serial == packagesSerial) return;
            packagesSerial = device.Serial;
            appsRequested = false;
            ClearPackages();
        }

        private async Task ListAppsAsync()
        {
            UsbDevice device = SelectedDevice;
            if (closing || busy || device == null || !device.IsReady || session != null) return;
            appsRequested = true;
            busy = true;
            UpdateControls();
            SetStatus("Reading installed apps", "This can take a few seconds. Keep the phone unlocked and connected.", false);
            try
            {
                List<InstalledApp> found = await new AdbService(runtime.AdbPath).ListAppsAsync(device.Serial, runtime.ScrcpyPath, lifetime.Token);
                if (closing) return;
                apps = found;
                xuperProfile.Visible = found.Any(app => app.Package == XuperPackage);
                ShowApps(PickedPackage);
                ApplyIdleStatus();
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                usbChanged = true; // Check again whether the phone shown is still there.
                ShowFailure("Could not list apps", error);
            }
            finally { busy = false; UpdateControls(); }
        }

        private async Task StartSessionAsync()
        {
            UsbDevice device = SelectedDevice;
            if (closing || busy || session != null || device == null || !device.IsReady || !runtime.IsReady) return;
            LaunchOptions options = new LaunchOptions {
                PackageName = modes.SecondPicked ? null : PickedPackage, Title = PickedName, Fullscreen = fullscreen.Checked,
                ScreenOff = screenOff.Checked, Audio = audio.Checked, RestartApp = restart.Checked && !modes.SecondPicked
            };
            busy = true;
            UpdateControls();
            SetStatus("Checking your phone", "The window opens in a moment. Keep the phone unlocked.", false);
            try
            {
                SessionDetails details = await new AdbService(runtime.AdbPath).ReadSessionDetailsAsync(device.Serial, options.PackageName, lifetime.Token);
                if (closing) return;
                string controller = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AppBridgeControls.exe");
                if (!File.Exists(controller))
                    throw new InvalidOperationException("AppBridgeControls.exe is missing. Reinstall " + Brand.Name + " or extract the complete portable ZIP.");
                List<string> arguments = BuildSessionArguments(device.Serial, options, details.Display);
                arguments.Insert(0, runtime.ScrcpyPath);
                Process player = new Process();
                player.StartInfo = new ProcessStartInfo(controller, WindowsArguments.Join(arguments)) {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = runtime.ToolsDirectory
                };
                AdbService.UseLocalServer(player.StartInfo);
                player.StartInfo.EnvironmentVariables["ADB"] = runtime.AdbPath;
                string icons = Brand.PrepareSessionIcons(runtime.ToolsDirectory);
                if (icons != null) player.StartInfo.EnvironmentVariables["SCRCPY_ICON_DIR"] = icons;
                player.EnableRaisingEvents = true;
                player.Exited += SessionExited;
                session = player;
                try
                {
                    if (!player.Start()) throw new InvalidOperationException("The session controller could not start. Try again.");
                }
                catch
                {
                    session = null;
                    player.Exited -= SessionExited;
                    player.Dispose();
                    throw;
                }
                SetStatus("Opening " + options.Title, "F12 enters fullscreen and Esc leaves it. Close its window to come back here.", false);
                deviceHelp.Text = "Android API " + details.ApiLevel + (details.Display == null ? ", showing the phone's own screen" : ", virtual display " + details.Display.ToScrcpyValue());
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                usbChanged = true;
                ShowFailure("Could not start the session", error);
            }
            finally { busy = false; UpdateControls(); }
            if (session != null) await GiveWayAsync(session, SessionTitle(options));
        }

        private static string SessionTitle(LaunchOptions options) { return options.Title + " - " + Brand.Name; }

        // One window at a time: this one leaves when the session's appears and returns when it closes.
        private async Task GiveWayAsync(Process player, string title)
        {
            IntPtr window;
            do
            {
                await Task.Delay(100);
                if (closing || !Object.ReferenceEquals(session, player)) return;
                window = FindWindow(null, title);
            } while (window == IntPtr.Zero || !IsWindowVisible(window));
            if (GetForegroundWindow() == Handle) SetForegroundWindow(window);
            Hide();
        }

        private void ComeBack()
        {
            if (Visible) return;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            // Windows may refuse to activate a window from the background; this still puts it in front.
            TopMost = true;
            TopMost = false;
            Activate();
        }

        private static List<string> BuildSessionArguments(string serial, LaunchOptions options, DisplayMetrics display)
        {
            List<string> arguments = new List<string> {
                "--serial=" + serial,
                "--stay-awake", "--keep-active",
                "--max-size=1920", "--max-fps=30", "--video-bit-rate=6M",
                "--background-color=000000",
                "--window-title=" + SessionTitle(options)
            };
            // Without a display of its own, scrcpy shows the phone's screen.
            if (options.PackageName != null)
            {
                arguments.Add("--new-display=" + display.ToScrcpyValue());
                arguments.Add("--start-app=" + (options.RestartApp ? "+" : "") + options.PackageName);
                arguments.Add("--no-vd-system-decorations");
            }
            if (options.Fullscreen) arguments.Add("--fullscreen");
            if (options.ScreenOff) arguments.Add("--turn-screen-off");
            arguments.Add(options.Audio ? "--audio-source=output" : "--no-audio");
            return arguments;
        }

        private void SessionExited(object sender, EventArgs args)
        {
            Process player = (Process)sender;
            int code;
            try { code = player.ExitCode; }
            catch (InvalidOperationException) { return; }
            if (closing || !IsHandleCreated) return;
            try
            {
                BeginInvoke((Action)delegate {
                    if (closing || !Object.ReferenceEquals(session, player)) return;
                    session = null;
                    player.Exited -= SessionExited;
                    player.Dispose();
                    UpdateControls();
                    ComeBack();
                    if (code == 0)
                        SetStatus("Session closed", "Choose what to show next.", false);
                    else if (code == 2) // scrcpy's exit code for a lost device connection.
                        SetStatus("Phone disconnected", "Check the USB cable, unlock the phone and start a new session.", true);
                    else
                        SetStatus("Session failed", "The session controller showed the reason. App and device compatibility varies in this beta.", true);
                });
            }
            catch (InvalidOperationException) { }
        }

        private UsbDevice SelectedDevice { get { return devices.SelectedItem as UsbDevice; } }
        private string SelectedSerial { get { return SelectedDevice == null ? packagesSerial : SelectedDevice.Serial; } }

        private InstalledApp PickedApp { get { return appList.SelectedItem as InstalledApp; } }
        // A package ID typed in full works even when the phone did not list it.
        private string PickedPackage
        {
            get
            {
                if (PickedApp != null) return PickedApp.Package;
                string typed = appSearch.Text.Trim();
                return AdbService.IsPackageName(typed) ? typed : "";
            }
        }
        private string PickedName { get { return modes.SecondPicked ? "Whole phone" : PickedApp != null ? PickedApp.Name : PickedPackage; } }

        private void AppPicked()
        {
            UpdateControls();
            if (!busy && session == null) ApplyIdleStatus();
        }

        private void ClearPackages()
        {
            bool wasUpdating = updating;
            updating = true;
            try
            {
                apps = new List<InstalledApp>();
                appSearch.Text = "";
                xuperProfile.Visible = false;
                ShowApps(null);
            }
            finally { updating = wasUpdating; }
        }

        private void ShowApps(string keep)
        {
            string text = appSearch.Text.Trim();
            List<InstalledApp> found = AppCatalog.Find(apps, text);
            int selected = found.FindIndex(app => app.Package == keep);
            if (selected < 0 && text.Length > 0 && found.Count > 0) selected = 0;
            bool wasUpdating = updating;
            updating = true;
            appList.BeginUpdate();
            try
            {
                appList.Items.Clear();
                appList.Items.AddRange(found.ToArray());
                appList.SelectedIndex = selected;
            }
            finally { appList.EndUpdate(); updating = wasUpdating; }

            if (apps.Count == 0) packageHelp.Text = "Your apps are listed when the phone is ready.";
            else if (found.Count == 0) packageHelp.Text = "No app matches. Apps in Secure Folder or a work profile are not listed.";
            else if (text.Length > 0) packageHelp.Text = found.Count == 1 ? "1 match." : found.Count + " matches.";
            else if (!apps.Any(app => app.HasName)) packageHelp.Text = "Names could not be read. Select Reload apps to try again.";
            else packageHelp.Text = apps.Count(app => !app.IsSystem) + " apps you installed, then " + apps.Count(app => app.IsSystem) + " from the system.";
        }

        private void UpdateControls()
        {
            if (closing) return;
            bool ready = runtime.IsReady;
            bool idle = !busy && session == null;
            UsbDevice device = SelectedDevice;
            bool usable = ready && device != null && device.IsReady;
            bool named = modes.SecondPicked || PickedPackage.Length > 0;
            setup.Visible = !ready;
            body.Visible = ready;
            prepare.Enabled = idle && !ready;
            prepare.Text = preparing ? "Preparing..." : "&Prepare components";
            progress.Visible = preparing;
            if (!preparing)
                runtimeDetail.Text = Brand.Name + " uses scrcpy to show your phone. It is downloaded once from its official release and checked before use.";
            devices.Enabled = idle && ready && shown.Count > 0;
            refresh.Enabled = idle && ready;
            appSearch.Enabled = appList.Enabled = idle && usable;
            listApps.Enabled = idle && usable;
            xuperProfile.Enabled = idle && usable;
            modes.Enabled = fullscreen.Enabled = screenOff.Enabled = audio.Enabled = idle;
            restart.Enabled = idle && !modes.SecondPicked;
            startSession.Enabled = idle && usable && named;
            startSession.Text = session != null ? "Session running" : busy && !preparing ? "Please wait..." : "&Start USB session";
            driverHelp.Visible = ready && device == null && finding == UsbFinding.DriverProblem;
            if (session == null) deviceHelp.Text = PhoneHint(device);

            stage.Mood = session != null ? Mood.Happy : busy ? Mood.Working : !ready ? Mood.Searching : usable ? named ? Mood.Eager : Mood.Awake
                : device != null || finding == UsbFinding.DebuggingOff || finding == UsbFinding.DriverProblem || finding == UsbFinding.AdbSilent ? Mood.Worried : Mood.Searching;
            stage.SetLink(0, ready ? LinkState.Done : preparing ? LinkState.Next : LinkState.Blocked, ready ? "Ready" : preparing ? "Preparing" : "Not prepared");
            UpdatePhoneLinks(ready, device);
            stage.SetLink(3, !usable ? LinkState.Waiting : named ? LinkState.Done : LinkState.Next,
                named ? PickedName : usable ? "Choose an app" : "");
        }

        private void UpdatePhoneLinks(bool ready, UsbDevice device)
        {
            LinkState cable = LinkState.Done, debugging = LinkState.Blocked;
            string cableDetail = "Connected", debuggingDetail;
            if (!ready) { cable = debugging = LinkState.Waiting; cableDetail = debuggingDetail = ""; }
            else if (device != null)
            {
                cableDetail = device.Model;
                debuggingDetail = device.IsReady ? "Allowed" : device.StateLabel;
                if (device.IsReady) debugging = LinkState.Done;
            }
            else if (finding == UsbFinding.DebuggingOff) debuggingDetail = "Turned off";
            else if (finding == UsbFinding.DriverProblem) debuggingDetail = "Driver missing";
            else if (finding == UsbFinding.AdbSilent) debuggingDetail = "No answer";
            else
            {
                cable = LinkState.Blocked;
                cableDetail = finding == UsbFinding.WirelessOnly ? "Only Wi-Fi found" : "No phone detected";
                debugging = LinkState.Waiting;
                debuggingDetail = "";
            }
            stage.SetLink(1, cable, cableDetail);
            stage.SetLink(2, debugging, debuggingDetail);
        }

        private string PhoneHint(UsbDevice device)
        {
            if (device != null)
            {
                if (device.IsReady) return "Connected by USB. Ctrl+C and Ctrl+V copy and paste between the phone and this PC.";
                switch (device.State)
                {
                    case "unauthorized": return "Unlock the phone and accept \"Allow USB debugging\". If the prompt does not appear, unplug the cable and connect it again.";
                    case "authorizing":
                    case "connecting": return "The phone is connecting. Unlock it and accept the prompt if it appears.";
                    case "offline": return "The phone does not respond. Unlock it, then unplug the cable and connect it again.";
                    default: return "The phone is in a special mode. Restart it normally, then connect it again.";
                }
            }
            switch (finding)
            {
                case UsbFinding.NothingSeen:
                    return "Windows does not see a phone. Unlock it, then try another cable, because some only charge, or another USB port.";
                case UsbFinding.DebuggingOff:
                    return "Windows sees a device, but USB debugging is off. On the phone, open Settings > Developer options and turn it on. To show that menu, tap Build number 7 times in About phone.";
                case UsbFinding.DriverProblem:
                    return "USB debugging is on, but Windows has no working driver for this phone. Install the manufacturer's USB driver, then connect the phone again.";
                case UsbFinding.AdbSilent:
                    return "Windows sees the phone, but ADB does not. Close other Android tools, unplug the cable, connect it again and select Refresh devices.";
                case UsbFinding.WirelessOnly:
                    return "A phone is connected over Wi-Fi debugging, but this app only uses USB. Connect a data cable and turn on USB debugging.";
                default:
                    return "Connect the phone with a data cable, unlock it and turn on USB debugging.";
            }
        }

        private void ApplyIdleStatus()
        {
            if (closing || session != null) return;
            UsbDevice device = SelectedDevice;
            if (!runtime.IsReady)
                SetStatus("Prepare the components to begin", "This one-time download gives the app the tools it needs to reach your phone.", false);
            else if (device == null)
                SetStatus("Waiting for your phone", "It appears by itself once it is connected. The message under the phone list says what to check.", false);
            else if (!device.IsReady)
                SetStatus("Your phone needs attention", "The message under the phone list says what to do. This window updates by itself.", false);
            else if (modes.SecondPicked)
                SetStatus("Ready to start", "Your phone's screen takes the place of this window. Close it to come back here.", false);
            else if (PickedPackage.Length == 0)
                SetStatus("Choose an app", "Type part of its name or pick it from the list.", false);
            else
                SetStatus("Ready to start", PickedName + " takes the place of this window. Close it to come back here.", false);
        }

        private void SetStatus(string title, string detail, bool error)
        {
            if (closing) return;
            statusTitle.Text = title;
            statusTitle.ForeColor = error ? Theme.Error : Theme.Ink;
            statusDetail.Text = detail;
            statusDetail.ForeColor = error ? Theme.Error : Theme.Muted;
            statusTitle.AccessibleName = title;
            statusDetail.AccessibleName = detail;
            hints.SetToolTip(statusDetail, detail);
        }

        private void ShowFailure(string title, Exception error)
        {
            if (closing) return;
            // Device serials and raw ADB output are deliberately never surfaced or persisted.
            string message = error is System.ComponentModel.Win32Exception
                ? "A required component could not start. Check that the complete app and its prepared components are available."
                : error.Message;
            SetStatus(title, message, true);
            hints.SetToolTip(statusDetail, message);
        }
    }
}
