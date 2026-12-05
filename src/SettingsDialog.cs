using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net;
using System.Windows.Forms;

namespace VernierDNS
{
    public class SettingsDialog : Form
    {
        private AppSettings _settings;
        private List<DnsProvider> _workingCustom;

        private readonly Font _fontBase = new Font("Segoe UI", 9.5f);
        private readonly Font _fontSection = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        private readonly Font _fontLabel = new Font("Segoe UI", 8.5f);
        private readonly Font _fontMono = new Font("Consolas", 9.2f);

        private RoundedPanel _pnlBehavior;
        private RoundedPanel _pnlCustom;
        private ThemedCheckBox _chkRescanNetwork;
        private ThemedCheckBox _chkIpv6;
        private ThemedCheckBox _chkStartWindows;
        private ThemedCheckBox _chkStartMinimized;
        private ThemedCheckBox _chkMinimizeToTray;

        private ListBox _lstCustom;
        private TextBox _txtName;
        private TextBox _txtPrimary;
        private TextBox _txtSecondary;
        private TextBox _txtDoh;
        private ThemedComboBox _cmbCategory;
        private ModernButton _btnAdd;
        private ModernButton _btnRemove;
        private ModernButton _btnSave;
        private ModernButton _btnCancel;

        public SettingsDialog(AppSettings settings)
        {
            _settings = settings;
            _workingCustom = new List<DnsProvider>();
            if (settings.CustomProviders != null)
            {
                for (int i = 0; i < settings.CustomProviders.Count; i++)
                {
                    DnsProvider p = settings.CustomProviders[i];
                    _workingCustom.Add(new DnsProvider(
                        p.Id, p.Name, p.PrimaryIPv4, p.SecondaryIPv4,
                        p.PrimaryIPv6, p.SecondaryIPv6, p.DohTemplate,
                        p.Categories, p.Description, p.NoLogs, p.Dnssec, true));
                }
            }

            InitializeUi();
            LoadValues();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DarkTheme.EnableDarkTitleBar(Handle);
            DarkTheme.ApplyControlDarkChrome(_lstCustom);
            DarkTheme.ApplyControlDarkChrome(_txtName);
            DarkTheme.ApplyControlDarkChrome(_txtPrimary);
            DarkTheme.ApplyControlDarkChrome(_txtSecondary);
            DarkTheme.ApplyControlDarkChrome(_txtDoh);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _fontBase.Dispose();
                _fontSection.Dispose();
                _fontLabel.Dispose();
                _fontMono.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeUi()
        {
            Text = "VernierDNS: Settings and Custom DNS";
            ClientSize = new Size(650, 578);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            BackColor = DarkTheme.BgRoot;
            ForeColor = DarkTheme.TextPrimary;
            Font = _fontBase;

            Label lblBehavior = new Label();
            lblBehavior.Text = "Automation and system behavior";
            lblBehavior.UseMnemonic = false;
            lblBehavior.Font = _fontSection;
            lblBehavior.ForeColor = DarkTheme.AccentTextOnSurface;
            lblBehavior.Location = new Point(20, 16);
            lblBehavior.AutoSize = true;
            Controls.Add(lblBehavior);

            _pnlBehavior = new RoundedPanel();
            _pnlBehavior.Location = new Point(20, 44);
            _pnlBehavior.Size = new Size(610, 158);
            _pnlBehavior.BackColor = DarkTheme.BgCard;
            _pnlBehavior.BorderColor = DarkTheme.BorderSubtle;
            Controls.Add(_pnlBehavior);

            _chkRescanNetwork = CreateCheck("Auto-rescan on Wi-Fi / Ethernet network change", 14, 12, 0,
                "Auto-rescan on network change", "Automatically benchmark DNS servers after network interface changes.");
            _chkIpv6 = CreateCheck("Also configure IPv6 DNS servers (when available)", 14, 40, 1,
                "Configure IPv6 DNS servers", "Apply provider IPv6 DNS addresses alongside IPv4.");
            _chkStartWindows = CreateCheck("Start with Windows (Task Scheduler, elevated)", 14, 68, 2,
                "Start with Windows", "Register an elevated scheduled task to launch VernierDNS at sign-in.");
            _chkStartMinimized = CreateCheck("Start minimized to System Tray", 14, 96, 3,
                "Start minimized to tray", "Hide the main window into the system tray on startup.");
            _chkMinimizeToTray = CreateCheck("Minimize to System Tray instead of closing window", 14, 124, 4,
                "Minimize to tray on close", "Keep VernierDNS running in the tray when clicking the window close button.");

            _pnlBehavior.Controls.Add(_chkRescanNetwork);
            _pnlBehavior.Controls.Add(_chkIpv6);
            _pnlBehavior.Controls.Add(_chkStartWindows);
            _pnlBehavior.Controls.Add(_chkStartMinimized);
            _pnlBehavior.Controls.Add(_chkMinimizeToTray);

            Label lblCustom = new Label();
            lblCustom.Text = "Custom DNS servers";
            lblCustom.UseMnemonic = false;
            lblCustom.Font = _fontSection;
            lblCustom.ForeColor = DarkTheme.AccentTextOnSurface;
            lblCustom.Location = new Point(20, 214);
            lblCustom.AutoSize = true;
            Controls.Add(lblCustom);

            _pnlCustom = new RoundedPanel();
            _pnlCustom.Location = new Point(20, 242);
            _pnlCustom.Size = new Size(610, 260);
            _pnlCustom.BackColor = DarkTheme.BgCard;
            _pnlCustom.BorderColor = DarkTheme.BorderSubtle;
            Controls.Add(_pnlCustom);

            _lstCustom = new ListBox();
            _lstCustom.Location = new Point(14, 14);
            _lstCustom.Size = new Size(258, 188);
            _lstCustom.BackColor = DarkTheme.BgCardAlt;
            _lstCustom.ForeColor = DarkTheme.TextPrimary;
            _lstCustom.BorderStyle = BorderStyle.FixedSingle;
            _lstCustom.Font = _fontBase;
            _lstCustom.TabIndex = 5;
            _lstCustom.AccessibleName = "Custom DNS servers list";
            _lstCustom.AccessibleDescription = "Saved user-defined DNS servers.";
            _lstCustom.SelectedIndexChanged += delegate { UpdateRemoveButtonState(); };
            _pnlCustom.Controls.Add(_lstCustom);

            _btnRemove = new ModernButton();
            _btnRemove.Text = "Remove Selected";
            _btnRemove.Location = new Point(14, 210);
            _btnRemove.Size = new Size(258, 34);
            _btnRemove.NormalBackColor = DarkTheme.BgCardAlt;
            _btnRemove.HoverBackColor = DarkTheme.BgHover;
            _btnRemove.BorderColor = DarkTheme.Border;
            _btnRemove.ForeColor = DarkTheme.Danger;
            _btnRemove.TabIndex = 6;
            _btnRemove.AccessibleName = "Remove Selected Custom DNS";
            _btnRemove.AccessibleDescription = "Removes the highlighted custom DNS server from the list.";
            _btnRemove.Click += OnRemoveClick;
            _pnlCustom.Controls.Add(_btnRemove);

            int rx = 290;
            _pnlCustom.Controls.Add(MakeFieldLabel("Provider Name", rx, 12));
            _txtName = MakeTextBox(rx, 32, 304, 7, "Provider Name", "Display name for the custom DNS server.");
            _pnlCustom.Controls.Add(_txtName);

            _pnlCustom.Controls.Add(MakeFieldLabel("Primary IPv4 (required)", rx, 62));
            _txtPrimary = MakeTextBox(rx, 82, 145, 8, "Primary IPv4", "Primary IPv4 address for the custom DNS server.");
            _txtPrimary.Font = _fontMono;
            _pnlCustom.Controls.Add(_txtPrimary);

            _pnlCustom.Controls.Add(MakeFieldLabel("Secondary IPv4", rx + 159, 62));
            _txtSecondary = MakeTextBox(rx + 159, 82, 145, 9, "Secondary IPv4", "Optional secondary IPv4 address.");
            _txtSecondary.Font = _fontMono;
            _pnlCustom.Controls.Add(_txtSecondary);

            _pnlCustom.Controls.Add(MakeFieldLabel("DoH Template URL (optional)", rx, 112));
            _txtDoh = MakeTextBox(rx, 132, 304, 10, "DoH Template URL", "Optional HTTPS DNS-over-HTTPS template URL.");
            _txtDoh.Font = _fontMono;
            _pnlCustom.Controls.Add(_txtDoh);

            _pnlCustom.Controls.Add(MakeFieldLabel("Category", rx, 162));
            _cmbCategory = new ThemedComboBox();
            _cmbCategory.Location = new Point(rx, 182);
            _cmbCategory.Size = new Size(180, 28);
            _cmbCategory.Items.AddRange(new object[] { "Unfiltered", "AdBlocking", "Security", "Privacy", "Family" });
            _cmbCategory.SelectedIndex = 0;
            _cmbCategory.TabIndex = 11;
            _cmbCategory.AccessibleName = "Custom DNS Category";
            _cmbCategory.AccessibleDescription = "Filter category assigned to this custom DNS server.";
            _pnlCustom.Controls.Add(_cmbCategory);

            _btnAdd = new ModernButton();
            _btnAdd.Text = "Add Server";
            _btnAdd.Location = new Point(rx + 190, 180);
            _btnAdd.Size = new Size(114, 32);
            _btnAdd.NormalBackColor = DarkTheme.BgCardAlt;
            _btnAdd.HoverBackColor = DarkTheme.BgHover;
            _btnAdd.BorderColor = DarkTheme.Border;
            _btnAdd.ForeColor = DarkTheme.TextPrimary;
            _btnAdd.TabIndex = 12;
            _btnAdd.AccessibleName = "Add Server";
            _btnAdd.AccessibleDescription = "Validates and adds the custom DNS server to the list.";
            _btnAdd.Click += OnAddClick;
            _pnlCustom.Controls.Add(_btnAdd);

            _btnCancel = new ModernButton();
            _btnCancel.Text = "Cancel";
            _btnCancel.Location = new Point(408, 520);
            _btnCancel.Size = new Size(100, 36);
            _btnCancel.NormalBackColor = DarkTheme.BgCardAlt;
            _btnCancel.HoverBackColor = DarkTheme.BgHover;
            _btnCancel.BorderColor = DarkTheme.Border;
            _btnCancel.ForeColor = DarkTheme.TextPrimary;
            _btnCancel.TabIndex = 13;
            _btnCancel.AccessibleName = "Cancel";
            _btnCancel.AccessibleDescription = "Closes settings without saving changes.";
            _btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(_btnCancel);

            _btnSave = new ModernButton();
            _btnSave.Text = "Save Settings";
            _btnSave.Location = new Point(518, 520);
            _btnSave.Size = new Size(112, 36);
            _btnSave.IsAccentButton = true;
            _btnSave.NormalBackColor = DarkTheme.Accent;
            _btnSave.HoverBackColor = DarkTheme.AccentHover;
            _btnSave.BorderColor = DarkTheme.Accent;
            _btnSave.ForeColor = DarkTheme.AccentText;
            _btnSave.TabIndex = 14;
            _btnSave.AccessibleName = "Save Settings";
            _btnSave.AccessibleDescription = "Saves settings and closes the dialog.";
            _btnSave.Click += OnSaveClick;
            Controls.Add(_btnSave);

            CancelButton = _btnCancel;
        }

        private ThemedCheckBox CreateCheck(string text, int x, int y, int tabIndex, string accessibleName, string accessibleDesc)
        {
            ThemedCheckBox chk = new ThemedCheckBox();
            chk.Text = text;
            chk.Location = new Point(x, y);
            chk.Size = new Size(570, 24);
            chk.ForeColor = DarkTheme.TextPrimary;
            chk.TabIndex = tabIndex;
            chk.AccessibleName = accessibleName;
            chk.AccessibleDescription = accessibleDesc;
            return chk;
        }

        private Label MakeFieldLabel(string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.UseMnemonic = false;
            lbl.Location = new Point(x, y);
            lbl.AutoSize = true;
            lbl.ForeColor = DarkTheme.TextSecondary;
            lbl.Font = _fontLabel;
            return lbl;
        }

        private TextBox MakeTextBox(int x, int y, int width, int tabIndex, string accessibleName, string accessibleDesc)
        {
            TextBox tb = new TextBox();
            tb.Location = new Point(x, y);
            tb.Size = new Size(width, 24);
            tb.TabIndex = tabIndex;
            tb.AccessibleName = accessibleName;
            tb.AccessibleDescription = accessibleDesc;
            DarkTheme.StyleTextBox(tb);
            return tb;
        }

        private void LoadValues()
        {
            _chkRescanNetwork.Checked = _settings.RescanOnNetworkChange;
            _chkIpv6.Checked = _settings.ConfigureIpv6;
            _chkStartWindows.Checked = _settings.StartWithWindows || NetworkDnsManager.IsStartWithWindowsEnabled();
            _chkStartMinimized.Checked = _settings.StartMinimizedToTray;
            _chkMinimizeToTray.Checked = _settings.MinimizeToTrayOnClose;
            RefreshCustomList();
        }

        private void RefreshCustomList()
        {
            _lstCustom.Items.Clear();
            for (int i = 0; i < _workingCustom.Count; i++)
            {
                DnsProvider p = _workingCustom[i];
                _lstCustom.Items.Add(string.Format("{0} ({1})", p.Name, p.GetIpDisplay()));
            }
            UpdateRemoveButtonState();
        }

        private void UpdateRemoveButtonState()
        {
            _btnRemove.Enabled = _lstCustom.SelectedIndex >= 0 && _lstCustom.SelectedIndex < _workingCustom.Count;
        }

        private void OnAddClick(object sender, EventArgs e)
        {
            string name = (_txtName.Text ?? "").Trim();
            string primary = (_txtPrimary.Text ?? "").Trim();
            string secondary = (_txtSecondary.Text ?? "").Trim();
            string doh = (_txtDoh.Text ?? "").Trim();

            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show(this, "Please enter a provider name.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtName.Focus();
                return;
            }

            IPAddress ip1;
            if (!IPAddress.TryParse(primary, out ip1) || ip1.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            {
                MessageBox.Show(this, "Please enter a valid IPv4 address for Primary IPv4.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtPrimary.Focus();
                return;
            }

            if (!string.IsNullOrEmpty(secondary))
            {
                IPAddress ip2;
                if (!IPAddress.TryParse(secondary, out ip2) || ip2.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
                {
                    MessageBox.Show(this, "Secondary IPv4 is invalid.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _txtSecondary.Focus();
                    return;
                }
            }

            if (!string.IsNullOrEmpty(doh) && !doh.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "DoH URL must start with https://", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtDoh.Focus();
                return;
            }

            DnsCategory cat = DnsCategory.Unfiltered;
            string catName = _cmbCategory.SelectedItem != null ? _cmbCategory.SelectedItem.ToString() : "Unfiltered";
            if (catName == "AdBlocking") cat = DnsCategory.AdBlocking;
            else if (catName == "Security") cat = DnsCategory.Security;
            else if (catName == "Privacy") cat = DnsCategory.Privacy;
            else if (catName == "Family") cat = DnsCategory.Family;

            DnsProvider custom = new DnsProvider(
                "custom-" + Guid.NewGuid().ToString("N").Substring(0, 8),
                name,
                primary,
                secondary,
                "",
                "",
                doh,
                cat,
                "User-defined custom DNS server.",
                false,
                true,
                true);

            _workingCustom.Add(custom);
            RefreshCustomList();

            _txtName.Text = "";
            _txtPrimary.Text = "";
            _txtSecondary.Text = "";
            _txtDoh.Text = "";
            _txtName.Focus();
        }

        private void OnRemoveClick(object sender, EventArgs e)
        {
            int idx = _lstCustom.SelectedIndex;
            if (idx >= 0 && idx < _workingCustom.Count)
            {
                _workingCustom.RemoveAt(idx);
                RefreshCustomList();
            }
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            _settings.RescanOnNetworkChange = _chkRescanNetwork.Checked;
            _settings.ConfigureIpv6 = _chkIpv6.Checked;
            _settings.StartMinimizedToTray = _chkStartMinimized.Checked;
            _settings.MinimizeToTrayOnClose = _chkMinimizeToTray.Checked;
            _settings.CustomProviders = _workingCustom;

            bool wantStartup = _chkStartWindows.Checked;
            if (wantStartup != _settings.StartWithWindows)
            {
                bool ok = NetworkDnsManager.SetStartWithWindows(wantStartup, Application.ExecutablePath);
                if (!ok && wantStartup)
                {
                    MessageBox.Show(this,
                        "Could not register Windows startup task. Make sure VernierDNS is running as Administrator.",
                        "Startup Task", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                else
                {
                    _settings.StartWithWindows = wantStartup;
                }
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
