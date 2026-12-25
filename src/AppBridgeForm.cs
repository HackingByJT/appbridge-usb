using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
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
        private readonly Button prepare = new Button();
        private readonly Button refresh = new Button();
        private readonly Button listApps = new Button();
        private readonly Button startSession = new Button();
        private readonly LinkLabel xuperProfile = new LinkLabel();
        private readonly LinkLabel driverHelp = new LinkLabel();
        private readonly Label runtimeDetail = new Label();
        private readonly Label deviceHelp = new Label();
        private readonly Label packageHelp = new Label();
        private readonly Label statusTitle = new Label();
        private readonly Label statusDetail = new Label();
        private readonly ProgressBar progress = new ProgressBar();
        private readonly CheckBox fullscreen = new CheckBox();
        private readonly CheckBox screenOff = new CheckBox();
        private readonly CheckBox audio = new CheckBox();
        private readonly CheckBox restart = new CheckBox();
        private readonly ToolTip hints = new ToolTip();
        private readonly System.Windows.Forms.Timer watcher = new System.Windows.Forms.Timer { Interval = 3000 };
        private BridgeStrip bridge;
        private Control setup, body;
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
            Text = "AppBridge USB";
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point);
            ForeColor = Theme.Ink;
            BackColor = Theme.Canvas;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(940, 692);
            MinimumSize = new Size(820, 560);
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
            Panel scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Canvas };
            Controls.Add(scroll);
            TableLayoutPanel root = Grid(1, new Padding(24, 16, 24, 8));
            root.Dock = DockStyle.Top;
            root.AutoSize = true;
            root.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            AddRow(root, BuildHeader(), 52);
            bridge = new BridgeStrip(Font.FontFamily.Name) { Dock = DockStyle.Fill, Margin = Padding.Empty };
            AddRow(root, bridge, 104);
            setup = BuildSetup();
            AddRow(root, setup, 0);
            body = BuildBody();
            AddRow(root, body, 0);
            scroll.Controls.Add(root);
            Controls.Add(BuildActions());
        }

        private Control BuildHeader()
        {
            TableLayoutPanel header = Grid(3, Padding.Empty);
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 50));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            header.Controls.Add(new BridgeMark { Size = new Size(36, 36), Margin = new Padding(0, 2, 0, 0) }, 0, 0);
            Label title = Words("AppBridge USB", 17F, true);
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Margin = new Padding(0, 0, 0, 12);
            header.Controls.Add(title, 1, 0);
            Label version = Words("0.1.0 beta", 8.75F, false);
            version.TextAlign = ContentAlignment.MiddleRight;
            version.Margin = new Padding(0, 0, 0, 12);
            header.Controls.Add(version, 2, 0);
            return header;
        }

        // Only visible until the components are ready.
        private Control BuildSetup()
        {
            TableLayoutPanel card = Card(new Padding(0, 12, 0, 0));
            card.AutoSize = true;
            card.ColumnCount = 2;
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 14));
            Style(runtimeDetail, 9F, false);
            runtimeDetail.TextAlign = ContentAlignment.MiddleLeft;
            card.Controls.Add(runtimeDetail, 0, 0);
            StyleButton(prepare, "&Prepare components", true);
            prepare.AccessibleName = "Prepare components";
            prepare.Margin = new Padding(12, 0, 0, 0);
            card.Controls.Add(prepare, 1, 0);
            progress.Dock = DockStyle.Fill;
            progress.Margin = new Padding(0, 8, 0, 0);
            progress.AccessibleName = "Component preparation progress";
            card.Controls.Add(progress, 0, 1);
            card.SetColumnSpan(progress, 2);
            hints.SetToolTip(prepare, "Download scrcpy 5.0.1 from its official release and verify its SHA-256 checksum.");
            return card;
        }

        private Control BuildBody()
        {
            TableLayoutPanel panel = Grid(2, Padding.Empty);
            panel.Margin = new Padding(0, 12, 0, 0);
            panel.AutoSize = true;
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 392));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            TableLayoutPanel inputs = Grid(1, Padding.Empty);
            inputs.Margin = new Padding(0, 0, 12, 0);
            inputs.RowStyles.Add(new RowStyle(SizeType.Absolute, 148));
            inputs.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            inputs.Controls.Add(BuildDevice(), 0, 0);
            inputs.Controls.Add(BuildPackage(), 0, 1);
            panel.Controls.Add(inputs, 0, 0);
            panel.Controls.Add(BuildOptions(), 1, 0);
            return panel;
        }

        private Control BuildDevice()
        {
            devices.DropDownStyle = ComboBoxStyle.DropDownList;
            devices.AccessibleName = "USB device";
            StyleButton(refresh, "&Refresh devices", false);
            Style(driverHelp, "Get the USB driver");
            driverHelp.Visible = false;
            hints.SetToolTip(driverHelp, "Open Android's list of manufacturer USB drivers in your browser.");
            return InputCard("Phone", devices, refresh, deviceHelp, driverHelp, new Padding(0, 0, 0, 12));
        }

        private Control BuildPackage()
        {
            appSearch.MaxLength = 255;
            appSearch.AccessibleName = "Find an app by name";
            appList.AccessibleName = "Installed apps";
            appList.IntegralHeight = false;
            appList.BorderStyle = BorderStyle.FixedSingle;
            appList.DrawMode = DrawMode.OwnerDrawFixed;
            appList.ItemHeight = Font.Height + 6;
            appList.DrawItem += DrawApp;
            StyleButton(listApps, "&List apps", false);
            Style(xuperProfile, "Use XuperTV");
            xuperProfile.Visible = false;
            hints.SetToolTip(xuperProfile, "Select the XuperTV package already installed on this phone.");
            hints.SetToolTip(listApps, "Read the list of apps from the phone again.");

            TableLayoutPanel card = Card(Padding.Empty);
            AddInput(card, "Find an app by name", appSearch, listApps);
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            appList.Dock = DockStyle.Fill;
            appList.Margin = new Padding(0, 4, 0, 0);
            AddWide(card, appList, 2);
            Style(packageHelp, 9F, false);
            packageHelp.Margin = new Padding(0, 6, 8, 0);
            card.Controls.Add(packageHelp, 0, 3);
            xuperProfile.Margin = new Padding(0, 6, 0, 0);
            xuperProfile.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            card.Controls.Add(xuperProfile, 1, 3);
            return card;
        }

        private void DrawApp(object sender, DrawItemEventArgs args)
        {
            args.DrawBackground();
            if (args.Index < 0) return;
            InstalledApp app = (InstalledApp)appList.Items[args.Index];
            bool selected = (args.State & DrawItemState.Selected) != 0;
            Color ink = selected ? args.ForeColor : appList.Enabled ? Theme.Ink : Theme.Muted;
            const TextFormatFlags Format = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            Rectangle row = args.Bounds;
            int name = app.HasName ? row.Width / 2 : row.Width;
            TextRenderer.DrawText(args.Graphics, app.Name, appList.Font, new Rectangle(row.X, row.Y, name, row.Height), ink, Format);
            if (app.HasName)
                TextRenderer.DrawText(args.Graphics, app.Package, packageHelp.Font, new Rectangle(row.X + name, row.Y, row.Width - name, row.Height),
                    selected ? ink : Theme.Muted, Format);
            args.DrawFocusRectangle();
        }

        private static Control InputCard(string title, ComboBox input, Button button, Label help, LinkLabel link, Padding margin)
        {
            TableLayoutPanel card = Card(margin);
            AddInput(card, title, input, button);
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Style(help, 9F, false);
            help.Margin = new Padding(0, 6, 0, 0);
            AddWide(card, help, 2);
            AddWide(card, link, 3);
            return card;
        }

        // The title row, then a field with its button.
        private static void AddInput(TableLayoutPanel card, string title, Control input, Button button)
        {
            card.ColumnCount = 2;
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            AddWide(card, Words(title, 11F, true), 0);
            input.Dock = DockStyle.Fill;
            input.Margin = new Padding(0, 3, 8, 3);
            card.Controls.Add(input, 0, 1);
            button.Margin = new Padding(0, 1, 0, 1);
            card.Controls.Add(button, 1, 1);
        }

        private Control BuildOptions()
        {
            TableLayoutPanel card = Card(Padding.Empty);
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            for (int i = 0; i < 4; i++) card.RowStyles.Add(new RowStyle(SizeType.Absolute, 29));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            AddWide(card, Words("Session options", 11F, true), 0);
            StyleOption(fullscreen, "&Fullscreen", true);
            StyleOption(screenOff, "Turn phone screen &off", true);
            StyleOption(audio, "Forward device &audio", true);
            StyleOption(restart, "R&estart app to apply scale", false);
            AddWide(card, fullscreen, 1);
            AddWide(card, screenOff, 2);
            AddWide(card, audio, 3);
            AddWide(card, restart, 4);
            Label audioHint = Words("Audio includes everything the phone plays, not only this app.", 9F, false);
            audioHint.Margin = new Padding(0, 8, 0, 0);
            AddWide(card, audioHint, 5);
            Label keys = Words("While the app is open:\nF12 enters fullscreen.\nEsc returns to a window.\nClose the window to finish.", 9F, false);
            keys.TextAlign = ContentAlignment.BottomLeft;
            AddWide(card, keys, 6);
            hints.SetToolTip(screenOff, "Turn off the physical phone panel while the virtual display stays active.");
            hints.SetToolTip(restart, "Force-stop the selected app before launching it so the new display scale takes effect. Unsaved app work may be lost.");
            hints.SetToolTip(audio, "Audio availability depends on Android and the app.");
            return card;
        }

        private Control BuildActions()
        {
            TableLayoutPanel bar = Grid(2, new Padding(24, 14, 24, 14));
            bar.Dock = DockStyle.Bottom;
            bar.Height = 92;
            bar.BackColor = Color.White;
            bar.Paint += delegate(object sender, PaintEventArgs args) {
                using (Pen pen = new Pen(Theme.Border)) args.Graphics.DrawLine(pen, 0, 0, bar.Width, 0);
            };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 206));
            bar.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
            bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Style(statusTitle, 11F, true);
            Style(statusDetail, 9F, false);
            bar.Controls.Add(statusTitle, 0, 0);
            bar.Controls.Add(statusDetail, 0, 1);
            StyleButton(startSession, "&Start USB session", true);
            startSession.Margin = new Padding(16, 6, 0, 6);
            bar.Controls.Add(startSession, 1, 0);
            bar.SetRowSpan(startSession, 2);
            return bar;
        }

        private static TableLayoutPanel Grid(int columns, Padding padding)
        {
            return new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = columns, Margin = Padding.Empty, Padding = padding };
        }

        private static TableLayoutPanel Card(Padding margin)
        {
            TableLayoutPanel card = Grid(1, new Padding(16, 12, 16, 12));
            card.Margin = margin;
            card.BackColor = Color.White;
            card.Paint += delegate(object sender, PaintEventArgs args) {
                using (Pen pen = new Pen(Theme.Border))
                    args.Graphics.DrawRectangle(pen, 0, 0, card.ClientSize.Width - 1, card.ClientSize.Height - 1);
            };
            card.Resize += delegate { card.Invalidate(); };
            return card;
        }

        // A height of 0 lets the row follow its content and collapse when that is hidden.
        private static void AddRow(TableLayoutPanel grid, Control control, int height)
        {
            grid.RowStyles.Add(height == 0 ? new RowStyle(SizeType.AutoSize) : new RowStyle(SizeType.Absolute, height));
            grid.Controls.Add(control, 0, grid.RowStyles.Count - 1);
        }

        private static void AddWide(TableLayoutPanel grid, Control control, int row)
        {
            grid.Controls.Add(control, 0, row);
            grid.SetColumnSpan(control, grid.ColumnCount);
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
            label.Font = new Font(strong ? "Segoe UI Semibold" : "Segoe UI", size);
            label.AccessibleRole = AccessibleRole.StaticText;
        }

        private static void Style(LinkLabel link, string text)
        {
            link.Text = text;
            link.LinkColor = link.VisitedLinkColor = Theme.Accent;
            link.ActiveLinkColor = Theme.Ink;
            link.AutoSize = true;
            link.Margin = Padding.Empty;
        }

        private static void StyleButton(Button button, string text, bool primary)
        {
            button.Text = text;
            button.Dock = DockStyle.Fill;
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.Cursor = Cursors.Hand;
            // Windows draws disabled text in dark grey, unreadable on the accent colour.
            EventHandler paint = delegate {
                bool filled = primary && button.Enabled;
                button.BackColor = filled ? Theme.Accent : button.Enabled ? Color.White : Theme.Canvas;
                button.ForeColor = filled ? Color.White : Theme.Ink;
                button.FlatAppearance.BorderColor = filled ? Theme.Accent : Theme.Border;
            };
            button.EnabledChanged += paint;
            paint(button, EventArgs.Empty);
        }

        private static void StyleOption(CheckBox option, string text, bool selected)
        {
            option.Text = text;
            option.Checked = selected;
            option.Dock = DockStyle.Fill;
            option.Margin = Padding.Empty;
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
            FormClosed += delegate { hints.Dispose(); watcher.Dispose(); };
        }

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
                PackageName = PickedPackage, Fullscreen = fullscreen.Checked,
                ScreenOff = screenOff.Checked, Audio = audio.Checked, RestartApp = restart.Checked
            };
            busy = true;
            UpdateControls();
            SetStatus("Checking your phone and app", "Reading the current display size and density for the virtual display.", false);
            try
            {
                SessionDetails details = await new AdbService(runtime.AdbPath).ReadSessionDetailsAsync(device.Serial, options.PackageName, lifetime.Token);
                if (closing) return;
                string controller = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AppBridgeControls.exe");
                if (!File.Exists(controller))
                    throw new InvalidOperationException("AppBridgeControls.exe is missing. Reinstall AppBridge USB or extract the complete portable ZIP.");
                List<string> arguments = BuildSessionArguments(device.Serial, options, details.Display);
                arguments.Insert(0, runtime.ScrcpyPath);
                Process player = new Process();
                player.StartInfo = new ProcessStartInfo(controller, WindowsArguments.Join(arguments)) {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = runtime.ToolsDirectory
                };
                AdbService.UseLocalServer(player.StartInfo);
                player.StartInfo.EnvironmentVariables["ADB"] = runtime.AdbPath;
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
                SetStatus("Session running", "F12 enters fullscreen. Esc returns to a window. Close the session window to finish.", false);
                deviceHelp.Text = "Android API " + details.ApiLevel + ", virtual display " + details.Display.ToScrcpyValue();
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                usbChanged = true;
                ShowFailure("Could not start the session", error);
            }
            finally { busy = false; UpdateControls(); }
        }

        private static List<string> BuildSessionArguments(string serial, LaunchOptions options, DisplayMetrics display)
        {
            List<string> arguments = new List<string> {
                "--serial=" + serial,
                "--new-display=" + display.ToScrcpyValue(),
                "--start-app=" + (options.RestartApp ? "+" : "") + options.PackageName,
                "--no-vd-system-decorations", "--stay-awake", "--keep-active",
                "--max-size=1920", "--max-fps=30", "--video-bit-rate=6M",
                "--no-clipboard-autosync", "--background-color=000000",
                "--window-title=AppBridge USB"
            };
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
                    if (code == 0)
                        SetStatus("Session closed", "Your USB session has finished. You can start another session when ready.", false);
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
        private string PickedName { get { return PickedApp != null ? PickedApp.Name : PickedPackage; } }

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
            else if (!apps.Any(app => app.HasName)) packageHelp.Text = "Names could not be read. Select List apps to try again.";
            else packageHelp.Text = apps.Count(app => !app.IsSystem) + " apps you installed, then " + apps.Count(app => app.IsSystem) + " from the system.";
        }

        private void UpdateControls()
        {
            if (closing) return;
            bool ready = runtime.IsReady;
            bool idle = !busy && session == null;
            UsbDevice device = SelectedDevice;
            bool usable = ready && device != null && device.IsReady;
            bool named = PickedPackage.Length > 0;
            setup.Visible = !ready;
            body.Visible = ready;
            prepare.Enabled = idle && !ready;
            prepare.Text = preparing ? "Preparing..." : "&Prepare components";
            progress.Visible = preparing;
            if (!preparing)
                runtimeDetail.Text = "Download scrcpy 5.0.1 once from its official release. AppBridge USB checks the file before using it.";
            devices.Enabled = idle && ready && shown.Count > 0;
            refresh.Enabled = idle && ready;
            appSearch.Enabled = appList.Enabled = idle && usable;
            listApps.Enabled = idle && usable;
            xuperProfile.Enabled = idle && usable;
            fullscreen.Enabled = screenOff.Enabled = audio.Enabled = restart.Enabled = idle;
            startSession.Enabled = idle && usable && named;
            startSession.Text = session != null ? "Session running" : busy && !preparing ? "Please wait..." : "&Start USB session";
            driverHelp.Visible = ready && device == null && finding == UsbFinding.DriverProblem;
            if (session == null) deviceHelp.Text = PhoneHint(device);

            bridge.SetLink(0, ready ? LinkState.Done : preparing ? LinkState.Next : LinkState.Blocked, ready ? "Ready" : preparing ? "Preparing" : "Not prepared");
            UpdatePhoneLinks(ready, device);
            bridge.SetLink(3, !usable ? LinkState.Waiting : named ? LinkState.Done : LinkState.Next,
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
            bridge.SetLink(1, cable, cableDetail);
            bridge.SetLink(2, debugging, debuggingDetail);
        }

        private string PhoneHint(UsbDevice device)
        {
            if (device != null)
            {
                if (device.IsReady) return "Connected by USB. This beta needs Android 12 or newer.";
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
                SetStatus("Waiting for your phone", "It appears here by itself once it is connected. The Phone section shows what to check.", false);
            else if (!device.IsReady)
                SetStatus("Your phone needs attention", "The Phone section shows what to do. This window updates by itself.", false);
            else if (PickedPackage.Length == 0)
                SetStatus("Choose an app", "Type part of its name or pick it from the list.", false);
            else
                SetStatus("Ready to start", PickedName + " will open in its own window.", false);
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

        private sealed class BridgeMark : Control
        {
            internal BridgeMark()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                AccessibleRole = AccessibleRole.Graphic;
                AccessibleName = "AppBridge USB";
            }

            protected override void OnPaint(PaintEventArgs args)
            {
                base.OnPaint(args);
                float scale = Math.Min(Width, Height) / 48F;
                args.Graphics.ScaleTransform(scale, scale);
                args.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (SolidBrush background = new SolidBrush(Theme.Accent)) args.Graphics.FillRectangle(background, 0, 0, 48, 48);
                using (Pen pen = new Pen(Color.White, 2))
                {
                    args.Graphics.DrawRectangle(pen, 10, 10, 14, 28);
                    args.Graphics.DrawRectangle(pen, 28, 15, 11, 18);
                    args.Graphics.DrawLine(pen, 24, 24, 28, 24);
                    args.Graphics.DrawLine(pen, 14, 33, 20, 33);
                }
            }
        }
    }
}
