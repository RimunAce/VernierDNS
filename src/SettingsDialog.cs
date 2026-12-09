using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace VernierDNS
{
    public class SettingsDialog : Form
    {
        private readonly AppSettings _settings;
        private readonly NetworkContext _currentContext;

        private AppSettings _workingBase;
        private List<string> _workingFailoverIds;
        private List<string> _workingDisabledIds;
        private List<NetworkProfileRule> _workingProfiles;
        private List<DnsProvider> _workingCustom;
        private List<AdapterInfo> _availableAdapters;
        private bool _suppressUiEvents;
        private int _activeTabIndex;

        private readonly Font _fontBase = new Font("Segoe UI", 9.2f);
        private readonly Font _fontSection = new Font("Segoe UI", 10.0f, FontStyle.Bold);
        private readonly Font _fontLabel = new Font("Segoe UI", 8.5f);
        private readonly Font _fontSmallBold = new Font("Segoe UI", 8.8f, FontStyle.Bold);
        private readonly Font _fontMono = new Font("Consolas", 9.0f);

        // Top Tab Strip & Pages
        private Panel _pnlTabs;
        private ModernButton[] _tabButtons;
        private Panel[] _tabPages;

        // Tab 1: Policy & Failover
        private ThemedComboBox _cmbSwitchMode;
        private Label _lblSwitchModeDesc;
        private ListBox _lstFailoverChain;
        private ThemedComboBox _cmbChainAdd;
        private ModernButton _btnChainAdd;
        private ModernButton _btnChainUp;
        private ModernButton _btnChainDown;
        private ModernButton _btnChainRemove;
        private ThemedCheckBox _chkRecoverToPrimary;
        private ThemedCheckBox _chkPauseOnVpn;
        private ThemedCheckBox _chkPauseOnCaptive;
        private ThemedCheckBox _chkNotifyFailover;
        private ThemedCheckBox _chkNotifyHijack;
        private TextBox _txtJitterWeight;
        private TextBox _txtLossPenalty;
        private TextBox _txtMaxLoss;
        private ThemedCheckBox _chkRequireDoh;
        private ThemedCheckBox _chkRequireNoLogs;
        private ThemedCheckBox _chkRequireDnssec;

        // Tab 2: Network Profiles
        private Label _lblDetectedNetwork;
        private ModernButton _btnCaptureNetwork;
        private ListBox _lstProfiles;
        private ModernButton _btnProfileDelete;
        private TextBox _txtProfileName;
        private TextBox _txtProfileSsid;
        private ThemedComboBox _cmbProfileAdapter;
        private ThemedComboBox _cmbProfileAction;
        private ThemedComboBox _cmbProfilePinned;
        private ThemedComboBox _cmbProfileCategory;
        private ThemedCheckBox _chkProfileUseDoh;
        private ThemedCheckBox _chkProfileEnableDoh;
        private ThemedCheckBox _chkProfileUseIpv6;
        private ThemedCheckBox _chkProfileEnableIpv6;
        private ModernButton _btnProfileAdd;
        private ModernButton _btnProfileUpdate;
        private ModernButton _btnProfileClear;

        // Tab 3: Benchmark & Probes
        private ThemedComboBox _cmbTransportMode;
        private ThemedComboBox _cmbQueriesPerDomain;
        private TextBox _txtTimeoutMs;
        private TextBox _txtMaxConcurrency;
        private ThemedCheckBox _chkIncludeUncached;
        private ThemedCheckBox _chkVerifyDnssec;
        private TextBox _txtCustomDomains;
        private Label _lblPoolCount;
        private ModernButton _btnPoolEnableAll;
        private ModernButton _btnPoolDisableAll;
        private ProviderChecklistBox _lstProviderPool;

        // Tab 4: Custom DNS & System
        private ThemedCheckBox _chkIpv6;
        private ThemedCheckBox _chkEnableDoh;
        private ThemedCheckBox _chkRescanNetwork;
        private ThemedCheckBox _chkStartWindows;
        private ThemedCheckBox _chkStartMinimized;
        private ThemedCheckBox _chkMinimizeToTray;
        private ModernButton _btnImportJson;
        private ModernButton _btnExportJson;
        private ModernButton _btnResetDefaults;
        private ListBox _lstCustom;
        private ModernButton _btnCustomRemove;
        private TextBox _txtCustomName;
        private ThemedComboBox _cmbCustomCategory;
        private TextBox _txtCustomPrimaryV4;
        private TextBox _txtCustomSecondaryV4;
        private TextBox _txtCustomPrimaryV6;
        private TextBox _txtCustomSecondaryV6;
        private TextBox _txtCustomDoh;
        private ModernButton _btnCustomAdd;
        private ModernButton _btnCustomUpdate;
        private ModernButton _btnCustomClear;

        // Footer
        private ModernButton _btnCancel;
        private ModernButton _btnSave;

        public SettingsDialog(AppSettings settings) : this(settings, null)
        {
        }

        public SettingsDialog(AppSettings settings, NetworkContext currentContext)
        {
            _settings = settings != null ? settings : new AppSettings();
            _currentContext = currentContext;

            InitializeWorkingCopies(_settings);
            InitializeUi();
            LoadFromWorkingState();
            SelectTab(0);
        }

        private void InitializeWorkingCopies(AppSettings source)
        {
            AppSettings sanitized = SettingsStore.Sanitize(CloneSettingsShallow(source));
            _workingBase = sanitized;
            _workingFailoverIds = new List<string>(sanitized.FailoverChainIds);
            _workingDisabledIds = new List<string>(sanitized.DisabledProviderIds);
            _workingProfiles = CloneProfiles(sanitized.NetworkProfiles);
            _workingCustom = CloneProviders(sanitized.CustomProviders);
            _availableAdapters = LoadAdapterListSafe();
        }

        private static AppSettings CloneSettingsShallow(AppSettings s)
        {
            AppSettings copy = new AppSettings();
            if (s == null)
            {
                return copy;
            }
            copy.SelectedAdapterId = s.SelectedAdapterId;
            copy.CategoryFilter = s.CategoryFilter;
            copy.AutoSwitchEnabled = s.AutoSwitchEnabled;
            copy.ScanIntervalMinutes = s.ScanIntervalMinutes;
            copy.SwitchThresholdMs = s.SwitchThresholdMs;
            copy.RescanOnNetworkChange = s.RescanOnNetworkChange;
            copy.EnableDoh = s.EnableDoh;
            copy.ConfigureIpv6 = s.ConfigureIpv6;
            copy.StartWithWindows = s.StartWithWindows;
            copy.StartMinimizedToTray = s.StartMinimizedToTray;
            copy.MinimizeToTrayOnClose = s.MinimizeToTrayOnClose;
            copy.ThemeMode = s.ThemeMode;
            copy.SwitchMode = s.SwitchMode;
            copy.RecoverToPrimary = s.RecoverToPrimary;
            copy.PauseOnVpn = s.PauseOnVpn;
            copy.PauseOnCaptivePortal = s.PauseOnCaptivePortal;
            copy.NotifyOnFailover = s.NotifyOnFailover;
            copy.NotifyOnHijack = s.NotifyOnHijack;

            copy.FailoverChainIds = s.FailoverChainIds != null ? new List<string>(s.FailoverChainIds) : new List<string>();
            copy.DisabledProviderIds = s.DisabledProviderIds != null ? new List<string>(s.DisabledProviderIds) : new List<string>();
            copy.CustomProviders = CloneProviders(s.CustomProviders);
            copy.NetworkProfiles = CloneProfiles(s.NetworkProfiles);

            copy.Scoring = new ScoringProfile();
            if (s.Scoring != null)
            {
                copy.Scoring.JitterWeight = s.Scoring.JitterWeight;
                copy.Scoring.LossPenaltyWeight = s.Scoring.LossPenaltyWeight;
                copy.Scoring.HijackPenalty = s.Scoring.HijackPenalty;
                copy.Scoring.MaxAllowedLossPct = s.Scoring.MaxAllowedLossPct;
                copy.Scoring.RequireDoh = s.Scoring.RequireDoh;
                copy.Scoring.RequireNoLogs = s.Scoring.RequireNoLogs;
                copy.Scoring.RequireDnssec = s.Scoring.RequireDnssec;
            }

            copy.Benchmark = new BenchmarkConfig();
            if (s.Benchmark != null)
            {
                copy.Benchmark.TransportMode = s.Benchmark.TransportMode;
                copy.Benchmark.CustomDomains = s.Benchmark.CustomDomains != null ? new List<string>(s.Benchmark.CustomDomains) : new List<string>();
                copy.Benchmark.QueriesPerDomain = s.Benchmark.QueriesPerDomain;
                copy.Benchmark.TimeoutMs = s.Benchmark.TimeoutMs;
                copy.Benchmark.IncludeUncachedProbe = s.Benchmark.IncludeUncachedProbe;
                copy.Benchmark.VerifyDnssec = s.Benchmark.VerifyDnssec;
                copy.Benchmark.MaxConcurrency = s.Benchmark.MaxConcurrency;
            }

            return copy;
        }

        private static List<DnsProvider> CloneProviders(List<DnsProvider> list)
        {
            List<DnsProvider> result = new List<DnsProvider>();
            if (list == null)
            {
                return result;
            }
            for (int i = 0; i < list.Count; i++)
            {
                DnsProvider p = list[i];
                if (p != null)
                {
                    result.Add(new DnsProvider(
                        p.Id, p.Name, p.PrimaryIPv4, p.SecondaryIPv4,
                        p.PrimaryIPv6, p.SecondaryIPv6, p.DohTemplate,
                        p.Categories, p.Description, p.NoLogs, p.Dnssec, p.IsCustom));
                }
            }
            return result;
        }

        private static List<NetworkProfileRule> CloneProfiles(List<NetworkProfileRule> list)
        {
            List<NetworkProfileRule> result = new List<NetworkProfileRule>();
            if (list == null)
            {
                return result;
            }
            for (int i = 0; i < list.Count; i++)
            {
                NetworkProfileRule r = list[i];
                if (r != null)
                {
                    NetworkProfileRule clone = new NetworkProfileRule();
                    clone.Id = r.Id ?? "";
                    clone.Name = r.Name ?? "";
                    clone.MatchSsid = r.MatchSsid ?? "";
                    clone.MatchAdapterId = r.MatchAdapterId ?? "";
                    clone.Action = r.Action;
                    clone.PinnedProviderId = r.PinnedProviderId ?? "";
                    clone.CategoryFilterOverride = r.CategoryFilterOverride ?? "";
                    clone.UseCustomDohOverride = r.UseCustomDohOverride;
                    clone.EnableDohOverride = r.EnableDohOverride;
                    clone.UseCustomIpv6Override = r.UseCustomIpv6Override;
                    clone.ConfigureIpv6Override = r.ConfigureIpv6Override;
                    result.Add(clone);
                }
            }
            return result;
        }

        private static List<AdapterInfo> LoadAdapterListSafe()
        {
            try
            {
                return NetworkDnsManager.GetAdapters(true);
            }
            catch
            {
                return new List<AdapterInfo>();
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DarkTheme.EnableDarkTitleBar(Handle);
            ApplyDarkChromeRecursive(this);
        }

        private static void ApplyDarkChromeRecursive(Control parent)
        {
            if (parent == null)
            {
                return;
            }
            for (int i = 0; i < parent.Controls.Count; i++)
            {
                Control child = parent.Controls[i];
                if (child is ListBox || child is TextBox)
                {
                    if (child.IsHandleCreated)
                    {
                        DarkTheme.ApplyControlDarkChrome(child);
                    }
                }
                if (child.HasChildren)
                {
                    ApplyDarkChromeRecursive(child);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _fontBase.Dispose();
                _fontSection.Dispose();
                _fontLabel.Dispose();
                _fontSmallBold.Dispose();
                _fontMono.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.D1) || keyData == (Keys.Control | Keys.NumPad1))
            {
                SelectTab(0);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D2) || keyData == (Keys.Control | Keys.NumPad2))
            {
                SelectTab(1);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D3) || keyData == (Keys.Control | Keys.NumPad3))
            {
                SelectTab(2);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D4) || keyData == (Keys.Control | Keys.NumPad4))
            {
                SelectTab(3);
                return true;
            }
            if (keyData == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void InitializeUi()
        {
            Text = "VernierDNS: Policy, Profiles & Settings";
            ClientSize = new Size(748, 608);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            BackColor = DarkTheme.BgRoot;
            ForeColor = DarkTheme.TextPrimary;
            Font = _fontBase;

            // 4-Tab Precision Instrument Navigation Strip
            _pnlTabs = new Panel();
            _pnlTabs.Location = new Point(18, 12);
            _pnlTabs.Size = new Size(712, 34);
            _pnlTabs.BackColor = DarkTheme.BgRoot;
            _pnlTabs.TabIndex = 0;
            Controls.Add(_pnlTabs);

            string[] tabTitles = new string[]
            {
                "Policy & Failover",
                "Network Profiles",
                "Benchmark & Probes",
                "Custom DNS & System"
            };
            string[] tabDescs = new string[]
            {
                "Configure switch policy, ordered failover chain, safety pauses, and scoring weights (Ctrl+1).",
                "Manage per-SSID and per-adapter DNS rules (Ctrl+2).",
                "Configure benchmark transport, custom domains, probe limits, and active provider pool (Ctrl+3).",
                "Manage custom DNS servers, IPv6, DoH, startup, and JSON import/export (Ctrl+4)."
            };

            _tabButtons = new ModernButton[4];
            _tabPages = new Panel[4];

            for (int i = 0; i < 4; i++)
            {
                int tabIndexLocal = i;
                ModernButton btn = new ModernButton();
                btn.Text = tabTitles[i];
                btn.Location = new Point(i * 180, 1);
                btn.Size = new Size(172, 32);
                btn.Font = _fontSmallBold;
                btn.TabIndex = i;
                btn.AccessibleName = tabTitles[i];
                btn.AccessibleDescription = tabDescs[i];
                btn.Click += delegate { SelectTab(tabIndexLocal); };
                _pnlTabs.Controls.Add(btn);
                _tabButtons[i] = btn;

                Panel page = new Panel();
                page.Location = new Point(18, 54);
                page.Size = new Size(712, 492);
                page.BackColor = DarkTheme.BgRoot;
                page.Visible = false;
                page.TabIndex = i + 1;
                Controls.Add(page);
                _tabPages[i] = page;
            }

            BuildTabPolicy(_tabPages[0]);
            BuildTabProfiles(_tabPages[1]);
            BuildTabBenchmark(_tabPages[2]);
            BuildTabSystem(_tabPages[3]);

            // Footer
            Label lblShortcutHint = new Label();
            lblShortcutHint.Text = "Ctrl+1..4: Switch Tabs   |   Enter: Save   |   Esc: Cancel";
            lblShortcutHint.UseMnemonic = false;
            lblShortcutHint.Font = _fontLabel;
            lblShortcutHint.ForeColor = DarkTheme.TextMuted;
            lblShortcutHint.Location = new Point(18, 566);
            lblShortcutHint.AutoSize = true;
            Controls.Add(lblShortcutHint);

            _btnCancel = MakeSecondaryButton("Cancel", 516, 558, 100, 36, 10,
                "Cancel", "Closes settings without saving changes.");
            _btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(_btnCancel);

            _btnSave = new ModernButton();
            _btnSave.Text = "Save Settings";
            _btnSave.Location = new Point(624, 558);
            _btnSave.Size = new Size(106, 36);
            _btnSave.IsAccentButton = true;
            _btnSave.NormalBackColor = DarkTheme.Accent;
            _btnSave.HoverBackColor = DarkTheme.AccentHover;
            _btnSave.BorderColor = DarkTheme.Accent;
            _btnSave.ForeColor = DarkTheme.AccentText;
            _btnSave.TabIndex = 11;
            _btnSave.AccessibleName = "Save Settings";
            _btnSave.AccessibleDescription = "Validates and saves all settings and closes the dialog.";
            _btnSave.Click += OnSaveClick;
            Controls.Add(_btnSave);

            AcceptButton = _btnSave;
            CancelButton = _btnCancel;
        }

        private void SelectTab(int index)
        {
            if (index < 0 || index >= _tabPages.Length)
            {
                index = 0;
            }
            _activeTabIndex = index;

            for (int i = 0; i < _tabPages.Length; i++)
            {
                bool active = (i == index);
                _tabPages[i].Visible = active;
                StyleTabButton(_tabButtons[i], active);
            }
        }

        private static void StyleTabButton(ModernButton btn, bool active)
        {
            if (active)
            {
                btn.IsAccentButton = true;
                btn.NormalBackColor = DarkTheme.Accent;
                btn.HoverBackColor = DarkTheme.AccentHover;
                btn.BorderColor = DarkTheme.Accent;
                btn.ForeColor = DarkTheme.AccentText;
            }
            else
            {
                btn.IsAccentButton = false;
                btn.NormalBackColor = DarkTheme.BgCardAlt;
                btn.HoverBackColor = DarkTheme.BgHover;
                btn.BorderColor = DarkTheme.Border;
                btn.ForeColor = DarkTheme.TextPrimary;
            }
        }

        // =====================================================================
        // TAB 1: Policy & Failover
        // =====================================================================
        private void BuildTabPolicy(Panel parent)
        {
            RoundedPanel pnlMode = MakeCard(0, 0, 712, 72);
            parent.Controls.Add(pnlMode);

            pnlMode.Controls.Add(MakeSectionLabel("Auto-Switch Policy Mode", 14, 9));

            _cmbSwitchMode = new ThemedComboBox();
            _cmbSwitchMode.Location = new Point(14, 34);
            _cmbSwitchMode.Size = new Size(224, 28);
            _cmbSwitchMode.TabIndex = 0;
            _cmbSwitchMode.AccessibleName = "Switch Mode";
            _cmbSwitchMode.AccessibleDescription = "Selects whether VernierDNS picks the fastest server in the pool, follows the failover chain only, or monitors without switching.";
            _cmbSwitchMode.Items.AddRange(new object[]
            {
                "Fastest in Pool",
                "Failover Chain Only",
                "Monitor Only"
            });
            _cmbSwitchMode.SelectedIndexChanged += delegate { UpdateSwitchModeDescription(); };
            pnlMode.Controls.Add(_cmbSwitchMode);

            _lblSwitchModeDesc = new Label();
            _lblSwitchModeDesc.UseMnemonic = false;
            _lblSwitchModeDesc.Location = new Point(252, 26);
            _lblSwitchModeDesc.Size = new Size(446, 38);
            _lblSwitchModeDesc.ForeColor = DarkTheme.TextSecondary;
            _lblSwitchModeDesc.Font = _fontLabel;
            pnlMode.Controls.Add(_lblSwitchModeDesc);

            // Ordered Failover Chain
            RoundedPanel pnlChain = MakeCard(0, 82, 364, 266);
            parent.Controls.Add(pnlChain);

            pnlChain.Controls.Add(MakeSectionLabel("Ordered Failover Chain", 14, 10));

            _lstFailoverChain = MakeListBox(14, 34, 336, 134, 1,
                "Ordered Failover Chain", "Priority list of DNS resolvers used in Failover Chain Only mode.");
            _lstFailoverChain.SelectedIndexChanged += delegate { UpdateChainButtonsState(); };
            pnlChain.Controls.Add(_lstFailoverChain);

            _cmbChainAdd = new ThemedComboBox();
            _cmbChainAdd.Location = new Point(14, 176);
            _cmbChainAdd.Size = new Size(246, 28);
            _cmbChainAdd.TabIndex = 2;
            _cmbChainAdd.AccessibleName = "Add provider to failover chain";
            _cmbChainAdd.AccessibleDescription = "Select a DNS provider from the catalog to append to the failover chain.";
            pnlChain.Controls.Add(_cmbChainAdd);

            _btnChainAdd = MakeSecondaryButton("Add", 266, 175, 84, 29, 3,
                "Add to Failover Chain", "Appends the selected DNS provider to the failover chain.");
            _btnChainAdd.Click += OnChainAddClick;
            pnlChain.Controls.Add(_btnChainAdd);

            _btnChainUp = MakeSecondaryButton("Move Up", 14, 216, 106, 32, 4,
                "Move Failover Item Up", "Moves the selected failover provider higher in priority.");
            _btnChainUp.Click += delegate { MoveChainSelection(-1); };
            pnlChain.Controls.Add(_btnChainUp);

            _btnChainDown = MakeSecondaryButton("Move Down", 128, 216, 106, 32, 5,
                "Move Failover Item Down", "Moves the selected failover provider lower in priority.");
            _btnChainDown.Click += delegate { MoveChainSelection(1); };
            pnlChain.Controls.Add(_btnChainDown);

            _btnChainRemove = MakeSecondaryButton("Remove", 242, 216, 108, 32, 6,
                "Remove from Failover Chain", "Removes the selected provider from the failover chain.");
            _btnChainRemove.ForeColor = DarkTheme.Danger;
            _btnChainRemove.Click += OnChainRemoveClick;
            pnlChain.Controls.Add(_btnChainRemove);

            // Safety & Tray Alerts
            RoundedPanel pnlSafety = MakeCard(376, 82, 336, 266);
            parent.Controls.Add(pnlSafety);

            pnlSafety.Controls.Add(MakeSectionLabel("Failover Safety & Tray Alerts", 14, 10));

            _chkRecoverToPrimary = MakeCheckBox("Recover to #1 primary when healthy", 14, 38, 310, 0,
                "Recover to Primary when healthy", "Automatically switch back to the #1 failover provider when it recovers.");
            _chkPauseOnVpn = MakeCheckBox("Pause auto-switch on active VPN", 14, 70, 310, 1,
                "Pause auto-switch on active VPN", "Avoid modifying adapter DNS while a VPN tunnel adapter is active.");
            _chkPauseOnCaptive = MakeCheckBox("Pause on Captive Portal", 14, 102, 310, 2,
                "Pause on Captive Portal", "Pause auto-switching when a hotel or airport captive portal login page is detected.");
            _chkNotifyFailover = MakeCheckBox("Tray alert on automatic Failover", 14, 142, 310, 3,
                "Tray alert on Failover", "Show a system tray balloon notification when automatic failover switches DNS.");
            _chkNotifyHijack = MakeCheckBox("Tray alert on DNS Hijack", 14, 174, 310, 4,
                "Tray alert on Hijack", "Show a system tray balloon notification when DNS hijacking is detected.");

            pnlSafety.Controls.Add(_chkRecoverToPrimary);
            pnlSafety.Controls.Add(_chkPauseOnVpn);
            pnlSafety.Controls.Add(_chkPauseOnCaptive);
            pnlSafety.Controls.Add(_chkNotifyFailover);
            pnlSafety.Controls.Add(_chkNotifyHijack);

            Label lblSafetyNote = new Label();
            lblSafetyNote.Text = "Safety pauses protect VPN split-DNS and captive-portal sign-in flows.";
            lblSafetyNote.UseMnemonic = false;
            lblSafetyNote.Font = _fontLabel;
            lblSafetyNote.ForeColor = DarkTheme.TextMuted;
            lblSafetyNote.Location = new Point(14, 214);
            lblSafetyNote.Size = new Size(310, 36);
            pnlSafety.Controls.Add(lblSafetyNote);

            // Scoring Weights & Capability Gates
            RoundedPanel pnlScoring = MakeCard(0, 358, 712, 132);
            parent.Controls.Add(pnlScoring);

            pnlScoring.Controls.Add(MakeSectionLabel("Scoring Weights & Capability Gates", 14, 10));

            pnlScoring.Controls.Add(MakeFieldLabel("Jitter Weight (0..10)", 14, 34));
            _txtJitterWeight = MakeTextBox(14, 53, 126, 0, "Jitter Weight", "Weight multiplied by jitter milliseconds in the composite score.");
            _txtJitterWeight.Font = _fontMono;
            pnlScoring.Controls.Add(_txtJitterWeight);

            pnlScoring.Controls.Add(MakeFieldLabel("Loss Penalty (0..50)", 158, 34));
            _txtLossPenalty = MakeTextBox(158, 53, 126, 1, "Loss Penalty", "Penalty added per percentage point of packet loss.");
            _txtLossPenalty.Font = _fontMono;
            pnlScoring.Controls.Add(_txtLossPenalty);

            pnlScoring.Controls.Add(MakeFieldLabel("Max Loss % (0..100)", 302, 34));
            _txtMaxLoss = MakeTextBox(302, 53, 126, 2, "Max Allowed Loss Percent", "Maximum packet loss percentage allowed for auto-switch candidates.");
            _txtMaxLoss.Font = _fontMono;
            pnlScoring.Controls.Add(_txtMaxLoss);

            Label lblFormula = new Label();
            lblFormula.Text = "Score = Median + (Jitter x Weight) + (Loss% x Penalty)";
            lblFormula.UseMnemonic = false;
            lblFormula.Font = _fontLabel;
            lblFormula.ForeColor = DarkTheme.TextMuted;
            lblFormula.Location = new Point(444, 48);
            lblFormula.Size = new Size(256, 32);
            pnlScoring.Controls.Add(lblFormula);

            _chkRequireDoh = MakeCheckBox("Require DoH support", 14, 92, 196, 3,
                "Require DoH", "Exclude resolvers without a DoH template from auto-switching.");
            _chkRequireNoLogs = MakeCheckBox("Require No-Logs policy", 224, 92, 210, 4,
                "Require No-Logs", "Exclude resolvers without a documented no-logs policy from auto-switching.");
            _chkRequireDnssec = MakeCheckBox("Require DNSSEC", 448, 92, 230, 5,
                "Require DNSSEC", "Exclude resolvers without DNSSEC validation from auto-switching.");

            pnlScoring.Controls.Add(_chkRequireDoh);
            pnlScoring.Controls.Add(_chkRequireNoLogs);
            pnlScoring.Controls.Add(_chkRequireDnssec);
        }

        // =====================================================================
        // TAB 2: Network Profiles
        // =====================================================================
        private void BuildTabProfiles(Panel parent)
        {
            RoundedPanel pnlContext = MakeCard(0, 0, 712, 68);
            parent.Controls.Add(pnlContext);

            pnlContext.Controls.Add(MakeSectionLabel("Currently Detected Network", 14, 9));

            _lblDetectedNetwork = new Label();
            _lblDetectedNetwork.UseMnemonic = false;
            _lblDetectedNetwork.Font = _fontBase;
            _lblDetectedNetwork.ForeColor = DarkTheme.TextPrimary;
            _lblDetectedNetwork.Location = new Point(14, 33);
            _lblDetectedNetwork.Size = new Size(500, 22);
            pnlContext.Controls.Add(_lblDetectedNetwork);

            _btnCaptureNetwork = MakeSecondaryButton("Capture Current Network", 522, 18, 176, 32, 0,
                "Capture Current Network", "Populates the profile editor with the currently detected Wi-Fi SSID and network adapter.");
            _btnCaptureNetwork.Click += OnCaptureCurrentNetworkClick;
            pnlContext.Controls.Add(_btnCaptureNetwork);

            // Saved Rules List
            RoundedPanel pnlList = MakeCard(0, 78, 270, 412);
            parent.Controls.Add(pnlList);

            pnlList.Controls.Add(MakeSectionLabel("Saved Network Profiles", 14, 10));

            _lstProfiles = MakeListBox(14, 34, 242, 322, 1,
                "Saved Network Profiles", "Per-SSID and per-adapter DNS override rules.");
            _lstProfiles.SelectedIndexChanged += OnProfileListSelectionChanged;
            pnlList.Controls.Add(_lstProfiles);

            _btnProfileDelete = MakeSecondaryButton("Delete Selected", 14, 366, 242, 32, 2,
                "Delete Selected Network Profile", "Removes the selected network profile rule.");
            _btnProfileDelete.ForeColor = DarkTheme.Danger;
            _btnProfileDelete.Click += OnProfileDeleteClick;
            pnlList.Controls.Add(_btnProfileDelete);

            // Profile Rule Editor
            RoundedPanel pnlEditor = MakeCard(282, 78, 430, 412);
            parent.Controls.Add(pnlEditor);

            pnlEditor.Controls.Add(MakeSectionLabel("Profile Rule Editor", 14, 10));

            pnlEditor.Controls.Add(MakeFieldLabel("Profile Name (required)", 14, 34));
            _txtProfileName = MakeTextBox(14, 52, 402, 0, "Profile Name", "Friendly label for this network rule (e.g., Home Wi-Fi or Office).");
            pnlEditor.Controls.Add(_txtProfileName);

            pnlEditor.Controls.Add(MakeFieldLabel("Match SSID (exact, optional)", 14, 82));
            _txtProfileSsid = MakeTextBox(14, 100, 194, 1, "Match SSID", "Exact Wi-Fi SSID name to match.");
            pnlEditor.Controls.Add(_txtProfileSsid);

            pnlEditor.Controls.Add(MakeFieldLabel("Match Adapter (optional)", 220, 82));
            _cmbProfileAdapter = new ThemedComboBox();
            _cmbProfileAdapter.Location = new Point(220, 100);
            _cmbProfileAdapter.Size = new Size(196, 26);
            _cmbProfileAdapter.TabIndex = 2;
            _cmbProfileAdapter.AccessibleName = "Match Adapter";
            _cmbProfileAdapter.AccessibleDescription = "Optional network adapter to match.";
            pnlEditor.Controls.Add(_cmbProfileAdapter);

            pnlEditor.Controls.Add(MakeFieldLabel("Action", 14, 134));
            _cmbProfileAction = new ThemedComboBox();
            _cmbProfileAction.Location = new Point(14, 152);
            _cmbProfileAction.Size = new Size(194, 26);
            _cmbProfileAction.TabIndex = 3;
            _cmbProfileAction.AccessibleName = "Profile Action";
            _cmbProfileAction.AccessibleDescription = "DNS policy action applied when this network rule matches.";
            _cmbProfileAction.Items.AddRange(new object[]
            {
                "Use Global Policy",
                "Pin Provider",
                "Keep DHCP / Pause",
                "Monitor Only"
            });
            _cmbProfileAction.SelectedIndex = 0;
            _cmbProfileAction.SelectedIndexChanged += delegate { UpdateProfileEditorControlsState(); };
            pnlEditor.Controls.Add(_cmbProfileAction);

            pnlEditor.Controls.Add(MakeFieldLabel("Pinned Provider", 220, 134));
            _cmbProfilePinned = new ThemedComboBox();
            _cmbProfilePinned.Location = new Point(220, 152);
            _cmbProfilePinned.Size = new Size(196, 26);
            _cmbProfilePinned.TabIndex = 4;
            _cmbProfilePinned.AccessibleName = "Pinned Provider";
            _cmbProfilePinned.AccessibleDescription = "Provider to enforce when Action is Pin Provider.";
            pnlEditor.Controls.Add(_cmbProfilePinned);

            pnlEditor.Controls.Add(MakeFieldLabel("Category Filter Override", 14, 186));
            _cmbProfileCategory = new ThemedComboBox();
            _cmbProfileCategory.Location = new Point(14, 204);
            _cmbProfileCategory.Size = new Size(402, 26);
            _cmbProfileCategory.TabIndex = 5;
            _cmbProfileCategory.AccessibleName = "Category Filter Override";
            _cmbProfileCategory.AccessibleDescription = "Optional DNS pool category override when this profile matches.";
            _cmbProfileCategory.Items.AddRange(new object[]
            {
                "(No Override)",
                "All",
                "Unfiltered",
                "AdBlocking",
                "Security",
                "Privacy",
                "Family"
            });
            _cmbProfileCategory.SelectedIndex = 0;
            pnlEditor.Controls.Add(_cmbProfileCategory);

            _chkProfileUseDoh = MakeCheckBox("Override DoH setting", 14, 244, 188, 6,
                "Override DoH setting", "When checked, overrides the global Windows 11 DoH setting for this network.");
            _chkProfileUseDoh.CheckedChanged += delegate { UpdateProfileEditorControlsState(); };
            pnlEditor.Controls.Add(_chkProfileUseDoh);

            _chkProfileEnableDoh = MakeCheckBox("Enable DoH", 220, 244, 196, 7,
                "Enable DoH Override", "Enable or disable Windows 11 DoH when DoH override is active.");
            pnlEditor.Controls.Add(_chkProfileEnableDoh);

            _chkProfileUseIpv6 = MakeCheckBox("Override IPv6 setting", 14, 276, 188, 8,
                "Override IPv6 setting", "When checked, overrides the global IPv6 DNS setting for this network.");
            _chkProfileUseIpv6.CheckedChanged += delegate { UpdateProfileEditorControlsState(); };
            pnlEditor.Controls.Add(_chkProfileUseIpv6);

            _chkProfileEnableIpv6 = MakeCheckBox("Configure IPv6", 220, 276, 196, 9,
                "Configure IPv6 Override", "Enable or disable IPv6 DNS configuration when IPv6 override is active.");
            pnlEditor.Controls.Add(_chkProfileEnableIpv6);

            Label lblPrecedence = new Label();
            lblPrecedence.Text = "Match precedence: 1) SSID + Adapter, 2) SSID only, 3) Adapter only.";
            lblPrecedence.UseMnemonic = false;
            lblPrecedence.Font = _fontLabel;
            lblPrecedence.ForeColor = DarkTheme.TextMuted;
            lblPrecedence.Location = new Point(14, 314);
            lblPrecedence.Size = new Size(402, 36);
            pnlEditor.Controls.Add(lblPrecedence);

            _btnProfileAdd = MakeSecondaryButton("Add Rule", 14, 366, 126, 32, 10,
                "Add Network Profile Rule", "Validates and adds a new network profile rule.");
            _btnProfileAdd.Click += OnProfileAddClick;
            pnlEditor.Controls.Add(_btnProfileAdd);

            _btnProfileUpdate = MakeSecondaryButton("Update Rule", 148, 366, 136, 32, 11,
                "Update Selected Network Profile Rule", "Updates the currently selected network profile rule.");
            _btnProfileUpdate.Click += OnProfileUpdateClick;
            pnlEditor.Controls.Add(_btnProfileUpdate);

            _btnProfileClear = MakeSecondaryButton("Clear", 292, 366, 124, 32, 12,
                "Clear Profile Editor", "Clears the profile editor fields.");
            _btnProfileClear.Click += delegate { ClearProfileEditor(); };
            pnlEditor.Controls.Add(_btnProfileClear);
        }

        // =====================================================================
        // TAB 3: Benchmark & Probes
        // =====================================================================
        private void BuildTabBenchmark(Panel parent)
        {
            RoundedPanel pnlOptions = MakeCard(0, 0, 320, 248);
            parent.Controls.Add(pnlOptions);

            pnlOptions.Controls.Add(MakeSectionLabel("Benchmark Transport & Probes", 14, 10));

            pnlOptions.Controls.Add(MakeFieldLabel("Transport Mode", 14, 34));
            _cmbTransportMode = new ThemedComboBox();
            _cmbTransportMode.Location = new Point(14, 52);
            _cmbTransportMode.Size = new Size(292, 26);
            _cmbTransportMode.TabIndex = 0;
            _cmbTransportMode.AccessibleName = "Benchmark Transport Mode";
            _cmbTransportMode.AccessibleDescription = "Selects UDP Port 53, DoH RFC 8484 Preferred, or Both UDP + DoH.";
            _cmbTransportMode.Items.AddRange(new object[]
            {
                "UDP Port 53",
                "DoH RFC 8484 Preferred",
                "Both UDP + DoH"
            });
            pnlOptions.Controls.Add(_cmbTransportMode);

            pnlOptions.Controls.Add(MakeFieldLabel("Queries (1..5)", 14, 88));
            _cmbQueriesPerDomain = new ThemedComboBox();
            _cmbQueriesPerDomain.Location = new Point(14, 106);
            _cmbQueriesPerDomain.Size = new Size(88, 26);
            _cmbQueriesPerDomain.TabIndex = 1;
            _cmbQueriesPerDomain.AccessibleName = "Queries per domain";
            _cmbQueriesPerDomain.AccessibleDescription = "Number of probe queries sent per domain (1 to 5).";
            _cmbQueriesPerDomain.Items.AddRange(new object[] { "1", "2", "3", "4", "5" });
            pnlOptions.Controls.Add(_cmbQueriesPerDomain);

            pnlOptions.Controls.Add(MakeFieldLabel("Timeout ms", 112, 88));
            _txtTimeoutMs = MakeTextBox(112, 107, 94, 2, "Timeout milliseconds", "Per-query timeout in milliseconds (300 to 5000).");
            _txtTimeoutMs.Font = _fontMono;
            pnlOptions.Controls.Add(_txtTimeoutMs);

            pnlOptions.Controls.Add(MakeFieldLabel("Threads (1..16)", 216, 88));
            _txtMaxConcurrency = MakeTextBox(216, 107, 90, 3, "Max Concurrency", "Maximum concurrent resolver probes (1 to 16).");
            _txtMaxConcurrency.Font = _fontMono;
            pnlOptions.Controls.Add(_txtMaxConcurrency);

            _chkIncludeUncached = MakeCheckBox("Include uncached NXDOMAIN probe", 14, 146, 292, 4,
                "Include uncached probe", "Sends a randomized uncached domain probe to measure recursive cold latency.");
            _chkVerifyDnssec = MakeCheckBox("Verify live DNSSEC (dnssec-failed.org)", 14, 176, 292, 5,
                "Verify live DNSSEC", "Queries dnssec-failed.org to confirm SERVFAIL DNSSEC validation.");
            pnlOptions.Controls.Add(_chkIncludeUncached);
            pnlOptions.Controls.Add(_chkVerifyDnssec);

            Label lblProbeHint = new Label();
            lblProbeHint.Text = "Timeout: 300..5000 ms. Live DNSSEC adds 1 check per server.";
            lblProbeHint.UseMnemonic = false;
            lblProbeHint.Font = _fontLabel;
            lblProbeHint.ForeColor = DarkTheme.TextMuted;
            lblProbeHint.Location = new Point(14, 208);
            lblProbeHint.Size = new Size(292, 32);
            pnlOptions.Controls.Add(lblProbeHint);

            // Custom Test Domains
            RoundedPanel pnlDomains = MakeCard(0, 258, 320, 232);
            parent.Controls.Add(pnlDomains);

            pnlDomains.Controls.Add(MakeSectionLabel("Custom Test Domains", 14, 10));

            _txtCustomDomains = new TextBox();
            _txtCustomDomains.Location = new Point(14, 34);
            _txtCustomDomains.Size = new Size(292, 150);
            _txtCustomDomains.Multiline = true;
            _txtCustomDomains.AcceptsReturn = true;
            _txtCustomDomains.ScrollBars = ScrollBars.Vertical;
            _txtCustomDomains.Font = _fontMono;
            _txtCustomDomains.TabIndex = 6;
            _txtCustomDomains.AccessibleName = "Custom Test Domains";
            _txtCustomDomains.AccessibleDescription = "Optional list of domains to benchmark, one domain per line.";
            DarkTheme.StyleTextBox(_txtCustomDomains);
            _txtCustomDomains.HandleCreated += delegate { DarkTheme.ApplyControlDarkChrome(_txtCustomDomains); };
            pnlDomains.Controls.Add(_txtCustomDomains);

            Label lblDomainsHint = new Label();
            lblDomainsHint.Text = "One domain per line. Leave blank for the default 7 domains.";
            lblDomainsHint.UseMnemonic = false;
            lblDomainsHint.Font = _fontLabel;
            lblDomainsHint.ForeColor = DarkTheme.TextMuted;
            lblDomainsHint.Location = new Point(14, 190);
            lblDomainsHint.Size = new Size(292, 34);
            pnlDomains.Controls.Add(lblDomainsHint);

            // Provider Pool Manager Checklist
            RoundedPanel pnlPool = MakeCard(332, 0, 380, 490);
            parent.Controls.Add(pnlPool);

            pnlPool.Controls.Add(MakeSectionLabel("Provider Pool Manager", 14, 10));

            _lblPoolCount = new Label();
            _lblPoolCount.UseMnemonic = false;
            _lblPoolCount.Font = _fontLabel;
            _lblPoolCount.ForeColor = DarkTheme.TextSecondary;
            _lblPoolCount.Location = new Point(14, 34);
            _lblPoolCount.Size = new Size(192, 20);
            pnlPool.Controls.Add(_lblPoolCount);

            _btnPoolEnableAll = MakeSecondaryButton("All On", 214, 28, 72, 26, 7,
                "Enable All Providers", "Enables every provider in the benchmark pool.");
            _btnPoolEnableAll.Font = _fontLabel;
            _btnPoolEnableAll.Click += delegate { SetAllPoolChecked(true); };
            pnlPool.Controls.Add(_btnPoolEnableAll);

            _btnPoolDisableAll = MakeSecondaryButton("All Off", 292, 28, 74, 26, 8,
                "Disable All Providers", "Disables all providers in the benchmark pool.");
            _btnPoolDisableAll.Font = _fontLabel;
            _btnPoolDisableAll.Click += delegate { SetAllPoolChecked(false); };
            pnlPool.Controls.Add(_btnPoolDisableAll);

            _lstProviderPool = new ProviderChecklistBox();
            _lstProviderPool.Location = new Point(14, 60);
            _lstProviderPool.Size = new Size(352, 388);
            _lstProviderPool.Font = _fontBase;
            _lstProviderPool.TabIndex = 9;
            _lstProviderPool.AccessibleName = "Provider Pool Checklist";
            _lstProviderPool.AccessibleDescription = "Check or uncheck built-in and custom DNS providers to include in benchmarks.";
            _lstProviderPool.HandleCreated += delegate { DarkTheme.ApplyControlDarkChrome(_lstProviderPool); };
            _lstProviderPool.ItemCheckToggled += OnPoolItemToggled;
            pnlPool.Controls.Add(_lstProviderPool);

            Label lblPoolHint = new Label();
            lblPoolHint.Text = "Space or click to toggle. Unchecked servers are skipped.";
            lblPoolHint.UseMnemonic = false;
            lblPoolHint.Font = _fontLabel;
            lblPoolHint.ForeColor = DarkTheme.TextMuted;
            lblPoolHint.Location = new Point(14, 456);
            lblPoolHint.Size = new Size(352, 24);
            pnlPool.Controls.Add(lblPoolHint);
        }

        // =====================================================================
        // TAB 4: Custom DNS & System
        // =====================================================================
        private void BuildTabSystem(Panel parent)
        {
            RoundedPanel pnlSystem = MakeCard(0, 0, 712, 162);
            parent.Controls.Add(pnlSystem);

            pnlSystem.Controls.Add(MakeSectionLabel("System, IPv6, DoH & Config Backup", 14, 10));

            _chkIpv6 = MakeCheckBox("Also configure IPv6 DNS servers (when available)", 14, 36, 332, 0,
                "Configure IPv6 DNS servers", "Apply provider IPv6 DNS addresses alongside IPv4.");
            _chkEnableDoh = MakeCheckBox("Enable Windows 11 DoH Auto-Upgrade", 14, 64, 332, 1,
                "Enable Windows 11 DoH", "Register HTTPS DoH templates with Windows DNS client.");
            _chkRescanNetwork = MakeCheckBox("Auto-rescan on Wi-Fi / Ethernet change", 14, 92, 332, 2,
                "Auto-rescan on network change", "Automatically re-evaluate DNS after network interface changes.");

            _chkStartWindows = MakeCheckBox("Start with Windows (Task Scheduler, elevated)", 358, 36, 340, 3,
                "Start with Windows", "Register an elevated scheduled task to launch VernierDNS at sign-in.");
            _chkStartMinimized = MakeCheckBox("Start minimized to System Tray", 358, 64, 340, 4,
                "Start minimized to tray", "Hide the main window into the system tray on startup.");
            _chkMinimizeToTray = MakeCheckBox("Minimize to Tray instead of closing window", 358, 92, 340, 5,
                "Minimize to tray on close", "Keep VernierDNS running in the tray when clicking the window close button.");

            pnlSystem.Controls.Add(_chkIpv6);
            pnlSystem.Controls.Add(_chkEnableDoh);
            pnlSystem.Controls.Add(_chkRescanNetwork);
            pnlSystem.Controls.Add(_chkStartWindows);
            pnlSystem.Controls.Add(_chkStartMinimized);
            pnlSystem.Controls.Add(_chkMinimizeToTray);

            _btnImportJson = MakeSecondaryButton("Import JSON...", 14, 122, 136, 30, 6,
                "Import Settings from JSON", "Loads and validates VernierDNS settings from a JSON file.");
            _btnImportJson.Click += OnImportJsonClick;
            pnlSystem.Controls.Add(_btnImportJson);

            _btnExportJson = MakeSecondaryButton("Export JSON...", 158, 122, 136, 30, 7,
                "Export Settings to JSON", "Exports current settings, policies, and profiles to a JSON file.");
            _btnExportJson.Click += OnExportJsonClick;
            pnlSystem.Controls.Add(_btnExportJson);

            _btnResetDefaults = MakeSecondaryButton("Reset Defaults", 302, 122, 136, 30, 8,
                "Reset All Settings to Defaults", "Restores default policies, benchmark settings, and clears custom lists.");
            _btnResetDefaults.ForeColor = DarkTheme.Danger;
            _btnResetDefaults.Click += OnResetDefaultsClick;
            pnlSystem.Controls.Add(_btnResetDefaults);

            Label lblBackupHint = new Label();
            lblBackupHint.Text = "Import/Reset updates this dialog until Save.";
            lblBackupHint.UseMnemonic = false;
            lblBackupHint.Font = _fontLabel;
            lblBackupHint.ForeColor = DarkTheme.TextMuted;
            lblBackupHint.Location = new Point(448, 129);
            lblBackupHint.Size = new Size(252, 20);
            pnlSystem.Controls.Add(lblBackupHint);

            // Custom DNS Manager
            RoundedPanel pnlCustom = MakeCard(0, 172, 712, 318);
            parent.Controls.Add(pnlCustom);

            pnlCustom.Controls.Add(MakeSectionLabel("Custom DNS Servers", 14, 10));

            _lstCustom = MakeListBox(14, 34, 258, 228, 9,
                "Custom DNS servers list", "Saved user-defined DNS servers.");
            _lstCustom.SelectedIndexChanged += OnCustomListSelectionChanged;
            pnlCustom.Controls.Add(_lstCustom);

            _btnCustomRemove = MakeSecondaryButton("Remove Selected", 14, 270, 258, 32, 10,
                "Remove Selected Custom DNS", "Removes the highlighted custom DNS server from the list.");
            _btnCustomRemove.ForeColor = DarkTheme.Danger;
            _btnCustomRemove.Click += OnCustomRemoveClick;
            pnlCustom.Controls.Add(_btnCustomRemove);

            int rx = 288;
            pnlCustom.Controls.Add(MakeFieldLabel("Provider Name (required)", rx, 32));
            _txtCustomName = MakeTextBox(rx, 50, 244, 11, "Provider Name", "Display name for the custom DNS server.");
            pnlCustom.Controls.Add(_txtCustomName);

            pnlCustom.Controls.Add(MakeFieldLabel("Category", 542, 32));
            _cmbCustomCategory = new ThemedComboBox();
            _cmbCustomCategory.Location = new Point(542, 50);
            _cmbCustomCategory.Size = new Size(156, 26);
            _cmbCustomCategory.TabIndex = 12;
            _cmbCustomCategory.AccessibleName = "Custom DNS Category";
            _cmbCustomCategory.AccessibleDescription = "Filter category assigned to this custom DNS server.";
            _cmbCustomCategory.Items.AddRange(new object[] { "Unfiltered", "AdBlocking", "Security", "Privacy", "Family" });
            _cmbCustomCategory.SelectedIndex = 0;
            pnlCustom.Controls.Add(_cmbCustomCategory);

            pnlCustom.Controls.Add(MakeFieldLabel("Primary IPv4 (required)", rx, 82));
            _txtCustomPrimaryV4 = MakeTextBox(rx, 100, 198, 13, "Primary IPv4", "Primary IPv4 address for the custom DNS server.");
            _txtCustomPrimaryV4.Font = _fontMono;
            pnlCustom.Controls.Add(_txtCustomPrimaryV4);

            pnlCustom.Controls.Add(MakeFieldLabel("Secondary IPv4", 500, 82));
            _txtCustomSecondaryV4 = MakeTextBox(500, 100, 198, 14, "Secondary IPv4", "Optional secondary IPv4 address.");
            _txtCustomSecondaryV4.Font = _fontMono;
            pnlCustom.Controls.Add(_txtCustomSecondaryV4);

            pnlCustom.Controls.Add(MakeFieldLabel("Primary IPv6 (optional)", rx, 132));
            _txtCustomPrimaryV6 = MakeTextBox(rx, 150, 198, 15, "Primary IPv6", "Optional primary IPv6 DNS address.");
            _txtCustomPrimaryV6.Font = _fontMono;
            pnlCustom.Controls.Add(_txtCustomPrimaryV6);

            pnlCustom.Controls.Add(MakeFieldLabel("Secondary IPv6", 500, 132));
            _txtCustomSecondaryV6 = MakeTextBox(500, 150, 198, 16, "Secondary IPv6", "Optional secondary IPv6 DNS address.");
            _txtCustomSecondaryV6.Font = _fontMono;
            pnlCustom.Controls.Add(_txtCustomSecondaryV6);

            pnlCustom.Controls.Add(MakeFieldLabel("DoH Template URL (optional)", rx, 182));
            _txtCustomDoh = MakeTextBox(rx, 200, 410, 17, "DoH Template URL", "Optional HTTPS DNS-over-HTTPS template URL.");
            _txtCustomDoh.Font = _fontMono;
            pnlCustom.Controls.Add(_txtCustomDoh);

            Label lblCustomHint = new Label();
            lblCustomHint.Text = "Validates IPv4, IPv6, and https:// DoH template URLs.";
            lblCustomHint.UseMnemonic = false;
            lblCustomHint.Font = _fontLabel;
            lblCustomHint.ForeColor = DarkTheme.TextMuted;
            lblCustomHint.Location = new Point(rx, 234);
            lblCustomHint.Size = new Size(410, 24);
            pnlCustom.Controls.Add(lblCustomHint);

            _btnCustomAdd = MakeSecondaryButton("Add Server", rx, 270, 130, 32, 18,
                "Add Custom DNS Server", "Validates and adds the custom DNS server to the list.");
            _btnCustomAdd.Click += OnCustomAddClick;
            pnlCustom.Controls.Add(_btnCustomAdd);

            _btnCustomUpdate = MakeSecondaryButton("Update Selected", 426, 270, 136, 32, 19,
                "Update Selected Custom DNS Server", "Updates the highlighted custom DNS server.");
            _btnCustomUpdate.Click += OnCustomUpdateClick;
            pnlCustom.Controls.Add(_btnCustomUpdate);

            _btnCustomClear = MakeSecondaryButton("Clear", 570, 270, 128, 32, 20,
                "Clear Custom DNS Fields", "Clears the custom DNS server editor fields.");
            _btnCustomClear.Click += delegate { ClearCustomEditor(); };
            pnlCustom.Controls.Add(_btnCustomClear);
        }

        // =====================================================================
        // Control Factory Helpers
        // =====================================================================
        private RoundedPanel MakeCard(int x, int y, int w, int h)
        {
            RoundedPanel pnl = new RoundedPanel();
            pnl.Location = new Point(x, y);
            pnl.Size = new Size(w, h);
            pnl.BackColor = DarkTheme.BgCard;
            pnl.BorderColor = DarkTheme.BorderSubtle;
            return pnl;
        }

        private Label MakeSectionLabel(string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.UseMnemonic = false;
            lbl.Font = _fontSection;
            lbl.ForeColor = DarkTheme.AccentTextOnSurface;
            lbl.Location = new Point(x, y);
            lbl.AutoSize = true;
            return lbl;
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
            tb.HandleCreated += delegate { DarkTheme.ApplyControlDarkChrome(tb); };
            return tb;
        }

        private ListBox MakeListBox(int x, int y, int width, int height, int tabIndex, string accessibleName, string accessibleDesc)
        {
            ListBox lb = new ListBox();
            lb.Location = new Point(x, y);
            lb.Size = new Size(width, height);
            lb.BackColor = DarkTheme.BgCardAlt;
            lb.ForeColor = DarkTheme.TextPrimary;
            lb.BorderStyle = BorderStyle.FixedSingle;
            lb.IntegralHeight = false;
            lb.Font = _fontBase;
            lb.TabIndex = tabIndex;
            lb.AccessibleName = accessibleName;
            lb.AccessibleDescription = accessibleDesc;
            lb.HandleCreated += delegate { DarkTheme.ApplyControlDarkChrome(lb); };
            return lb;
        }

        private ThemedCheckBox MakeCheckBox(string text, int x, int y, int width, int tabIndex, string accessibleName, string accessibleDesc)
        {
            ThemedCheckBox chk = new ThemedCheckBox();
            chk.Text = text;
            chk.Location = new Point(x, y);
            chk.Size = new Size(width, 24);
            chk.ForeColor = DarkTheme.TextPrimary;
            chk.TabIndex = tabIndex;
            chk.AccessibleName = accessibleName;
            chk.AccessibleDescription = accessibleDesc;
            return chk;
        }

        private ModernButton MakeSecondaryButton(string text, int x, int y, int width, int height, int tabIndex, string accessibleName, string accessibleDesc)
        {
            ModernButton btn = new ModernButton();
            btn.Text = text;
            btn.Location = new Point(x, y);
            btn.Size = new Size(width, height);
            btn.NormalBackColor = DarkTheme.BgCardAlt;
            btn.HoverBackColor = DarkTheme.BgHover;
            btn.BorderColor = DarkTheme.Border;
            btn.ForeColor = DarkTheme.TextPrimary;
            btn.TabIndex = tabIndex;
            btn.AccessibleName = accessibleName;
            btn.AccessibleDescription = accessibleDesc;
            return btn;
        }

        // =====================================================================
        // Loading & Refreshing UI State
        // =====================================================================
        private void LoadFromWorkingState()
        {
            _suppressUiEvents = true;
            try
            {
                // Tab 1: Policy & Failover
                int modeIdx = 0;
                if (_workingBase.SwitchMode == SwitchPolicyMode.FailoverOnly) modeIdx = 1;
                else if (_workingBase.SwitchMode == SwitchPolicyMode.ManualOnly) modeIdx = 2;
                _cmbSwitchMode.SelectedIndex = modeIdx;
                UpdateSwitchModeDescription();

                _chkRecoverToPrimary.Checked = _workingBase.RecoverToPrimary;
                _chkPauseOnVpn.Checked = _workingBase.PauseOnVpn;
                _chkPauseOnCaptive.Checked = _workingBase.PauseOnCaptivePortal;
                _chkNotifyFailover.Checked = _workingBase.NotifyOnFailover;
                _chkNotifyHijack.Checked = _workingBase.NotifyOnHijack;

                ScoringProfile sc = _workingBase.Scoring ?? new ScoringProfile();
                _txtJitterWeight.Text = sc.JitterWeight.ToString("0.##", CultureInfo.InvariantCulture);
                _txtLossPenalty.Text = sc.LossPenaltyWeight.ToString("0.##", CultureInfo.InvariantCulture);
                _txtMaxLoss.Text = sc.MaxAllowedLossPct.ToString("0.#", CultureInfo.InvariantCulture);
                _chkRequireDoh.Checked = sc.RequireDoh;
                _chkRequireNoLogs.Checked = sc.RequireNoLogs;
                _chkRequireDnssec.Checked = sc.RequireDnssec;

                // Tab 2: Network Profiles
                UpdateDetectedNetworkBanner();
                PopulateProfileAdapterCombo();
                ClearProfileEditor();

                // Tab 3: Benchmark & Probes
                BenchmarkConfig bc = _workingBase.Benchmark ?? new BenchmarkConfig();
                int transIdx = 2;
                if (bc.TransportMode == BenchmarkTransportMode.UdpOnly) transIdx = 0;
                else if (bc.TransportMode == BenchmarkTransportMode.DohPreferred) transIdx = 1;
                _cmbTransportMode.SelectedIndex = transIdx;

                int qIdx = Math.Max(1, Math.Min(5, bc.QueriesPerDomain)) - 1;
                _cmbQueriesPerDomain.SelectedIndex = qIdx;
                _txtTimeoutMs.Text = bc.TimeoutMs.ToString(CultureInfo.InvariantCulture);
                _txtMaxConcurrency.Text = bc.MaxConcurrency.ToString(CultureInfo.InvariantCulture);
                _chkIncludeUncached.Checked = bc.IncludeUncachedProbe;
                _chkVerifyDnssec.Checked = bc.VerifyDnssec;
                _txtCustomDomains.Text = bc.CustomDomains != null && bc.CustomDomains.Count > 0
                    ? string.Join(Environment.NewLine, bc.CustomDomains.ToArray())
                    : "";

                // Tab 4: Custom DNS & System
                _chkIpv6.Checked = _workingBase.ConfigureIpv6;
                _chkEnableDoh.Checked = _workingBase.EnableDoh;
                _chkRescanNetwork.Checked = _workingBase.RescanOnNetworkChange;
                _chkStartWindows.Checked = _workingBase.StartWithWindows || NetworkDnsManager.IsStartWithWindowsEnabled();
                _chkStartMinimized.Checked = _workingBase.StartMinimizedToTray;
                _chkMinimizeToTray.Checked = _workingBase.MinimizeToTrayOnClose;
                ClearCustomEditor();

                RefreshProviderDependentUi();
                RefreshFailoverChainList();
                RefreshProfileList();
                RefreshCustomList();
            }
            finally
            {
                _suppressUiEvents = false;
            }
        }

        private void RefreshProviderDependentUi()
        {
            List<DnsProvider> allProviders = DnsCatalog.GetAllProviders(_workingCustom, null, true);

            // Failover Chain Add Dropdown
            _cmbChainAdd.Items.Clear();
            for (int i = 0; i < allProviders.Count; i++)
            {
                _cmbChainAdd.Items.Add(new ProviderComboItem(allProviders[i]));
            }
            if (_cmbChainAdd.Items.Count > 0)
            {
                _cmbChainAdd.SelectedIndex = 0;
            }

            // Network Profile Pinned Provider Dropdown
            string prevPinnedId = GetSelectedPinnedProviderId();
            _cmbProfilePinned.Items.Clear();
            for (int i = 0; i < allProviders.Count; i++)
            {
                _cmbProfilePinned.Items.Add(new ProviderComboItem(allProviders[i]));
            }
            SelectPinnedProviderById(prevPinnedId);

            // Provider Pool Checklist
            RefreshProviderPoolChecklist(allProviders);
        }

        private void RefreshProviderPoolChecklist(List<DnsProvider> allProviders)
        {
            HashSet<string> disabledSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _workingDisabledIds.Count; i++)
            {
                if (!string.IsNullOrEmpty(_workingDisabledIds[i]))
                {
                    disabledSet.Add(_workingDisabledIds[i].Trim());
                }
            }

            int prevIndex = _lstProviderPool.SelectedIndex;
            _lstProviderPool.BeginUpdate();
            _lstProviderPool.Items.Clear();
            int enabledCount = 0;
            for (int i = 0; i < allProviders.Count; i++)
            {
                DnsProvider p = allProviders[i];
                bool isEnabled = string.IsNullOrEmpty(p.Id) || !disabledSet.Contains(p.Id.Trim());
                if (isEnabled)
                {
                    enabledCount++;
                }
                _lstProviderPool.Items.Add(new ProviderPoolEntry(p, isEnabled));
            }
            if (prevIndex >= 0 && prevIndex < _lstProviderPool.Items.Count)
            {
                _lstProviderPool.SelectedIndex = prevIndex;
            }
            _lstProviderPool.EndUpdate();
            UpdatePoolCountLabel(enabledCount, allProviders.Count);
        }

        private void UpdatePoolCountLabel(int enabledCount, int totalCount)
        {
            _lblPoolCount.Text = string.Format("{0} of {1} providers enabled", enabledCount, totalCount);
        }

        // =====================================================================
        // Tab 1 Actions
        // =====================================================================
        private void UpdateSwitchModeDescription()
        {
            int idx = _cmbSwitchMode.SelectedIndex;
            if (idx == 1)
            {
                _lblSwitchModeDesc.Text = "Uses only the Ordered Failover Chain below; switches only when the active server fails or when recovering to #1.";
            }
            else if (idx == 2)
            {
                _lblSwitchModeDesc.Text = "Benchmarks and monitors resolver health without automatically changing system DNS.";
            }
            else
            {
                _lblSwitchModeDesc.Text = "Switches to the highest-scoring healthy provider in the active pool when improvement exceeds Min Gain.";
            }
        }

        private void RefreshFailoverChainList()
        {
            List<DnsProvider> all = DnsCatalog.GetAllProviders(_workingCustom, null, true);
            int prev = _lstFailoverChain.SelectedIndex;
            _lstFailoverChain.Items.Clear();

            for (int i = 0; i < _workingFailoverIds.Count; i++)
            {
                string id = _workingFailoverIds[i];
                DnsProvider p = DnsCatalog.FindProviderById(id, all);
                string label = p != null
                    ? string.Format("{0}. {1} ({2})", i + 1, p.Name, p.PrimaryIPv4)
                    : string.Format("{0}. [Unknown: {1}]", i + 1, id);
                _lstFailoverChain.Items.Add(label);
            }

            if (prev >= 0 && prev < _lstFailoverChain.Items.Count)
            {
                _lstFailoverChain.SelectedIndex = prev;
            }
            UpdateChainButtonsState();
        }

        private void UpdateChainButtonsState()
        {
            int idx = _lstFailoverChain.SelectedIndex;
            int count = _workingFailoverIds.Count;
            bool valid = idx >= 0 && idx < count;
            _btnChainUp.Enabled = valid && idx > 0;
            _btnChainDown.Enabled = valid && idx < count - 1;
            _btnChainRemove.Enabled = valid;
        }

        private void OnChainAddClick(object sender, EventArgs e)
        {
            ProviderComboItem item = _cmbChainAdd.SelectedItem as ProviderComboItem;
            if (item == null || item.Provider == null || string.IsNullOrEmpty(item.Provider.Id))
            {
                return;
            }

            string id = item.Provider.Id.Trim();
            for (int i = 0; i < _workingFailoverIds.Count; i++)
            {
                if (string.Equals(_workingFailoverIds[i], id, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(this,
                        string.Format("'{0}' is already in the Failover Chain.", item.Provider.Name),
                        "Failover Chain", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    _lstFailoverChain.SelectedIndex = i;
                    return;
                }
            }

            _workingFailoverIds.Add(id);
            RefreshFailoverChainList();
            _lstFailoverChain.SelectedIndex = _workingFailoverIds.Count - 1;
        }

        private void MoveChainSelection(int delta)
        {
            int idx = _lstFailoverChain.SelectedIndex;
            int target = idx + delta;
            if (idx < 0 || idx >= _workingFailoverIds.Count || target < 0 || target >= _workingFailoverIds.Count)
            {
                return;
            }

            string moved = _workingFailoverIds[idx];
            _workingFailoverIds[idx] = _workingFailoverIds[target];
            _workingFailoverIds[target] = moved;
            RefreshFailoverChainList();
            _lstFailoverChain.SelectedIndex = target;
        }

        private void OnChainRemoveClick(object sender, EventArgs e)
        {
            int idx = _lstFailoverChain.SelectedIndex;
            if (idx < 0 || idx >= _workingFailoverIds.Count)
            {
                return;
            }
            _workingFailoverIds.RemoveAt(idx);
            RefreshFailoverChainList();
            if (_workingFailoverIds.Count > 0)
            {
                _lstFailoverChain.SelectedIndex = Math.Min(idx, _workingFailoverIds.Count - 1);
            }
        }

        // =====================================================================
        // Tab 2 Actions (Network Profiles)
        // =====================================================================
        private void UpdateDetectedNetworkBanner()
        {
            if (_currentContext == null)
            {
                _lblDetectedNetwork.Text = "No live network context provided. Enter SSID or select an adapter manually.";
                _lblDetectedNetwork.ForeColor = DarkTheme.TextSecondary;
                _btnCaptureNetwork.Enabled = false;
                return;
            }

            string ssidPart = string.IsNullOrEmpty(_currentContext.Ssid) ? "None (Ethernet / N/A)" : _currentContext.Ssid;
            string adapterPart = string.IsNullOrEmpty(_currentContext.AdapterName) ? "Unknown Adapter" : _currentContext.AdapterName;
            string vpnPart = _currentContext.VpnDetected
                ? (string.IsNullOrEmpty(_currentContext.VpnAdapterName) ? "VPN: Active" : "VPN: " + _currentContext.VpnAdapterName)
                : "VPN: None";

            _lblDetectedNetwork.Text = string.Format("Adapter: {0}  |  SSID: {1}  |  {2}", adapterPart, ssidPart, vpnPart);
            _lblDetectedNetwork.ForeColor = _currentContext.VpnDetected ? DarkTheme.Warning : DarkTheme.TextPrimary;
            _btnCaptureNetwork.Enabled = !string.IsNullOrEmpty(_currentContext.Ssid) || !string.IsNullOrEmpty(_currentContext.AdapterId);
        }

        private void PopulateProfileAdapterCombo()
        {
            _cmbProfileAdapter.Items.Clear();
            _cmbProfileAdapter.Items.Add(new AdapterComboItem("", "(Any Adapter)"));

            HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _availableAdapters.Count; i++)
            {
                AdapterInfo a = _availableAdapters[i];
                if (a != null && !string.IsNullOrEmpty(a.Id) && seenIds.Add(a.Id))
                {
                    _cmbProfileAdapter.Items.Add(new AdapterComboItem(a.Id, a.Name));
                }
            }

            if (_currentContext != null && !string.IsNullOrEmpty(_currentContext.AdapterId) && seenIds.Add(_currentContext.AdapterId))
            {
                string label = string.IsNullOrEmpty(_currentContext.AdapterName) ? _currentContext.AdapterId : _currentContext.AdapterName;
                _cmbProfileAdapter.Items.Add(new AdapterComboItem(_currentContext.AdapterId, label));
            }

            for (int i = 0; i < _workingProfiles.Count; i++)
            {
                string savedId = (_workingProfiles[i].MatchAdapterId ?? "").Trim();
                if (!string.IsNullOrEmpty(savedId) && seenIds.Add(savedId))
                {
                    _cmbProfileAdapter.Items.Add(new AdapterComboItem(savedId, "Saved Adapter (" + savedId + ")"));
                }
            }

            _cmbProfileAdapter.SelectedIndex = 0;
        }

        private void OnCaptureCurrentNetworkClick(object sender, EventArgs e)
        {
            if (_currentContext == null)
            {
                return;
            }
            _txtProfileSsid.Text = _currentContext.Ssid ?? "";
            SelectAdapterComboById(_currentContext.AdapterId ?? "");

            if (string.IsNullOrEmpty((_txtProfileName.Text ?? "").Trim()))
            {
                if (!string.IsNullOrEmpty(_currentContext.Ssid))
                {
                    _txtProfileName.Text = _currentContext.Ssid;
                }
                else if (!string.IsNullOrEmpty(_currentContext.AdapterName))
                {
                    _txtProfileName.Text = _currentContext.AdapterName;
                }
            }
            _txtProfileName.Focus();
        }

        private void RefreshProfileList()
        {
            int prev = _lstProfiles.SelectedIndex;
            _lstProfiles.Items.Clear();
            for (int i = 0; i < _workingProfiles.Count; i++)
            {
                NetworkProfileRule r = _workingProfiles[i];
                string target = !string.IsNullOrEmpty(r.MatchSsid) ? "SSID: " + r.MatchSsid : "Adapter rule";
                _lstProfiles.Items.Add(string.Format("{0} ({1} -> {2})", r.Name, target, FormatProfileActionShort(r.Action)));
            }
            if (prev >= 0 && prev < _lstProfiles.Items.Count)
            {
                _lstProfiles.SelectedIndex = prev;
            }
            UpdateProfileButtonsState();
        }

        private static string FormatProfileActionShort(NetworkProfileAction action)
        {
            if (action == NetworkProfileAction.PinProvider) return "Pin";
            if (action == NetworkProfileAction.KeepDhcpPause) return "DHCP";
            if (action == NetworkProfileAction.MonitorOnly) return "Monitor";
            return "Global";
        }

        private void OnProfileListSelectionChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents)
            {
                return;
            }
            UpdateProfileButtonsState();
            int idx = _lstProfiles.SelectedIndex;
            if (idx < 0 || idx >= _workingProfiles.Count)
            {
                return;
            }

            NetworkProfileRule r = _workingProfiles[idx];
            _txtProfileName.Text = r.Name ?? "";
            _txtProfileSsid.Text = r.MatchSsid ?? "";
            SelectAdapterComboById(r.MatchAdapterId ?? "");

            int actionIdx = 0;
            if (r.Action == NetworkProfileAction.PinProvider) actionIdx = 1;
            else if (r.Action == NetworkProfileAction.KeepDhcpPause) actionIdx = 2;
            else if (r.Action == NetworkProfileAction.MonitorOnly) actionIdx = 3;
            _cmbProfileAction.SelectedIndex = actionIdx;

            SelectPinnedProviderById(r.PinnedProviderId ?? "");
            SelectProfileCategory(r.CategoryFilterOverride ?? "");

            _chkProfileUseDoh.Checked = r.UseCustomDohOverride;
            _chkProfileEnableDoh.Checked = r.EnableDohOverride;
            _chkProfileUseIpv6.Checked = r.UseCustomIpv6Override;
            _chkProfileEnableIpv6.Checked = r.ConfigureIpv6Override;

            UpdateProfileEditorControlsState();
        }

        private void UpdateProfileButtonsState()
        {
            bool hasSel = _lstProfiles.SelectedIndex >= 0 && _lstProfiles.SelectedIndex < _workingProfiles.Count;
            _btnProfileDelete.Enabled = hasSel;
            _btnProfileUpdate.Enabled = hasSel;
        }

        private void UpdateProfileEditorControlsState()
        {
            _cmbProfilePinned.Enabled = (_cmbProfileAction.SelectedIndex == 1);
            _chkProfileEnableDoh.Enabled = _chkProfileUseDoh.Checked;
            _chkProfileEnableIpv6.Enabled = _chkProfileUseIpv6.Checked;
        }

        private void ClearProfileEditor()
        {
            _lstProfiles.SelectedIndex = -1;
            _txtProfileName.Text = "";
            _txtProfileSsid.Text = "";
            if (_cmbProfileAdapter.Items.Count > 0) _cmbProfileAdapter.SelectedIndex = 0;
            _cmbProfileAction.SelectedIndex = 0;
            if (_cmbProfilePinned.Items.Count > 0) _cmbProfilePinned.SelectedIndex = 0;
            _cmbProfileCategory.SelectedIndex = 0;
            _chkProfileUseDoh.Checked = false;
            _chkProfileEnableDoh.Checked = false;
            _chkProfileUseIpv6.Checked = false;
            _chkProfileEnableIpv6.Checked = false;
            UpdateProfileButtonsState();
            UpdateProfileEditorControlsState();
        }

        private bool TryBuildProfileFromEditor(string existingId, out NetworkProfileRule rule)
        {
            rule = null;
            string name = (_txtProfileName.Text ?? "").Trim();
            string ssid = (_txtProfileSsid.Text ?? "").Trim();
            string adapterId = GetSelectedAdapterId();

            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show(this, "Please enter a Profile Name.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtProfileName.Focus();
                return false;
            }
            if (string.IsNullOrEmpty(ssid) && string.IsNullOrEmpty(adapterId))
            {
                MessageBox.Show(this, "Please specify at least a Match SSID or a Match Adapter.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtProfileSsid.Focus();
                return false;
            }
            if (!string.IsNullOrEmpty(ssid) && !NetworkContextService.IsValidSsid(ssid))
            {
                MessageBox.Show(this, "Match SSID contains invalid control characters.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtProfileSsid.Focus();
                return false;
            }

            NetworkProfileAction action = NetworkProfileAction.UseGlobalPolicy;
            if (_cmbProfileAction.SelectedIndex == 1) action = NetworkProfileAction.PinProvider;
            else if (_cmbProfileAction.SelectedIndex == 2) action = NetworkProfileAction.KeepDhcpPause;
            else if (_cmbProfileAction.SelectedIndex == 3) action = NetworkProfileAction.MonitorOnly;

            string pinnedId = GetSelectedPinnedProviderId();
            if (action == NetworkProfileAction.PinProvider && string.IsNullOrEmpty(pinnedId))
            {
                MessageBox.Show(this, "Please choose a Pinned Provider for the Pin Provider action.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _cmbProfilePinned.Focus();
                return false;
            }

            string categoryOverride = "";
            if (_cmbProfileCategory.SelectedIndex > 0 && _cmbProfileCategory.SelectedItem != null)
            {
                categoryOverride = _cmbProfileCategory.SelectedItem.ToString();
            }

            rule = new NetworkProfileRule();
            rule.Id = !string.IsNullOrEmpty(existingId)
                ? existingId
                : "profile-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            rule.Name = name;
            rule.MatchSsid = ssid;
            rule.MatchAdapterId = adapterId;
            rule.Action = action;
            rule.PinnedProviderId = action == NetworkProfileAction.PinProvider ? pinnedId : "";
            rule.CategoryFilterOverride = categoryOverride;
            rule.UseCustomDohOverride = _chkProfileUseDoh.Checked;
            rule.EnableDohOverride = _chkProfileUseDoh.Checked && _chkProfileEnableDoh.Checked;
            rule.UseCustomIpv6Override = _chkProfileUseIpv6.Checked;
            rule.ConfigureIpv6Override = _chkProfileUseIpv6.Checked && _chkProfileEnableIpv6.Checked;
            return true;
        }

        private void OnProfileAddClick(object sender, EventArgs e)
        {
            NetworkProfileRule rule;
            if (!TryBuildProfileFromEditor(null, out rule))
            {
                return;
            }
            _workingProfiles.Add(rule);
            RefreshProfileList();
            _lstProfiles.SelectedIndex = _workingProfiles.Count - 1;
        }

        private void OnProfileUpdateClick(object sender, EventArgs e)
        {
            int idx = _lstProfiles.SelectedIndex;
            if (idx < 0 || idx >= _workingProfiles.Count)
            {
                return;
            }
            NetworkProfileRule updated;
            if (!TryBuildProfileFromEditor(_workingProfiles[idx].Id, out updated))
            {
                return;
            }
            _workingProfiles[idx] = updated;
            RefreshProfileList();
            _lstProfiles.SelectedIndex = idx;
        }

        private void OnProfileDeleteClick(object sender, EventArgs e)
        {
            int idx = _lstProfiles.SelectedIndex;
            if (idx < 0 || idx >= _workingProfiles.Count)
            {
                return;
            }
            _workingProfiles.RemoveAt(idx);
            ClearProfileEditor();
            RefreshProfileList();
        }

        private string GetSelectedAdapterId()
        {
            AdapterComboItem item = _cmbProfileAdapter.SelectedItem as AdapterComboItem;
            return item != null ? (item.AdapterId ?? "") : "";
        }

        private void SelectAdapterComboById(string adapterId)
        {
            if (string.IsNullOrEmpty(adapterId))
            {
                if (_cmbProfileAdapter.Items.Count > 0) _cmbProfileAdapter.SelectedIndex = 0;
                return;
            }
            for (int i = 0; i < _cmbProfileAdapter.Items.Count; i++)
            {
                AdapterComboItem item = _cmbProfileAdapter.Items[i] as AdapterComboItem;
                if (item != null && string.Equals(item.AdapterId, adapterId, StringComparison.OrdinalIgnoreCase))
                {
                    _cmbProfileAdapter.SelectedIndex = i;
                    return;
                }
            }
            AdapterComboItem added = new AdapterComboItem(adapterId, "Saved Adapter (" + adapterId + ")");
            _cmbProfileAdapter.Items.Add(added);
            _cmbProfileAdapter.SelectedIndex = _cmbProfileAdapter.Items.Count - 1;
        }

        private string GetSelectedPinnedProviderId()
        {
            ProviderComboItem item = _cmbProfilePinned.SelectedItem as ProviderComboItem;
            return item != null && item.Provider != null ? (item.Provider.Id ?? "") : "";
        }

        private void SelectPinnedProviderById(string providerId)
        {
            if (!string.IsNullOrEmpty(providerId))
            {
                for (int i = 0; i < _cmbProfilePinned.Items.Count; i++)
                {
                    ProviderComboItem item = _cmbProfilePinned.Items[i] as ProviderComboItem;
                    if (item != null && item.Provider != null &&
                        string.Equals(item.Provider.Id, providerId, StringComparison.OrdinalIgnoreCase))
                    {
                        _cmbProfilePinned.SelectedIndex = i;
                        return;
                    }
                }
            }
            if (_cmbProfilePinned.Items.Count > 0)
            {
                _cmbProfilePinned.SelectedIndex = 0;
            }
        }

        private void SelectProfileCategory(string category)
        {
            if (string.IsNullOrEmpty(category))
            {
                _cmbProfileCategory.SelectedIndex = 0;
                return;
            }
            for (int i = 1; i < _cmbProfileCategory.Items.Count; i++)
            {
                if (string.Equals(_cmbProfileCategory.Items[i].ToString(), category, StringComparison.OrdinalIgnoreCase))
                {
                    _cmbProfileCategory.SelectedIndex = i;
                    return;
                }
            }
            _cmbProfileCategory.SelectedIndex = 0;
        }

        // =====================================================================
        // Tab 3 Actions (Benchmark & Provider Pool)
        // =====================================================================
        private void OnPoolItemToggled(object sender, EventArgs e)
        {
            SyncDisabledListFromChecklist();
        }

        private void SetAllPoolChecked(bool enabled)
        {
            int count = _lstProviderPool.Items.Count;
            for (int i = 0; i < count; i++)
            {
                ProviderPoolEntry entry = _lstProviderPool.Items[i] as ProviderPoolEntry;
                if (entry != null)
                {
                    entry.Enabled = enabled;
                }
            }
            _lstProviderPool.Invalidate();
            SyncDisabledListFromChecklist();
        }

        private void SyncDisabledListFromChecklist()
        {
            _workingDisabledIds.Clear();
            int enabledCount = 0;
            int total = _lstProviderPool.Items.Count;
            for (int i = 0; i < total; i++)
            {
                ProviderPoolEntry entry = _lstProviderPool.Items[i] as ProviderPoolEntry;
                if (entry == null || entry.Provider == null)
                {
                    continue;
                }
                if (entry.Enabled)
                {
                    enabledCount++;
                }
                else if (!string.IsNullOrEmpty(entry.Provider.Id))
                {
                    _workingDisabledIds.Add(entry.Provider.Id.Trim());
                }
            }
            UpdatePoolCountLabel(enabledCount, total);
        }

        // =====================================================================
        // Tab 4 Actions (Custom DNS & Import/Export/Reset)
        // =====================================================================
        private void RefreshCustomList()
        {
            int prev = _lstCustom.SelectedIndex;
            _lstCustom.Items.Clear();
            for (int i = 0; i < _workingCustom.Count; i++)
            {
                DnsProvider p = _workingCustom[i];
                string v6Suffix = !string.IsNullOrEmpty(p.PrimaryIPv6) ? " + IPv6" : "";
                _lstCustom.Items.Add(string.Format("{0} ({1}{2})", p.Name, p.GetIpDisplay(), v6Suffix));
            }
            if (prev >= 0 && prev < _lstCustom.Items.Count)
            {
                _lstCustom.SelectedIndex = prev;
            }
            UpdateCustomButtonsState();
        }

        private void UpdateCustomButtonsState()
        {
            bool hasSel = _lstCustom.SelectedIndex >= 0 && _lstCustom.SelectedIndex < _workingCustom.Count;
            _btnCustomRemove.Enabled = hasSel;
            _btnCustomUpdate.Enabled = hasSel;
        }

        private void OnCustomListSelectionChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents)
            {
                return;
            }
            UpdateCustomButtonsState();
            int idx = _lstCustom.SelectedIndex;
            if (idx < 0 || idx >= _workingCustom.Count)
            {
                return;
            }
            DnsProvider p = _workingCustom[idx];
            _txtCustomName.Text = p.Name ?? "";
            _txtCustomPrimaryV4.Text = p.PrimaryIPv4 ?? "";
            _txtCustomSecondaryV4.Text = p.SecondaryIPv4 ?? "";
            _txtCustomPrimaryV6.Text = p.PrimaryIPv6 ?? "";
            _txtCustomSecondaryV6.Text = p.SecondaryIPv6 ?? "";
            _txtCustomDoh.Text = p.DohTemplate ?? "";
            SelectCustomCategory(p.Categories);
        }

        private void SelectCustomCategory(DnsCategory cat)
        {
            string target = "Unfiltered";
            if ((cat & DnsCategory.AdBlocking) == DnsCategory.AdBlocking) target = "AdBlocking";
            else if ((cat & DnsCategory.Security) == DnsCategory.Security) target = "Security";
            else if ((cat & DnsCategory.Privacy) == DnsCategory.Privacy) target = "Privacy";
            else if ((cat & DnsCategory.Family) == DnsCategory.Family) target = "Family";

            for (int i = 0; i < _cmbCustomCategory.Items.Count; i++)
            {
                if (string.Equals(_cmbCustomCategory.Items[i].ToString(), target, StringComparison.OrdinalIgnoreCase))
                {
                    _cmbCustomCategory.SelectedIndex = i;
                    return;
                }
            }
            _cmbCustomCategory.SelectedIndex = 0;
        }

        private void ClearCustomEditor()
        {
            _lstCustom.SelectedIndex = -1;
            _txtCustomName.Text = "";
            _txtCustomPrimaryV4.Text = "";
            _txtCustomSecondaryV4.Text = "";
            _txtCustomPrimaryV6.Text = "";
            _txtCustomSecondaryV6.Text = "";
            _txtCustomDoh.Text = "";
            _cmbCustomCategory.SelectedIndex = 0;
            UpdateCustomButtonsState();
        }

        private bool TryBuildCustomProviderFromEditor(string existingId, out DnsProvider provider)
        {
            provider = null;
            string name = (_txtCustomName.Text ?? "").Trim();
            string primaryV4 = (_txtCustomPrimaryV4.Text ?? "").Trim();
            string secondaryV4 = (_txtCustomSecondaryV4.Text ?? "").Trim();
            string primaryV6 = (_txtCustomPrimaryV6.Text ?? "").Trim();
            string secondaryV6 = (_txtCustomSecondaryV6.Text ?? "").Trim();
            string doh = (_txtCustomDoh.Text ?? "").Trim();

            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show(this, "Please enter a provider name.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtCustomName.Focus();
                return false;
            }
            if (!NetworkDnsManager.IsValidIpv4(primaryV4))
            {
                MessageBox.Show(this, "Please enter a valid dotted-quad IPv4 address for Primary IPv4.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtCustomPrimaryV4.Focus();
                return false;
            }
            if (!string.IsNullOrEmpty(secondaryV4) && !NetworkDnsManager.IsValidIpv4(secondaryV4))
            {
                MessageBox.Show(this, "Secondary IPv4 address is invalid.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtCustomSecondaryV4.Focus();
                return false;
            }
            if (!string.IsNullOrEmpty(primaryV6) && !NetworkDnsManager.IsValidIpv6(primaryV6))
            {
                MessageBox.Show(this, "Primary IPv6 address is invalid.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtCustomPrimaryV6.Focus();
                return false;
            }
            if (!string.IsNullOrEmpty(secondaryV6) && !NetworkDnsManager.IsValidIpv6(secondaryV6))
            {
                MessageBox.Show(this, "Secondary IPv6 address is invalid.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtCustomSecondaryV6.Focus();
                return false;
            }
            if (!string.IsNullOrEmpty(doh) && !NetworkDnsManager.IsValidDohTemplate(doh))
            {
                MessageBox.Show(this, "DoH Template URL must be a valid https:// URL without spaces or quotes.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtCustomDoh.Focus();
                return false;
            }

            DnsCategory cat = DnsCategory.Unfiltered;
            string catName = _cmbCustomCategory.SelectedItem != null ? _cmbCustomCategory.SelectedItem.ToString() : "Unfiltered";
            if (catName == "AdBlocking") cat = DnsCategory.AdBlocking;
            else if (catName == "Security") cat = DnsCategory.Security;
            else if (catName == "Privacy") cat = DnsCategory.Privacy;
            else if (catName == "Family") cat = DnsCategory.Family;

            string id = !string.IsNullOrEmpty(existingId)
                ? existingId
                : "custom-" + Guid.NewGuid().ToString("N").Substring(0, 8);

            provider = new DnsProvider(
                id, name, primaryV4, secondaryV4, primaryV6, secondaryV6, doh,
                cat, "User-defined custom DNS server.", false, true, true);
            return true;
        }

        private void OnCustomAddClick(object sender, EventArgs e)
        {
            DnsProvider custom;
            if (!TryBuildCustomProviderFromEditor(null, out custom))
            {
                return;
            }
            _workingCustom.Add(custom);
            RefreshCustomList();
            RefreshProviderDependentUi();
            ClearCustomEditor();
            _txtCustomName.Focus();
        }

        private void OnCustomUpdateClick(object sender, EventArgs e)
        {
            int idx = _lstCustom.SelectedIndex;
            if (idx < 0 || idx >= _workingCustom.Count)
            {
                return;
            }
            DnsProvider updated;
            if (!TryBuildCustomProviderFromEditor(_workingCustom[idx].Id, out updated))
            {
                return;
            }
            _workingCustom[idx] = updated;
            RefreshCustomList();
            RefreshProviderDependentUi();
            RefreshFailoverChainList();
            RefreshProfileList();
            _lstCustom.SelectedIndex = idx;
        }

        private void OnCustomRemoveClick(object sender, EventArgs e)
        {
            int idx = _lstCustom.SelectedIndex;
            if (idx < 0 || idx >= _workingCustom.Count)
            {
                return;
            }
            string removedId = _workingCustom[idx].Id;
            _workingCustom.RemoveAt(idx);

            if (!string.IsNullOrEmpty(removedId))
            {
                _workingFailoverIds.RemoveAll(delegate(string s)
                {
                    return string.Equals(s, removedId, StringComparison.OrdinalIgnoreCase);
                });
                _workingDisabledIds.RemoveAll(delegate(string s)
                {
                    return string.Equals(s, removedId, StringComparison.OrdinalIgnoreCase);
                });
            }

            ClearCustomEditor();
            RefreshCustomList();
            RefreshProviderDependentUi();
            RefreshFailoverChainList();
        }

        private void OnImportJsonClick(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Import VernierDNS Settings";
                ofd.Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*";
                ofd.DefaultExt = "json";
                if (ofd.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    AppSettings imported = SettingsStore.ImportFromFile(ofd.FileName);
                    InitializeWorkingCopies(imported);
                    LoadFromWorkingState();
                    MessageBox.Show(this,
                        "Settings imported into this dialog. Review your tabs and click Save Settings to apply.",
                        "Import Settings", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this,
                        "Could not import settings file:\r\n\r\n" + ex.Message,
                        "Import Settings Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnExportJsonClick(object sender, EventArgs e)
        {
            AppSettings snapshot;
            if (!TryBuildValidatedSettings(out snapshot))
            {
                return;
            }

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "Export VernierDNS Settings";
                sfd.Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*";
                sfd.DefaultExt = "json";
                sfd.FileName = "vernierdns-settings.json";
                if (sfd.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    bool ok = SettingsStore.ExportToFile(snapshot, sfd.FileName);
                    if (!ok)
                    {
                        MessageBox.Show(this,
                            "Could not write the settings JSON file. Check the destination path and permissions.",
                            "Export Settings Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    else
                    {
                        MessageBox.Show(this,
                            "Settings exported successfully.",
                            "Export Settings", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this,
                        "Could not export settings file:\r\n\r\n" + ex.Message,
                        "Export Settings Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnResetDefaultsClick(object sender, EventArgs e)
        {
            DialogResult confirm = MessageBox.Show(this,
                "Reset all policies, network profiles, benchmark options, custom DNS servers, and system preferences to defaults?\r\n\r\nClick Save Settings afterwards to persist.",
                "Reset Defaults", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes)
            {
                return;
            }

            AppSettings defaults = new AppSettings();
            defaults.ThemeMode = _workingBase != null ? _workingBase.ThemeMode : _settings.ThemeMode;
            InitializeWorkingCopies(defaults);
            LoadFromWorkingState();
        }

        // =====================================================================
        // Validation & Save
        // =====================================================================
        private bool TryBuildValidatedSettings(out AppSettings target)
        {
            target = CloneSettingsShallow(_workingBase);

            // Tab 1 validation
            double jitterWeight;
            if (!TryParseDoubleInRange(_txtJitterWeight.Text, 0.0, 10.0, out jitterWeight))
            {
                SelectTab(0);
                MessageBox.Show(this, "Jitter Weight must be a number between 0 and 10.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtJitterWeight.Focus();
                return false;
            }

            double lossPenalty;
            if (!TryParseDoubleInRange(_txtLossPenalty.Text, 0.0, 50.0, out lossPenalty))
            {
                SelectTab(0);
                MessageBox.Show(this, "Loss Penalty must be a number between 0 and 50.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtLossPenalty.Focus();
                return false;
            }

            double maxLossPct;
            if (!TryParseDoubleInRange(_txtMaxLoss.Text, 0.0, 100.0, out maxLossPct))
            {
                SelectTab(0);
                MessageBox.Show(this, "Max Loss % must be a number between 0 and 100.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtMaxLoss.Focus();
                return false;
            }

            // Tab 3 validation
            int timeoutMs;
            if (!int.TryParse((_txtTimeoutMs.Text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out timeoutMs) ||
                timeoutMs < 300 || timeoutMs > 5000)
            {
                SelectTab(2);
                MessageBox.Show(this, "Timeout ms must be a whole number between 300 and 5000.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtTimeoutMs.Focus();
                return false;
            }

            int maxConc;
            if (!int.TryParse((_txtMaxConcurrency.Text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out maxConc) ||
                maxConc < 1 || maxConc > 16)
            {
                SelectTab(2);
                MessageBox.Show(this, "Threads (Max Concurrency) must be a whole number between 1 and 16.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtMaxConcurrency.Focus();
                return false;
            }

            List<string> domains = new List<string>();
            HashSet<string> seenDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string rawDomains = _txtCustomDomains.Text ?? "";
            string[] lines = rawDomains.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string norm = DnsInspectorService.NormalizeDomain(lines[i]).ToLowerInvariant();
                if (norm.Length == 0)
                {
                    continue;
                }
                if (!DnsInspectorService.IsValidDomain(norm) || norm.IndexOf('.') < 0)
                {
                    SelectTab(2);
                    MessageBox.Show(this,
                        string.Format("Invalid custom test domain: '{0}'. Enter one valid domain name per line (e.g., cloudflare.com).", lines[i].Trim()),
                        "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _txtCustomDomains.Focus();
                    return false;
                }
                if (seenDomains.Add(norm))
                {
                    domains.Add(norm);
                }
            }

            // Copy Tab 1
            SwitchPolicyMode mode = SwitchPolicyMode.FastestInPool;
            if (_cmbSwitchMode.SelectedIndex == 1) mode = SwitchPolicyMode.FailoverOnly;
            else if (_cmbSwitchMode.SelectedIndex == 2) mode = SwitchPolicyMode.ManualOnly;
            target.SwitchMode = mode;
            target.FailoverChainIds = new List<string>(_workingFailoverIds);
            target.RecoverToPrimary = _chkRecoverToPrimary.Checked;
            target.PauseOnVpn = _chkPauseOnVpn.Checked;
            target.PauseOnCaptivePortal = _chkPauseOnCaptive.Checked;
            target.NotifyOnFailover = _chkNotifyFailover.Checked;
            target.NotifyOnHijack = _chkNotifyHijack.Checked;

            target.Scoring.JitterWeight = jitterWeight;
            target.Scoring.LossPenaltyWeight = lossPenalty;
            target.Scoring.MaxAllowedLossPct = maxLossPct;
            target.Scoring.RequireDoh = _chkRequireDoh.Checked;
            target.Scoring.RequireNoLogs = _chkRequireNoLogs.Checked;
            target.Scoring.RequireDnssec = _chkRequireDnssec.Checked;

            // Copy Tab 2
            target.NetworkProfiles = CloneProfiles(_workingProfiles);

            // Copy Tab 3
            BenchmarkTransportMode tmode = BenchmarkTransportMode.UdpAndDoh;
            if (_cmbTransportMode.SelectedIndex == 0) tmode = BenchmarkTransportMode.UdpOnly;
            else if (_cmbTransportMode.SelectedIndex == 1) tmode = BenchmarkTransportMode.DohPreferred;
            target.Benchmark.TransportMode = tmode;
            target.Benchmark.QueriesPerDomain = Math.Max(1, Math.Min(5, _cmbQueriesPerDomain.SelectedIndex + 1));
            target.Benchmark.TimeoutMs = timeoutMs;
            target.Benchmark.MaxConcurrency = maxConc;
            target.Benchmark.IncludeUncachedProbe = _chkIncludeUncached.Checked;
            target.Benchmark.VerifyDnssec = _chkVerifyDnssec.Checked;
            target.Benchmark.CustomDomains = domains;

            SyncDisabledListFromChecklist();
            target.DisabledProviderIds = new List<string>(_workingDisabledIds);

            // Copy Tab 4
            target.ConfigureIpv6 = _chkIpv6.Checked;
            target.EnableDoh = _chkEnableDoh.Checked;
            target.RescanOnNetworkChange = _chkRescanNetwork.Checked;
            target.StartMinimizedToTray = _chkStartMinimized.Checked;
            target.MinimizeToTrayOnClose = _chkMinimizeToTray.Checked;
            target.CustomProviders = CloneProviders(_workingCustom);

            target = SettingsStore.Sanitize(target);
            return true;
        }

        private static bool TryParseDoubleInRange(string text, double min, double max, out double value)
        {
            string trimmed = (text ?? "").Trim();
            bool parsed = double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
                          double.TryParse(trimmed, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
            if (!parsed || double.IsNaN(value) || double.IsInfinity(value))
            {
                return false;
            }
            return value >= min && value <= max;
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            AppSettings validated;
            if (!TryBuildValidatedSettings(out validated))
            {
                return;
            }

            // Copy all validated values into the caller's AppSettings instance in place
            _settings.SelectedAdapterId = validated.SelectedAdapterId;
            _settings.CategoryFilter = validated.CategoryFilter;
            _settings.AutoSwitchEnabled = validated.AutoSwitchEnabled;
            _settings.ScanIntervalMinutes = validated.ScanIntervalMinutes;
            _settings.SwitchThresholdMs = validated.SwitchThresholdMs;
            _settings.RescanOnNetworkChange = validated.RescanOnNetworkChange;
            _settings.EnableDoh = validated.EnableDoh;
            _settings.ConfigureIpv6 = validated.ConfigureIpv6;
            _settings.StartMinimizedToTray = validated.StartMinimizedToTray;
            _settings.MinimizeToTrayOnClose = validated.MinimizeToTrayOnClose;
            _settings.ThemeMode = validated.ThemeMode;
            _settings.CustomProviders = validated.CustomProviders;

            _settings.SwitchMode = validated.SwitchMode;
            _settings.FailoverChainIds = validated.FailoverChainIds;
            _settings.RecoverToPrimary = validated.RecoverToPrimary;
            _settings.DisabledProviderIds = validated.DisabledProviderIds;
            _settings.PauseOnVpn = validated.PauseOnVpn;
            _settings.PauseOnCaptivePortal = validated.PauseOnCaptivePortal;
            _settings.NotifyOnFailover = validated.NotifyOnFailover;
            _settings.NotifyOnHijack = validated.NotifyOnHijack;
            _settings.Scoring = validated.Scoring;
            _settings.Benchmark = validated.Benchmark;
            _settings.NetworkProfiles = validated.NetworkProfiles;

            bool wantStartup = _chkStartWindows.Checked;
            if (wantStartup != _settings.StartWithWindows)
            {
                bool ok = NetworkDnsManager.SetStartWithWindows(wantStartup, Application.ExecutablePath);
                if (!ok)
                {
                    MessageBox.Show(this,
                        wantStartup
                            ? "Could not register Windows startup task. Please elevate VernierDNS as Administrator first."
                            : "Could not remove Windows startup task. Please elevate VernierDNS as Administrator first.",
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

        // =====================================================================
        // Helper Item Types & Owner-Drawn Checklist
        // =====================================================================
        private class ProviderComboItem
        {
            public DnsProvider Provider { get; private set; }

            public ProviderComboItem(DnsProvider provider)
            {
                Provider = provider;
            }

            public override string ToString()
            {
                if (Provider == null)
                {
                    return "";
                }
                return string.Format("{0} ({1})", Provider.Name, Provider.PrimaryIPv4);
            }
        }

        private class AdapterComboItem
        {
            public string AdapterId { get; private set; }
            public string DisplayName { get; private set; }

            public AdapterComboItem(string adapterId, string displayName)
            {
                AdapterId = adapterId ?? "";
                DisplayName = displayName ?? "";
            }

            public override string ToString()
            {
                return DisplayName;
            }
        }

        private class ProviderPoolEntry
        {
            public DnsProvider Provider { get; private set; }
            public bool Enabled { get; set; }

            public ProviderPoolEntry(DnsProvider provider, bool enabled)
            {
                Provider = provider;
                Enabled = enabled;
            }

            public override string ToString()
            {
                return Provider != null ? Provider.Name : "";
            }
        }

        private class ProviderChecklistBox : ListBox
        {
            public event EventHandler ItemCheckToggled;

            public ProviderChecklistBox()
            {
                DrawMode = DrawMode.OwnerDrawFixed;
                ItemHeight = 28;
                IntegralHeight = false;
                BorderStyle = BorderStyle.FixedSingle;
                BackColor = DarkTheme.BgCardAlt;
                ForeColor = DarkTheme.TextPrimary;
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left && e.Clicks == 1)
                {
                    int idx = IndexFromPoint(e.Location);
                    if (idx >= 0 && idx < Items.Count)
                    {
                        SelectedIndex = idx;
                        ToggleIndex(idx);
                    }
                }
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Space && SelectedIndex >= 0 && SelectedIndex < Items.Count)
                {
                    ToggleIndex(SelectedIndex);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    return;
                }
                base.OnKeyDown(e);
            }

            private void ToggleIndex(int index)
            {
                ProviderPoolEntry entry = Items[index] as ProviderPoolEntry;
                if (entry == null)
                {
                    return;
                }
                entry.Enabled = !entry.Enabled;
                Invalidate(GetItemRectangle(index));
                if (ItemCheckToggled != null)
                {
                    ItemCheckToggled(this, EventArgs.Empty);
                }
            }

            protected override void OnDrawItem(DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= Items.Count)
                {
                    return;
                }

                ProviderPoolEntry entry = Items[e.Index] as ProviderPoolEntry;
                if (entry == null || entry.Provider == null)
                {
                    return;
                }

                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color bg = selected
                    ? DarkTheme.BgHover
                    : (e.Index % 2 == 1 ? DarkTheme.BgRowAlt : DarkTheme.BgCardAlt);

                using (SolidBrush bgBrush = new SolidBrush(bg))
                {
                    g.FillRectangle(bgBrush, e.Bounds);
                }

                int boxSize = 16;
                int boxY = e.Bounds.Y + Math.Max(2, (e.Bounds.Height - boxSize) / 2);
                Rectangle boxRect = new Rectangle(e.Bounds.X + 8, boxY, boxSize, boxSize);

                Color boxFill = entry.Enabled ? DarkTheme.Accent : DarkTheme.BgCard;
                Color boxBorder = entry.Enabled ? DarkTheme.Accent : DarkTheme.Border;

                using (GraphicsPath bp = DarkTheme.CreateRoundedRect(boxRect, 4))
                using (SolidBrush fillBrush = new SolidBrush(boxFill))
                using (Pen borderPen = new Pen(boxBorder, 1.2f))
                {
                    g.FillPath(fillBrush, bp);
                    g.DrawPath(borderPen, bp);
                }

                if (entry.Enabled)
                {
                    using (Pen checkPen = new Pen(DarkTheme.AccentText, 2f))
                    {
                        checkPen.StartCap = LineCap.Round;
                        checkPen.EndCap = LineCap.Round;
                        checkPen.LineJoin = LineJoin.Round;
                        g.DrawLines(checkPen, new Point[]
                        {
                            new Point(boxRect.X + 3, boxRect.Y + 8),
                            new Point(boxRect.X + 7, boxRect.Y + 12),
                            new Point(boxRect.X + 13, boxRect.Y + 4)
                        });
                    }
                }

                int textLeft = boxRect.Right + 10;
                int rightTextWidth = 108;
                int nameWidth = Math.Max(40, e.Bounds.Width - textLeft - rightTextWidth - 8);

                Rectangle nameRect = new Rectangle(textLeft, e.Bounds.Y, nameWidth, e.Bounds.Height);
                Color nameColor = entry.Enabled ? DarkTheme.TextPrimary : DarkTheme.TextMuted;
                TextRenderer.DrawText(g, entry.Provider.Name ?? "", Font, nameRect, nameColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                Rectangle ipRect = new Rectangle(e.Bounds.Right - rightTextWidth - 6, e.Bounds.Y, rightTextWidth, e.Bounds.Height);
                TextRenderer.DrawText(g, entry.Provider.PrimaryIPv4 ?? "", Font, ipRect, DarkTheme.TextMuted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                if (Focused && selected && ShowFocusCues)
                {
                    Rectangle focusRect = new Rectangle(e.Bounds.X + 1, e.Bounds.Y + 1, Math.Max(4, e.Bounds.Width - 3), Math.Max(4, e.Bounds.Height - 3));
                    using (Pen focusPen = new Pen(DarkTheme.FocusRing, 2f))
                    {
                        g.DrawRectangle(focusPen, focusRect);
                    }
                }
            }
        }
    }
}
