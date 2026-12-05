using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VernierDNS
{
    public class MainForm : Form
    {
        private AppSettings _settings;
        private List<AdapterInfo> _adapters;
        private AdapterInfo _selectedAdapter;
        private List<BenchmarkResult> _lastResults;
        private DnsLeakReport _lastLeakReport;
        private List<string> _activityLog;
        private Icon _appIcon;
        private ImageList _rowHeightSpacer;

        private bool _isScanning;
        private bool _isLeakTesting;
        private bool _isExiting;
        private bool _suppressUiEvents;
        private bool _isAdmin;
        private string _activeView; // "Benchmark" or "LeakTest"
        private string _searchQuery;
        private int _sortColumn;
        private bool _sortAscending;
        private CancellationTokenSource _scanCts;
        private CancellationTokenSource _leakCts;
        private int _secondsUntilNextScan;
        private DateTime _lastScanTimeLocal;
        private string _errorActionType;

        private System.Windows.Forms.Timer _tickTimer;
        private System.Windows.Forms.Timer _networkDebounceTimer;
        private System.Windows.Forms.Timer _startupScanTimer;
        private EventWaitHandle _showWindowEvent;

        private readonly Font _fontBase = new Font("Segoe UI", 9.5f);
        private readonly Font _fontHeader = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        private readonly Font _fontBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        private readonly Font _fontTitle = new Font("Segoe UI", 16.5f, FontStyle.Bold);
        private readonly Font _fontSubTitle = new Font("Segoe UI", 12.5f, FontStyle.Bold);
        private readonly Font _fontActionPrimary = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        private readonly Font _fontStatus = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        private readonly Font _fontSmall = new Font("Segoe UI", 8.5f);
        private readonly Font _fontSmallBold = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        private readonly Font _fontMono = new Font("Consolas", 9.0f);
        private readonly Font _fontMonoBold = new Font("Consolas", 9.5f, FontStyle.Bold);
        private readonly Font _fontMonoLarge = new Font("Consolas", 10.5f, FontStyle.Bold);

        // Hero Controls
        private RoundedPanel _pnlHero;
        private Label _lblAdapter;
        private ThemedComboBox _cmbAdapter;
        private ModernButton _btnRefreshAdapters;
        private Label _lblAdminBadge;
        private ModernButton _btnElevate;
        private ModernButton _btnThemeToggle;
        private Label _lblActiveTitle;
        private PictureBox _picActiveProvider;
        private Label _lblActiveProvider;
        private Label _lblActiveIps;
        private Label _lblActiveMeta;
        private ModernButton _btnScanAndSwitch;
        private ModernButton _btnScanOnly;
        private ModernButton _btnRestoreDhcp;

        // Tab Strip & Quick Filter
        private Panel _pnlTabs;
        private ModernButton _btnTabBenchmark;
        private ModernButton _btnTabLeakTest;
        private Label _lblSearch;
        private TextBox _txtSearch;
        private ModernButton _btnClearSearch;

        // Control Strip (Benchmark View)
        private RoundedPanel _pnlControls;
        private Label _lblCat;
        private ThemedComboBox _cmbCategory;
        private ThemedCheckBox _chkAutoSwitch;
        private Label _lblEvery;
        private ThemedComboBox _cmbInterval;
        private Label _lblThresh;
        private ThemedComboBox _cmbThreshold;
        private ThemedCheckBox _chkDoh;
        private ModernButton _btnSettings;

        // Error & Empty State Banners
        private RoundedPanel _pnlErrorBanner;
        private Label _lblErrorText;
        private ModernButton _btnErrorAction;
        private ModernButton _btnErrorDismiss;

        private RoundedPanel _pnlEmptyBanner;
        private Label _lblEmptyBannerText;
        private ModernButton _btnEmptyBannerAction;

        private RoundedPanel _pnlZeroMatchOverlay;
        private Label _lblZeroMatchTitle;
        private Label _lblZeroMatchBody;
        private ModernButton _btnZeroMatchReset;

        // Benchmark ListView
        private BufferedListView _listResults;
        private ContextMenuStrip _rowMenu;
        private ToolStripMenuItem _miSwitchRow;
        private ToolStripMenuItem _miCopyIps;
        private ToolStripMenuItem _miBenchmarkSingle;

        // DNS Leak Test View
        private RoundedPanel _pnlLeakSummary;
        private Label _lblLeakTitle;
        private Label _lblLeakBadge;
        private Label _lblLeakDetail;
        private Label _lblLeakRecommendation;
        private Label _lblLeakMeta;
        private ModernButton _btnRunLeakTest;
        private ModernButton _btnCopyLeakReport;
        private RoundedPanel _pnlLeakEmptyBanner;
        private Label _lblLeakEmptyText;
        private BufferedListView _listLeakResolvers;

        // Footer
        private RoundedPanel _pnlFooter;
        private Panel _pnlProgressTrack;
        private Panel _pnlProgressFill;
        private Label _lblScanStatus;
        private Label _lblCountdown;
        private ModernButton _btnActivityLog;

        // System Tray
        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _trayOpenItem;
        private ToolStripMenuItem _trayAutoSwitchItem;

        public MainForm(bool startMinimized, EventWaitHandle showWindowEvent)
        {
            _showWindowEvent = showWindowEvent;
            _settings = SettingsStore.Load(null);
            DarkTheme.SetTheme(_settings.ThemeMode);

            _adapters = new List<AdapterInfo>();
            _lastResults = new List<BenchmarkResult>();
            _activityLog = new List<string>();
            _appIcon = AppIconGenerator.CreateAppIcon(64);
            _rowHeightSpacer = new ImageList();
            _rowHeightSpacer.ImageSize = new Size(1, 36);
            _rowHeightSpacer.ColorDepth = ColorDepth.Depth32Bit;

            _secondsUntilNextScan = _settings.ScanIntervalMinutes * 60;
            _isAdmin = NetworkDnsManager.IsAdministrator();
            _errorActionType = "";
            _activeView = "Benchmark";
            _searchQuery = "";
            _sortColumn = 0;
            _sortAscending = true;

            InitializeUi();
            InitializeTray();
            InitializeTimers();
            WireNetworkEvents();

            LoadAdaptersAndState();
            ApplySettingsToControls();
            PopulateInitialRows();
            ApplyTheme();
            UpdateMiddleLayout();
            AdjustListColumns();

            if (startMinimized)
            {
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
                Hide();
            }

            if (_settings.AutoSwitchEnabled)
            {
                _startupScanTimer.Start();
            }

            LogEvent("VernierDNS started. Ready.");
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DarkTheme.EnableDarkTitleBar(Handle);
            DarkTheme.ApplyControlDarkChrome(_listResults);
            DarkTheme.ApplyControlDarkChrome(_listLeakResolvers);
            DarkTheme.ApplyControlDarkChrome(_txtSearch);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ActiveControl = _listResults;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_scanCts != null)
                {
                    _scanCts.Dispose();
                    _scanCts = null;
                }
                if (_leakCts != null)
                {
                    _leakCts.Dispose();
                    _leakCts = null;
                }
                if (_tickTimer != null) _tickTimer.Dispose();
                if (_networkDebounceTimer != null) _networkDebounceTimer.Dispose();
                if (_startupScanTimer != null) _startupScanTimer.Dispose();
                if (_trayIcon != null) _trayIcon.Dispose();
                if (_trayMenu != null) _trayMenu.Dispose();
                if (_rowMenu != null) _rowMenu.Dispose();
                if (_appIcon != null) _appIcon.Dispose();
                if (_rowHeightSpacer != null) _rowHeightSpacer.Dispose();

                ProviderIconRenderer.DisposeCache();

                _fontBase.Dispose();
                _fontHeader.Dispose();
                _fontBold.Dispose();
                _fontTitle.Dispose();
                _fontSubTitle.Dispose();
                _fontActionPrimary.Dispose();
                _fontStatus.Dispose();
                _fontSmall.Dispose();
                _fontSmallBold.Dispose();
                _fontMono.Dispose();
                _fontMonoBold.Dispose();
                _fontMonoLarge.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F5)
            {
                if (_activeView == "LeakTest")
                {
                    if (!_isLeakTesting)
                    {
                        OnRunLeakTestClick(this, EventArgs.Empty);
                    }
                }
                else if (!_isScanning && _btnScanOnly.Enabled)
                {
                    OnScanOnlyClick(this, EventArgs.Empty);
                }
                return true;
            }
            if (keyData == (Keys.Control | Keys.Shift | Keys.S))
            {
                if (!_isScanning && _btnScanAndSwitch.Enabled)
                {
                    SwitchActiveView("Benchmark");
                    OnScanAndSwitchClick(this, EventArgs.Empty);
                }
                return true;
            }
            if (keyData == (Keys.Control | Keys.D1) || keyData == (Keys.Control | Keys.NumPad1))
            {
                SwitchActiveView("Benchmark");
                return true;
            }
            if (keyData == (Keys.Control | Keys.D2) || keyData == (Keys.Control | Keys.NumPad2))
            {
                SwitchActiveView("LeakTest");
                return true;
            }
            if (keyData == (Keys.Control | Keys.T))
            {
                ToggleTheme();
                return true;
            }
            if (keyData == (Keys.Control | Keys.L))
            {
                OnActivityLogClick(this, EventArgs.Empty);
                return true;
            }
            if (keyData == Keys.Escape)
            {
                if (_isScanning)
                {
                    CancelActiveScan();
                    return true;
                }
                if (_isLeakTesting)
                {
                    CancelLeakTest();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void InitializeUi()
        {
            Text = "VernierDNS: DNS Benchmark, Auto-Switcher and Leak Test";
            Icon = _appIcon;
            ClientSize = new Size(1220, 780);
            MinimumSize = new Size(1040, 660);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            BackColor = DarkTheme.BgRoot;
            ForeColor = DarkTheme.TextPrimary;
            Font = _fontBase;

            // 1. Hero Instrument Panel
            _pnlHero = new RoundedPanel();
            _pnlHero.Location = new Point(16, 14);
            _pnlHero.Size = new Size(1188, 154);
            _pnlHero.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlHero.TabIndex = 0;
            Controls.Add(_pnlHero);

            _lblAdapter = MakeLabel("Network adapter", _fontSmallBold, 18, 12);
            _pnlHero.Controls.Add(_lblAdapter);

            _cmbAdapter = new ThemedComboBox();
            _cmbAdapter.Location = new Point(18, 32);
            _cmbAdapter.Size = new Size(370, 28);
            _cmbAdapter.TabIndex = 0;
            _cmbAdapter.AccessibleName = "Network adapter";
            _cmbAdapter.AccessibleDescription = "Selects the Windows network interface to monitor and configure.";
            _cmbAdapter.SelectedIndexChanged += OnAdapterChanged;
            _pnlHero.Controls.Add(_cmbAdapter);

            _btnRefreshAdapters = new ModernButton();
            _btnRefreshAdapters.Text = "Refresh";
            _btnRefreshAdapters.Location = new Point(396, 32);
            _btnRefreshAdapters.Size = new Size(76, 28);
            _btnRefreshAdapters.Font = _fontSmallBold;
            _btnRefreshAdapters.TabIndex = 1;
            _btnRefreshAdapters.AccessibleName = "Refresh network adapters";
            _btnRefreshAdapters.AccessibleDescription = "Re-reads active network adapters and current DNS settings.";
            _btnRefreshAdapters.Click += delegate { LoadAdaptersAndState(); RefreshListViewColors(); };
            _pnlHero.Controls.Add(_btnRefreshAdapters);

            _lblAdminBadge = MakeLabel("Admin: Elevated", _fontSmallBold, 482, 37);
            _lblAdminBadge.AutoSize = false;
            _lblAdminBadge.Size = new Size(134, 20);
            _lblAdminBadge.Visible = _isAdmin;
            _lblAdminBadge.AccessibleName = "Privilege status";
            _pnlHero.Controls.Add(_lblAdminBadge);

            _btnElevate = new ModernButton();
            _btnElevate.Text = "Elevate as Admin";
            _btnElevate.Location = new Point(482, 32);
            _btnElevate.Size = new Size(134, 28);
            _btnElevate.Font = _fontSmallBold;
            _btnElevate.TabIndex = 2;
            _btnElevate.Visible = !_isAdmin;
            _btnElevate.AccessibleName = "Elevate as Administrator";
            _btnElevate.AccessibleDescription = "Relaunches VernierDNS with Administrator privileges to allow changing system DNS.";
            _btnElevate.Click += OnElevateClick;
            _pnlHero.Controls.Add(_btnElevate);

            _btnThemeToggle = new ModernButton();
            _btnThemeToggle.Text = "Switch to Light";
            _btnThemeToggle.Location = new Point(624, 32);
            _btnThemeToggle.Size = new Size(112, 28);
            _btnThemeToggle.Font = _fontSmallBold;
            _btnThemeToggle.TabIndex = 3;
            _btnThemeToggle.AccessibleName = "Switch Theme";
            _btnThemeToggle.AccessibleDescription = "Toggles between Dark and Light color themes (Ctrl+T).";
            _btnThemeToggle.Click += delegate { ToggleTheme(); };
            _pnlHero.Controls.Add(_btnThemeToggle);

            _lblActiveTitle = MakeLabel("Active DNS resolver", _fontSmallBold, 18, 72);
            _pnlHero.Controls.Add(_lblActiveTitle);

            _picActiveProvider = new PictureBox();
            _picActiveProvider.Location = new Point(18, 94);
            _picActiveProvider.Size = new Size(32, 32);
            _picActiveProvider.SizeMode = PictureBoxSizeMode.CenterImage;
            _picActiveProvider.BackColor = Color.Transparent;
            _pnlHero.Controls.Add(_picActiveProvider);

            _lblActiveProvider = MakeLabel("Detecting...", _fontTitle, 58, 92);
            _lblActiveProvider.AutoSize = false;
            _lblActiveProvider.Size = new Size(640, 32);
            _pnlHero.Controls.Add(_lblActiveProvider);

            _lblActiveIps = MakeLabel("-", _fontMonoLarge, 58, 126);
            _lblActiveIps.AutoSize = false;
            _lblActiveIps.Size = new Size(320, 22);
            _pnlHero.Controls.Add(_lblActiveIps);

            _lblActiveMeta = MakeLabel("DoH: Pending | Last scan: Never", _fontSmall, 384, 128);
            _lblActiveMeta.AutoSize = false;
            _lblActiveMeta.Size = new Size(410, 20);
            _pnlHero.Controls.Add(_lblActiveMeta);

            _btnScanAndSwitch = new ModernButton();
            _btnScanAndSwitch.Text = "Scan & Switch Best";
            _btnScanAndSwitch.Location = new Point(856, 24);
            _btnScanAndSwitch.Size = new Size(314, 48);
            _btnScanAndSwitch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnScanAndSwitch.Font = _fontActionPrimary;
            _btnScanAndSwitch.IsAccentButton = true;
            _btnScanAndSwitch.TabIndex = 4;
            _btnScanAndSwitch.AccessibleName = "Scan and Switch Best";
            _btnScanAndSwitch.AccessibleDescription = "Benchmarks the active DNS pool and switches to the fastest healthy server (Ctrl+Shift+S).";
            _btnScanAndSwitch.Click += OnScanAndSwitchClick;
            _pnlHero.Controls.Add(_btnScanAndSwitch);

            _btnScanOnly = new ModernButton();
            _btnScanOnly.Text = "Scan Only";
            _btnScanOnly.Location = new Point(856, 84);
            _btnScanOnly.Size = new Size(152, 38);
            _btnScanOnly.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnScanOnly.TabIndex = 5;
            _btnScanOnly.AccessibleName = "Scan Only";
            _btnScanOnly.AccessibleDescription = "Benchmarks all DNS servers in the selected pool without changing system DNS (F5).";
            _btnScanOnly.Click += OnScanOnlyClick;
            _pnlHero.Controls.Add(_btnScanOnly);

            _btnRestoreDhcp = new ModernButton();
            _btnRestoreDhcp.Text = "Restore DHCP";
            _btnRestoreDhcp.Location = new Point(1018, 84);
            _btnRestoreDhcp.Size = new Size(152, 38);
            _btnRestoreDhcp.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnRestoreDhcp.TabIndex = 6;
            _btnRestoreDhcp.AccessibleName = "Restore DHCP";
            _btnRestoreDhcp.AccessibleDescription = "Restores automatic router or ISP DNS assignment via DHCP on the selected adapter.";
            _btnRestoreDhcp.Click += OnRestoreDhcpClick;
            _pnlHero.Controls.Add(_btnRestoreDhcp);

            // 2. View Navigation Tabs + Quick Search
            _pnlTabs = new Panel();
            _pnlTabs.Location = new Point(16, 176);
            _pnlTabs.Size = new Size(1188, 36);
            _pnlTabs.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlTabs.TabIndex = 1;
            Controls.Add(_pnlTabs);

            _btnTabBenchmark = new ModernButton();
            _btnTabBenchmark.Text = "DNS Benchmark";
            _btnTabBenchmark.Location = new Point(0, 2);
            _btnTabBenchmark.Size = new Size(160, 32);
            _btnTabBenchmark.TabIndex = 0;
            _btnTabBenchmark.AccessibleName = "DNS Benchmark view";
            _btnTabBenchmark.AccessibleDescription = "Switches to the DNS server benchmark table (Ctrl+1).";
            _btnTabBenchmark.Click += delegate { SwitchActiveView("Benchmark"); };
            _pnlTabs.Controls.Add(_btnTabBenchmark);

            _btnTabLeakTest = new ModernButton();
            _btnTabLeakTest.Text = "DNS Leak Test";
            _btnTabLeakTest.Location = new Point(168, 2);
            _btnTabLeakTest.Size = new Size(160, 32);
            _btnTabLeakTest.TabIndex = 1;
            _btnTabLeakTest.AccessibleName = "DNS Leak Test view";
            _btnTabLeakTest.AccessibleDescription = "Switches to the DNS leak test view (Ctrl+2).";
            _btnTabLeakTest.Click += delegate { SwitchActiveView("LeakTest"); };
            _pnlTabs.Controls.Add(_btnTabLeakTest);

            _lblSearch = MakeLabel("Filter:", _fontSmallBold, 858, 9);
            _lblSearch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _pnlTabs.Controls.Add(_lblSearch);

            _txtSearch = new TextBox();
            _txtSearch.Location = new Point(904, 6);
            _txtSearch.Size = new Size(216, 24);
            _txtSearch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _txtSearch.TabIndex = 2;
            _txtSearch.AccessibleName = "Filter DNS providers";
            _txtSearch.AccessibleDescription = "Filters displayed DNS providers by name, IP address, or capability tag.";
            _txtSearch.TextChanged += OnSearchChanged;
            _pnlTabs.Controls.Add(_txtSearch);

            _btnClearSearch = new ModernButton();
            _btnClearSearch.Text = "Clear";
            _btnClearSearch.Location = new Point(1126, 4);
            _btnClearSearch.Size = new Size(62, 28);
            _btnClearSearch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnClearSearch.Font = _fontSmallBold;
            _btnClearSearch.TabIndex = 3;
            _btnClearSearch.Enabled = false;
            _btnClearSearch.AccessibleName = "Clear search filter";
            _btnClearSearch.Click += delegate { _txtSearch.Text = ""; _txtSearch.Focus(); };
            _pnlTabs.Controls.Add(_btnClearSearch);

            // 3. Control Strip (Benchmark View)
            _pnlControls = new RoundedPanel();
            _pnlControls.Location = new Point(16, 218);
            _pnlControls.Size = new Size(1188, 48);
            _pnlControls.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlControls.TabIndex = 2;
            Controls.Add(_pnlControls);

            _lblCat = MakeLabel("Pool:", _fontBase, 14, 15);
            _pnlControls.Controls.Add(_lblCat);

            _cmbCategory = new ThemedComboBox();
            _cmbCategory.Location = new Point(54, 10);
            _cmbCategory.Size = new Size(164, 28);
            _cmbCategory.TabIndex = 0;
            _cmbCategory.AccessibleName = "DNS Pool Filter";
            _cmbCategory.AccessibleDescription = "Filters which DNS provider category is benchmarked.";
            _cmbCategory.Items.AddRange(new object[]
            {
                "All Free DNS",
                "Unfiltered",
                "Ad-Blocking",
                "Security / Malware",
                "Privacy / No-Log",
                "Family Safe"
            });
            _cmbCategory.SelectedIndexChanged += OnControlSettingChanged;
            _pnlControls.Controls.Add(_cmbCategory);

            _chkAutoSwitch = new ThemedCheckBox();
            _chkAutoSwitch.Text = "Auto-Switch";
            _chkAutoSwitch.Location = new Point(234, 12);
            _chkAutoSwitch.Size = new Size(116, 24);
            _chkAutoSwitch.TabIndex = 1;
            _chkAutoSwitch.AccessibleName = "Auto-Switch";
            _chkAutoSwitch.AccessibleDescription = "Enables scheduled DNS benchmarks and automatic switching when gain exceeds threshold.";
            _chkAutoSwitch.CheckedChanged += OnControlSettingChanged;
            _pnlControls.Controls.Add(_chkAutoSwitch);

            _lblEvery = MakeLabel("Every:", _fontBase, 356, 15);
            _pnlControls.Controls.Add(_lblEvery);

            _cmbInterval = new ThemedComboBox();
            _cmbInterval.Location = new Point(402, 10);
            _cmbInterval.Size = new Size(92, 28);
            _cmbInterval.TabIndex = 2;
            _cmbInterval.AccessibleName = "Scan Interval";
            _cmbInterval.AccessibleDescription = "Time between scheduled background DNS benchmarks.";
            _cmbInterval.Items.AddRange(new object[] { "15 min", "30 min", "60 min", "2 hours", "6 hours" });
            _cmbInterval.SelectedIndexChanged += OnControlSettingChanged;
            _pnlControls.Controls.Add(_cmbInterval);

            _lblThresh = MakeLabel("Min Gain:", _fontBase, 510, 15);
            _pnlControls.Controls.Add(_lblThresh);

            _cmbThreshold = new ThemedComboBox();
            _cmbThreshold.Location = new Point(576, 10);
            _cmbThreshold.Size = new Size(78, 28);
            _cmbThreshold.TabIndex = 3;
            _cmbThreshold.AccessibleName = "Minimum Gain Threshold";
            _cmbThreshold.AccessibleDescription = "Minimum score improvement required before auto-switching DNS.";
            _cmbThreshold.Items.AddRange(new object[] { "0 ms", "3 ms", "5 ms", "10 ms", "15 ms" });
            _cmbThreshold.SelectedIndexChanged += OnControlSettingChanged;
            _pnlControls.Controls.Add(_cmbThreshold);

            _chkDoh = new ThemedCheckBox();
            _chkDoh.Text = "Windows 11 DoH";
            _chkDoh.Location = new Point(672, 12);
            _chkDoh.Size = new Size(156, 24);
            _chkDoh.TabIndex = 4;
            _chkDoh.AccessibleName = "Windows 11 DoH";
            _chkDoh.AccessibleDescription = "Registers Windows 11 DNS-over-HTTPS auto-upgrade when switching providers.";
            _chkDoh.CheckedChanged += OnControlSettingChanged;
            _pnlControls.Controls.Add(_chkDoh);

            _btnSettings = new ModernButton();
            _btnSettings.Text = "Settings & Custom DNS";
            _btnSettings.Location = new Point(996, 9);
            _btnSettings.Size = new Size(178, 30);
            _btnSettings.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnSettings.Font = _fontSmallBold;
            _btnSettings.TabIndex = 5;
            _btnSettings.AccessibleName = "Settings and Custom DNS";
            _btnSettings.AccessibleDescription = "Opens automation settings and custom DNS server management.";
            _btnSettings.Click += OnOpenSettingsClick;
            _pnlControls.Controls.Add(_btnSettings);

            // 4. Inline Error Banner
            _pnlErrorBanner = new RoundedPanel();
            _pnlErrorBanner.Location = new Point(16, 274);
            _pnlErrorBanner.Size = new Size(1188, 46);
            _pnlErrorBanner.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlErrorBanner.TabIndex = 3;
            _pnlErrorBanner.Visible = false;
            Controls.Add(_pnlErrorBanner);

            _lblErrorText = MakeLabel("", _fontBold, 14, 13);
            _lblErrorText.AutoSize = false;
            _lblErrorText.Size = new Size(880, 20);
            _lblErrorText.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlErrorBanner.Controls.Add(_lblErrorText);

            _btnErrorAction = new ModernButton();
            _btnErrorAction.Location = new Point(914, 9);
            _btnErrorAction.Size = new Size(160, 28);
            _btnErrorAction.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnErrorAction.Font = _fontSmallBold;
            _btnErrorAction.TabIndex = 0;
            _btnErrorAction.Text = "Retry";
            _btnErrorAction.AccessibleName = "Error recovery action";
            _btnErrorAction.Click += OnErrorActionClick;
            _pnlErrorBanner.Controls.Add(_btnErrorAction);

            _btnErrorDismiss = new ModernButton();
            _btnErrorDismiss.Location = new Point(1084, 9);
            _btnErrorDismiss.Size = new Size(90, 28);
            _btnErrorDismiss.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnErrorDismiss.Font = _fontSmallBold;
            _btnErrorDismiss.TabIndex = 1;
            _btnErrorDismiss.Text = "Dismiss";
            _btnErrorDismiss.AccessibleName = "Dismiss error banner";
            _btnErrorDismiss.Click += delegate { HideErrorBanner(); };
            _pnlErrorBanner.Controls.Add(_btnErrorDismiss);

            // 5. Explicit Pre-Scan Empty State Banner
            _pnlEmptyBanner = new RoundedPanel();
            _pnlEmptyBanner.Location = new Point(16, 274);
            _pnlEmptyBanner.Size = new Size(1188, 46);
            _pnlEmptyBanner.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlEmptyBanner.TabIndex = 4;
            _pnlEmptyBanner.Visible = true;
            Controls.Add(_pnlEmptyBanner);

            _lblEmptyBannerText = MakeLabel("No benchmark measurements yet. Run Scan Only (F5) or Scan & Switch Best (Ctrl+Shift+S).", _fontBase, 14, 13);
            _lblEmptyBannerText.AutoSize = false;
            _lblEmptyBannerText.Size = new Size(980, 20);
            _lblEmptyBannerText.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlEmptyBanner.Controls.Add(_lblEmptyBannerText);

            _btnEmptyBannerAction = new ModernButton();
            _btnEmptyBannerAction.Text = "Run Scan (F5)";
            _btnEmptyBannerAction.Location = new Point(1026, 9);
            _btnEmptyBannerAction.Size = new Size(148, 28);
            _btnEmptyBannerAction.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnEmptyBannerAction.Font = _fontSmallBold;
            _btnEmptyBannerAction.TabIndex = 0;
            _btnEmptyBannerAction.AccessibleName = "Run initial DNS benchmark";
            _btnEmptyBannerAction.Click += OnScanOnlyClick;
            _pnlEmptyBanner.Controls.Add(_btnEmptyBannerAction);

            // 6. Zero-Match Empty State Overlay
            _pnlZeroMatchOverlay = new RoundedPanel();
            _pnlZeroMatchOverlay.Location = new Point(16, 328);
            _pnlZeroMatchOverlay.Size = new Size(1188, 384);
            _pnlZeroMatchOverlay.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _pnlZeroMatchOverlay.TabIndex = 5;
            _pnlZeroMatchOverlay.Visible = false;
            Controls.Add(_pnlZeroMatchOverlay);

            _lblZeroMatchTitle = MakeLabel("No DNS servers match the active filter", _fontTitle, 32, 48);
            _lblZeroMatchTitle.AutoSize = false;
            _lblZeroMatchTitle.Size = new Size(860, 32);
            _pnlZeroMatchOverlay.Controls.Add(_lblZeroMatchTitle);

            _lblZeroMatchBody = MakeLabel("Reset the Pool filter to All Free DNS or clear the search text.", _fontBase, 32, 88);
            _lblZeroMatchBody.AutoSize = false;
            _lblZeroMatchBody.Size = new Size(860, 26);
            _pnlZeroMatchOverlay.Controls.Add(_lblZeroMatchBody);

            _btnZeroMatchReset = new ModernButton();
            _btnZeroMatchReset.Text = "Reset Filters";
            _btnZeroMatchReset.Location = new Point(32, 128);
            _btnZeroMatchReset.Size = new Size(180, 36);
            _btnZeroMatchReset.IsAccentButton = true;
            _btnZeroMatchReset.TabIndex = 0;
            _btnZeroMatchReset.AccessibleName = "Reset filters";
            _btnZeroMatchReset.Click += delegate
            {
                _txtSearch.Text = "";
                _cmbCategory.SelectedIndex = 0;
            };
            _pnlZeroMatchOverlay.Controls.Add(_btnZeroMatchReset);

            // 7. Benchmark ListView
            _listResults = new BufferedListView();
            _listResults.Location = new Point(16, 328);
            _listResults.Size = new Size(1188, 384);
            _listResults.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _listResults.TabIndex = 5;
            _listResults.View = View.Details;
            _listResults.FullRowSelect = true;
            _listResults.GridLines = false;
            _listResults.MultiSelect = false;
            _listResults.HideSelection = false;
            _listResults.HotTracking = false;
            _listResults.HoverSelection = false;
            _listResults.BorderStyle = BorderStyle.FixedSingle;
            _listResults.OwnerDraw = true;
            _listResults.SmallImageList = _rowHeightSpacer;
            _listResults.HeaderStyle = ColumnHeaderStyle.Clickable;
            _listResults.AccessibleName = "DNS benchmark results";
            _listResults.AccessibleDescription = "Ranked list of DNS servers. Click headers to sort, or press Enter or double-click a row to apply it.";

            _listResults.Columns.Add("#", 44, HorizontalAlignment.Center);
            _listResults.Columns.Add("Provider", 220, HorizontalAlignment.Left);
            _listResults.Columns.Add("DNS Servers (IPv4)", 235, HorizontalAlignment.Left);
            _listResults.Columns.Add("Capabilities", 240, HorizontalAlignment.Left);
            _listResults.Columns.Add("Median Latency", 170, HorizontalAlignment.Left);
            _listResults.Columns.Add("Jitter", 72, HorizontalAlignment.Right);
            _listResults.Columns.Add("Loss", 56, HorizontalAlignment.Right);
            _listResults.Columns.Add("Score", 64, HorizontalAlignment.Right);
            _listResults.Columns.Add("Status", 82, HorizontalAlignment.Center);

            _listResults.DrawColumnHeader += OnDrawColumnHeader;
            _listResults.DrawItem += OnDrawItem;
            _listResults.DrawSubItem += OnDrawSubItem;
            _listResults.ColumnClick += OnListColumnClick;
            _listResults.DoubleClick += OnRowDoubleClick;
            _listResults.KeyDown += OnListKeyDown;
            _listResults.SizeChanged += delegate { AdjustListColumns(); };
            _listResults.GotFocus += delegate
            {
                if (_listResults.SelectedItems.Count == 0 && _listResults.Items.Count > 0)
                {
                    _listResults.Items[0].Selected = true;
                    _listResults.Items[0].Focused = true;
                }
            };

            _rowMenu = new ContextMenuStrip();
            _rowMenu.Renderer = new DarkToolStripRenderer();
            _miSwitchRow = new ToolStripMenuItem("Switch to this DNS now");
            _miCopyIps = new ToolStripMenuItem("Copy IPv4 Addresses");
            _miBenchmarkSingle = new ToolStripMenuItem("Re-benchmark this server");
            _miSwitchRow.Click += OnContextSwitchClick;
            _miCopyIps.Click += OnContextCopyClick;
            _miBenchmarkSingle.Click += OnContextBenchmarkSingleClick;
            _rowMenu.Items.Add(_miSwitchRow);
            _rowMenu.Items.Add(_miCopyIps);
            _rowMenu.Items.Add(_miBenchmarkSingle);
            _listResults.ContextMenuStrip = _rowMenu;
            Controls.Add(_listResults);

            // 8. DNS Leak Test View
            _pnlLeakSummary = new RoundedPanel();
            _pnlLeakSummary.Location = new Point(16, 218);
            _pnlLeakSummary.Size = new Size(1188, 126);
            _pnlLeakSummary.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlLeakSummary.TabIndex = 2;
            _pnlLeakSummary.Visible = false;
            Controls.Add(_pnlLeakSummary);

            _lblLeakBadge = MakeLabel("READY", _fontSmallBold, 18, 18);
            _lblLeakBadge.AutoSize = false;
            _lblLeakBadge.Size = new Size(106, 22);
            _lblLeakBadge.TextAlign = ContentAlignment.MiddleCenter;
            _pnlLeakSummary.Controls.Add(_lblLeakBadge);

            _lblLeakTitle = MakeLabel("DNS Leak Test", _fontSubTitle, 134, 14);
            _lblLeakTitle.AutoSize = false;
            _lblLeakTitle.Size = new Size(680, 28);
            _pnlLeakSummary.Controls.Add(_lblLeakTitle);

            _lblLeakDetail = MakeLabel("Checks which external DNS resolvers observe your Windows queries and compares their ASN against your ISP.", _fontBase, 18, 48);
            _lblLeakDetail.AutoSize = false;
            _lblLeakDetail.Size = new Size(820, 22);
            _lblLeakDetail.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlLeakSummary.Controls.Add(_lblLeakDetail);

            _lblLeakRecommendation = MakeLabel("Click Run DNS Leak Test to verify your current DNS and VPN/DoH routing.", _fontSmall, 18, 72);
            _lblLeakRecommendation.AutoSize = false;
            _lblLeakRecommendation.Size = new Size(820, 20);
            _lblLeakRecommendation.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlLeakSummary.Controls.Add(_lblLeakRecommendation);

            _lblLeakMeta = MakeLabel("Public IP: Not checked | Active Windows DNS: Detecting...", _fontMono, 18, 96);
            _lblLeakMeta.AutoSize = false;
            _lblLeakMeta.Size = new Size(820, 20);
            _lblLeakMeta.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlLeakSummary.Controls.Add(_lblLeakMeta);

            _btnRunLeakTest = new ModernButton();
            _btnRunLeakTest.Text = "Run DNS Leak Test";
            _btnRunLeakTest.Location = new Point(888, 20);
            _btnRunLeakTest.Size = new Size(282, 46);
            _btnRunLeakTest.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnRunLeakTest.Font = _fontActionPrimary;
            _btnRunLeakTest.IsAccentButton = true;
            _btnRunLeakTest.TabIndex = 0;
            _btnRunLeakTest.AccessibleName = "Run DNS Leak Test";
            _btnRunLeakTest.AccessibleDescription = "Probes the Windows DNS resolver stack and inspects observed egress resolvers.";
            _btnRunLeakTest.Click += OnRunLeakTestClick;
            _pnlLeakSummary.Controls.Add(_btnRunLeakTest);

            _btnCopyLeakReport = new ModernButton();
            _btnCopyLeakReport.Text = "Copy Leak Report";
            _btnCopyLeakReport.Location = new Point(888, 76);
            _btnCopyLeakReport.Size = new Size(282, 34);
            _btnCopyLeakReport.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnCopyLeakReport.Font = _fontSmallBold;
            _btnCopyLeakReport.TabIndex = 1;
            _btnCopyLeakReport.Enabled = false;
            _btnCopyLeakReport.AccessibleName = "Copy Leak Report";
            _btnCopyLeakReport.AccessibleDescription = "Copies the DNS leak test summary and resolver list to the clipboard.";
            _btnCopyLeakReport.Click += OnCopyLeakReportClick;
            _pnlLeakSummary.Controls.Add(_btnCopyLeakReport);

            _pnlLeakEmptyBanner = new RoundedPanel();
            _pnlLeakEmptyBanner.Location = new Point(16, 352);
            _pnlLeakEmptyBanner.Size = new Size(1188, 44);
            _pnlLeakEmptyBanner.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlLeakEmptyBanner.Visible = false;
            Controls.Add(_pnlLeakEmptyBanner);

            _lblLeakEmptyText = MakeLabel("No leak test run in this session yet. Click Run DNS Leak Test (or press F5 while on this tab).", _fontBase, 14, 12);
            _lblLeakEmptyText.AutoSize = false;
            _lblLeakEmptyText.Size = new Size(1150, 20);
            _lblLeakEmptyText.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlLeakEmptyBanner.Controls.Add(_lblLeakEmptyText);

            _listLeakResolvers = new BufferedListView();
            _listLeakResolvers.Location = new Point(16, 404);
            _listLeakResolvers.Size = new Size(1188, 308);
            _listLeakResolvers.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _listLeakResolvers.TabIndex = 3;
            _listLeakResolvers.View = View.Details;
            _listLeakResolvers.FullRowSelect = true;
            _listLeakResolvers.GridLines = false;
            _listLeakResolvers.MultiSelect = false;
            _listLeakResolvers.HideSelection = false;
            _listLeakResolvers.HotTracking = false;
            _listLeakResolvers.HoverSelection = false;
            _listLeakResolvers.BorderStyle = BorderStyle.FixedSingle;
            _listLeakResolvers.OwnerDraw = true;
            _listLeakResolvers.SmallImageList = _rowHeightSpacer;
            _listLeakResolvers.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _listLeakResolvers.Visible = false;
            _listLeakResolvers.AccessibleName = "Observed DNS resolvers";
            _listLeakResolvers.AccessibleDescription = "External DNS resolvers observed during the DNS leak test.";

            _listLeakResolvers.Columns.Add("#", 44, HorizontalAlignment.Center);
            _listLeakResolvers.Columns.Add("Observed Resolver IP", 210, HorizontalAlignment.Left);
            _listLeakResolvers.Columns.Add("ASN / Network Provider", 420, HorizontalAlignment.Left);
            _listLeakResolvers.Columns.Add("Location", 280, HorizontalAlignment.Left);
            _listLeakResolvers.Columns.Add("Assessment", 210, HorizontalAlignment.Center);

            _listLeakResolvers.DrawColumnHeader += OnDrawColumnHeader;
            _listLeakResolvers.DrawItem += OnDrawItem;
            _listLeakResolvers.DrawSubItem += OnDrawLeakSubItem;
            _listLeakResolvers.SizeChanged += delegate { AdjustLeakColumns(); };
            Controls.Add(_listLeakResolvers);

            // 9. Footer
            _pnlFooter = new RoundedPanel();
            _pnlFooter.Location = new Point(16, 720);
            _pnlFooter.Size = new Size(1188, 48);
            _pnlFooter.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _pnlFooter.TabIndex = 6;
            Controls.Add(_pnlFooter);

            _pnlProgressTrack = new Panel();
            _pnlProgressTrack.Location = new Point(2, 1);
            _pnlProgressTrack.Size = new Size(1184, 5);
            _pnlProgressTrack.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlFooter.Controls.Add(_pnlProgressTrack);

            _pnlProgressFill = new Panel();
            _pnlProgressFill.Location = new Point(0, 0);
            _pnlProgressFill.Size = new Size(0, 5);
            _pnlFooter.Controls.Add(_pnlProgressFill);

            _lblScanStatus = MakeLabel("Ready to benchmark DNS servers.", _fontBase, 14, 15);
            _lblScanStatus.AutoSize = false;
            _lblScanStatus.Size = new Size(820, 20);
            _lblScanStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlFooter.Controls.Add(_lblScanStatus);

            _lblCountdown = MakeLabel("Next auto-scan: 30:00", _fontSmall, 858, 15);
            _lblCountdown.AutoSize = false;
            _lblCountdown.Size = new Size(192, 20);
            _lblCountdown.TextAlign = ContentAlignment.MiddleRight;
            _lblCountdown.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _pnlFooter.Controls.Add(_lblCountdown);

            _btnActivityLog = new ModernButton();
            _btnActivityLog.Text = "Activity Log";
            _btnActivityLog.Location = new Point(1060, 11);
            _btnActivityLog.Size = new Size(114, 28);
            _btnActivityLog.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnActivityLog.Font = _fontSmallBold;
            _btnActivityLog.TabIndex = 0;
            _btnActivityLog.AccessibleName = "Activity Log";
            _btnActivityLog.AccessibleDescription = "Opens the chronological log of scans and DNS switches (Ctrl+L).";
            _btnActivityLog.Click += OnActivityLogClick;
            _pnlFooter.Controls.Add(_btnActivityLog);

            Resize += delegate { UpdateMiddleLayout(); AdjustListColumns(); AdjustLeakColumns(); };
        }

        private Label MakeLabel(string text, Font font, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = font;
            lbl.UseMnemonic = false;
            lbl.Location = new Point(x, y);
            lbl.AutoSize = true;
            return lbl;
        }

        private void SwitchActiveView(string viewName)
        {
            if (string.Equals(_activeView, viewName, StringComparison.Ordinal))
            {
                return;
            }
            _activeView = viewName;
            ApplyTabStyles();
            UpdateMiddleLayout();
            if (_activeView == "LeakTest")
            {
                AdjustLeakColumns();
                UpdateLeakMetaPreview();
            }
            else
            {
                AdjustListColumns();
            }
        }

        private void ApplyTabStyles()
        {
            bool isBench = _activeView == "Benchmark";
            if (isBench)
            {
                _btnTabBenchmark.IsAccentButton = true;
                _btnTabBenchmark.NormalBackColor = DarkTheme.Accent;
                _btnTabBenchmark.HoverBackColor = DarkTheme.AccentHover;
                _btnTabBenchmark.BorderColor = DarkTheme.Accent;
                _btnTabBenchmark.ForeColor = DarkTheme.AccentText;

                _btnTabLeakTest.IsAccentButton = false;
                StyleSecondaryButton(_btnTabLeakTest);
            }
            else
            {
                _btnTabLeakTest.IsAccentButton = true;
                _btnTabLeakTest.NormalBackColor = DarkTheme.Accent;
                _btnTabLeakTest.HoverBackColor = DarkTheme.AccentHover;
                _btnTabLeakTest.BorderColor = DarkTheme.Accent;
                _btnTabLeakTest.ForeColor = DarkTheme.AccentText;

                _btnTabBenchmark.IsAccentButton = false;
                StyleSecondaryButton(_btnTabBenchmark);
            }

            _lblSearch.Visible = isBench;
            _txtSearch.Visible = isBench;
            _btnClearSearch.Visible = isBench;
        }

        private void AdjustListColumns()
        {
            if (_listResults == null || _listResults.Columns.Count < 9)
            {
                return;
            }
            int avail = _listResults.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 6;
            if (avail < 860)
            {
                return;
            }
            // Fixed columns: #(44) + Median(170) + Jitter(72) + Loss(56) + Score(64) + Status(82) = 488
            int fixedTotal = 44 + 170 + 72 + 56 + 64 + 82;
            int flex = avail - fixedTotal;
            int wProvider = Math.Max(205, (int)(flex * 0.31));
            int wIps = Math.Max(225, (int)(flex * 0.34));
            int wCaps = Math.Max(215, flex - wProvider - wIps);

            _listResults.Columns[0].Width = 44;
            _listResults.Columns[1].Width = wProvider;
            _listResults.Columns[2].Width = wIps;
            _listResults.Columns[3].Width = wCaps;
            _listResults.Columns[4].Width = 170;
            _listResults.Columns[5].Width = 72;
            _listResults.Columns[6].Width = 56;
            _listResults.Columns[7].Width = 64;
            _listResults.Columns[8].Width = 82;
        }

        private void AdjustLeakColumns()
        {
            if (_listLeakResolvers == null || _listLeakResolvers.Columns.Count < 5)
            {
                return;
            }
            int avail = _listLeakResolvers.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 6;
            if (avail < 760)
            {
                return;
            }
            int wIdx = 44;
            int wIp = 210;
            int wAssess = 210;
            int flex = avail - (wIdx + wIp + wAssess);
            int wAsn = Math.Max(280, (int)(flex * 0.60));
            int wLoc = Math.Max(180, flex - wAsn);

            _listLeakResolvers.Columns[0].Width = wIdx;
            _listLeakResolvers.Columns[1].Width = wIp;
            _listLeakResolvers.Columns[2].Width = wAsn;
            _listLeakResolvers.Columns[3].Width = wLoc;
            _listLeakResolvers.Columns[4].Width = wAssess;
        }

        private void ToggleTheme()
        {
            _settings.ThemeMode = DarkTheme.IsDark ? "Light" : "Dark";
            DarkTheme.SetTheme(_settings.ThemeMode);
            SettingsStore.Save(_settings, null);
            ApplyTheme();
        }

        private void ApplyTheme()
        {
            DarkTheme.EnableDarkTitleBar(Handle);
            DarkTheme.ApplyControlDarkChrome(_listResults);
            DarkTheme.ApplyControlDarkChrome(_listLeakResolvers);
            DarkTheme.ApplyControlDarkChrome(_txtSearch);

            BackColor = DarkTheme.BgRoot;
            ForeColor = DarkTheme.TextPrimary;

            ApplyPanelTheme(_pnlHero, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlControls, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlFooter, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlEmptyBanner, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlZeroMatchOverlay, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlErrorBanner, DarkTheme.BgErrorBanner, DarkTheme.Danger);
            ApplyPanelTheme(_pnlLeakSummary, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlLeakEmptyBanner, DarkTheme.BgCard, DarkTheme.BorderSubtle);

            _pnlTabs.BackColor = DarkTheme.BgRoot;
            ApplyTabStyles();

            _lblAdapter.ForeColor = DarkTheme.TextMuted;
            _lblActiveTitle.ForeColor = DarkTheme.TextMuted;
            _lblActiveProvider.ForeColor = DarkTheme.TextPrimary;
            _lblActiveIps.ForeColor = DarkTheme.AccentTextOnSurface;
            _lblActiveMeta.ForeColor = DarkTheme.TextSecondary;
            _lblAdminBadge.ForeColor = DarkTheme.Success;

            _lblSearch.ForeColor = DarkTheme.TextSecondary;
            DarkTheme.StyleTextBox(_txtSearch);
            StyleSecondaryButton(_btnClearSearch);

            _lblCat.ForeColor = DarkTheme.TextSecondary;
            _lblEvery.ForeColor = DarkTheme.TextSecondary;
            _lblThresh.ForeColor = DarkTheme.TextSecondary;
            _chkAutoSwitch.ForeColor = DarkTheme.TextPrimary;
            _chkDoh.ForeColor = DarkTheme.TextPrimary;
            _chkAutoSwitch.Invalidate();
            _chkDoh.Invalidate();

            _lblErrorText.ForeColor = DarkTheme.DangerTextOnBanner;
            _lblEmptyBannerText.ForeColor = DarkTheme.TextSecondary;
            _lblZeroMatchTitle.ForeColor = DarkTheme.TextPrimary;
            _lblZeroMatchBody.ForeColor = DarkTheme.TextSecondary;
            _lblScanStatus.ForeColor = DarkTheme.TextSecondary;
            _lblCountdown.ForeColor = DarkTheme.TextMuted;

            _cmbAdapter.BackColor = DarkTheme.BgCardAlt;
            _cmbAdapter.ForeColor = DarkTheme.TextPrimary;
            _cmbAdapter.Invalidate();
            _cmbCategory.BackColor = DarkTheme.BgCardAlt;
            _cmbCategory.ForeColor = DarkTheme.TextPrimary;
            _cmbCategory.Invalidate();
            _cmbInterval.BackColor = DarkTheme.BgCardAlt;
            _cmbInterval.ForeColor = DarkTheme.TextPrimary;
            _cmbInterval.Invalidate();
            _cmbThreshold.BackColor = DarkTheme.BgCardAlt;
            _cmbThreshold.ForeColor = DarkTheme.TextPrimary;
            _cmbThreshold.Invalidate();

            StyleSecondaryButton(_btnRefreshAdapters);
            StyleSecondaryButton(_btnThemeToggle);
            _btnThemeToggle.Text = DarkTheme.IsDark ? "Switch to Light" : "Switch to Dark";
            StyleSecondaryButton(_btnScanOnly);
            StyleSecondaryButton(_btnRestoreDhcp);
            StyleSecondaryButton(_btnSettings);
            StyleSecondaryButton(_btnActivityLog);
            StyleSecondaryButton(_btnEmptyBannerAction);
            StyleSecondaryButton(_btnErrorDismiss);
            StyleSecondaryButton(_btnCopyLeakReport);

            _btnElevate.NormalBackColor = DarkTheme.BgCardAlt;
            _btnElevate.HoverBackColor = DarkTheme.BgHover;
            _btnElevate.BorderColor = DarkTheme.Warning;
            _btnElevate.ForeColor = DarkTheme.Warning;

            _btnErrorAction.NormalBackColor = DarkTheme.DangerFill;
            _btnErrorAction.HoverBackColor = DarkTheme.DangerHover;
            _btnErrorAction.BorderColor = DarkTheme.Danger;
            _btnErrorAction.ForeColor = Color.White;

            _btnZeroMatchReset.NormalBackColor = DarkTheme.Accent;
            _btnZeroMatchReset.HoverBackColor = DarkTheme.AccentHover;
            _btnZeroMatchReset.BorderColor = DarkTheme.Accent;
            _btnZeroMatchReset.ForeColor = DarkTheme.AccentText;

            ApplyScanButtonTheme();
            ApplyLeakTestButtonTheme();
            ApplyLeakSummaryColors();

            _pnlProgressTrack.BackColor = DarkTheme.BgCardAlt;
            _pnlProgressFill.BackColor = DarkTheme.Accent;

            _listResults.BackColor = DarkTheme.BgCard;
            _listResults.ForeColor = DarkTheme.TextPrimary;
            _listResults.Invalidate(true);

            _listLeakResolvers.BackColor = DarkTheme.BgCard;
            _listLeakResolvers.ForeColor = DarkTheme.TextPrimary;
            _listLeakResolvers.Invalidate(true);

            if (_rowMenu != null)
            {
                _rowMenu.BackColor = DarkTheme.BgCard;
                _rowMenu.ForeColor = DarkTheme.TextPrimary;
                _rowMenu.Invalidate();
            }
            if (_trayMenu != null)
            {
                _trayMenu.BackColor = DarkTheme.BgCard;
                _trayMenu.ForeColor = DarkTheme.TextPrimary;
                _trayMenu.Invalidate();
            }
        }

        private void ApplyPanelTheme(RoundedPanel pnl, Color bg, Color border)
        {
            pnl.BackColor = bg;
            pnl.BorderColor = border;
            pnl.Invalidate();
        }

        private void StyleSecondaryButton(ModernButton btn)
        {
            btn.NormalBackColor = DarkTheme.BgCardAlt;
            btn.HoverBackColor = DarkTheme.BgHover;
            btn.BorderColor = DarkTheme.Border;
            btn.ForeColor = DarkTheme.TextPrimary;
        }

        private void ApplyScanButtonTheme()
        {
            if (_isScanning)
            {
                _btnScanAndSwitch.IsAccentButton = false;
                _btnScanAndSwitch.NormalBackColor = DarkTheme.DangerFill;
                _btnScanAndSwitch.HoverBackColor = DarkTheme.DangerHover;
                _btnScanAndSwitch.BorderColor = DarkTheme.Danger;
                _btnScanAndSwitch.ForeColor = Color.White;
            }
            else
            {
                _btnScanAndSwitch.IsAccentButton = true;
                _btnScanAndSwitch.NormalBackColor = DarkTheme.Accent;
                _btnScanAndSwitch.HoverBackColor = DarkTheme.AccentHover;
                _btnScanAndSwitch.BorderColor = DarkTheme.Accent;
                _btnScanAndSwitch.ForeColor = DarkTheme.AccentText;
            }
        }

        private void ApplyLeakTestButtonTheme()
        {
            if (_isLeakTesting)
            {
                _btnRunLeakTest.IsAccentButton = false;
                _btnRunLeakTest.NormalBackColor = DarkTheme.DangerFill;
                _btnRunLeakTest.HoverBackColor = DarkTheme.DangerHover;
                _btnRunLeakTest.BorderColor = DarkTheme.Danger;
                _btnRunLeakTest.ForeColor = Color.White;
            }
            else
            {
                _btnRunLeakTest.IsAccentButton = true;
                _btnRunLeakTest.NormalBackColor = DarkTheme.Accent;
                _btnRunLeakTest.HoverBackColor = DarkTheme.AccentHover;
                _btnRunLeakTest.BorderColor = DarkTheme.Accent;
                _btnRunLeakTest.ForeColor = DarkTheme.AccentText;
            }
        }

        private void ApplyLeakSummaryColors()
        {
            _lblLeakTitle.ForeColor = DarkTheme.TextPrimary;
            _lblLeakDetail.ForeColor = DarkTheme.TextSecondary;
            _lblLeakRecommendation.ForeColor = DarkTheme.TextMuted;
            _lblLeakMeta.ForeColor = DarkTheme.AccentTextOnSurface;
            _lblLeakEmptyText.ForeColor = DarkTheme.TextSecondary;

            if (_lastLeakReport == null)
            {
                _lblLeakBadge.BackColor = DarkTheme.BgCardAlt;
                _lblLeakBadge.ForeColor = DarkTheme.TextSecondary;
                return;
            }

            if (_lastLeakReport.VerdictCode == "NoLeak")
            {
                _lblLeakBadge.BackColor = DarkTheme.SuccessFill;
                _lblLeakBadge.ForeColor = Color.White;
            }
            else if (_lastLeakReport.VerdictCode == "LeakDetected")
            {
                _lblLeakBadge.BackColor = DarkTheme.DangerFill;
                _lblLeakBadge.ForeColor = Color.White;
            }
            else if (_lastLeakReport.VerdictCode == "Mixed")
            {
                _lblLeakBadge.BackColor = DarkTheme.BgCardAlt;
                _lblLeakBadge.ForeColor = DarkTheme.Warning;
            }
            else
            {
                _lblLeakBadge.BackColor = DarkTheme.BgErrorBanner;
                _lblLeakBadge.ForeColor = DarkTheme.DangerTextOnBanner;
            }
        }

        private void UpdateMiddleLayout()
        {
            if (_pnlTabs == null || _pnlControls == null || _pnlFooter == null || _listResults == null)
            {
                return;
            }

            int width = Math.Max(200, ClientSize.Width - 32);
            int topY = _pnlTabs.Bottom + 6;
            int bottomLimit = _pnlFooter.Top - 8;

            bool isBench = _activeView == "Benchmark";

            _pnlControls.Visible = isBench;
            _pnlLeakSummary.Visible = !isBench;

            if (isBench)
            {
                _pnlLeakEmptyBanner.Visible = false;
                _listLeakResolvers.Visible = false;

                _pnlControls.Location = new Point(16, topY);
                _pnlControls.Size = new Size(width, 48);
                topY = _pnlControls.Bottom + 8;

                if (_pnlErrorBanner.Visible)
                {
                    _pnlErrorBanner.Location = new Point(16, topY);
                    _pnlErrorBanner.Size = new Size(width, 46);
                    topY = _pnlErrorBanner.Bottom + 8;
                }

                if (_pnlEmptyBanner.Visible)
                {
                    _pnlEmptyBanner.Location = new Point(16, topY);
                    _pnlEmptyBanner.Size = new Size(width, 46);
                    topY = _pnlEmptyBanner.Bottom + 8;
                }

                int listHeight = Math.Max(120, bottomLimit - topY);
                if (_pnlZeroMatchOverlay.Visible)
                {
                    _pnlZeroMatchOverlay.Location = new Point(16, topY);
                    _pnlZeroMatchOverlay.Size = new Size(width, listHeight);
                    _listResults.Visible = false;
                }
                else
                {
                    _listResults.Location = new Point(16, topY);
                    _listResults.Size = new Size(width, listHeight);
                    _listResults.Visible = true;
                }
            }
            else
            {
                _pnlEmptyBanner.Visible = false;
                _pnlZeroMatchOverlay.Visible = false;
                _listResults.Visible = false;

                if (_pnlErrorBanner.Visible)
                {
                    _pnlErrorBanner.Location = new Point(16, topY);
                    _pnlErrorBanner.Size = new Size(width, 46);
                    topY = _pnlErrorBanner.Bottom + 8;
                }

                _pnlLeakSummary.Location = new Point(16, topY);
                _pnlLeakSummary.Size = new Size(width, 126);
                topY = _pnlLeakSummary.Bottom + 8;

                bool showLeakEmpty = _lastLeakReport == null && !_isLeakTesting;
                _pnlLeakEmptyBanner.Visible = showLeakEmpty;
                if (showLeakEmpty)
                {
                    _pnlLeakEmptyBanner.Location = new Point(16, topY);
                    _pnlLeakEmptyBanner.Size = new Size(width, 44);
                    topY = _pnlLeakEmptyBanner.Bottom + 8;
                }

                int leakListHeight = Math.Max(120, bottomLimit - topY);
                _listLeakResolvers.Location = new Point(16, topY);
                _listLeakResolvers.Size = new Size(width, leakListHeight);
                _listLeakResolvers.Visible = true;
            }
        }

        private void ShowErrorBanner(string message, string actionType)
        {
            _errorActionType = actionType ?? "";
            _lblErrorText.Text = "[ERROR] " + message;
            if (_errorActionType == "Elevate")
            {
                _btnErrorAction.Text = "Elevate as Admin";
                _btnErrorAction.Visible = true;
            }
            else if (_errorActionType == "RefreshAdapters")
            {
                _btnErrorAction.Text = "Refresh Adapters";
                _btnErrorAction.Visible = true;
            }
            else if (_errorActionType == "RetryScan")
            {
                _btnErrorAction.Text = "Retry Scan (F5)";
                _btnErrorAction.Visible = true;
            }
            else
            {
                _btnErrorAction.Visible = false;
            }

            _pnlErrorBanner.Visible = true;
            UpdateMiddleLayout();
        }

        private void HideErrorBanner()
        {
            if (_pnlErrorBanner.Visible)
            {
                _pnlErrorBanner.Visible = false;
                _errorActionType = "";
                UpdateMiddleLayout();
            }
        }

        private void OnErrorActionClick(object sender, EventArgs e)
        {
            if (_errorActionType == "Elevate")
            {
                OnElevateClick(sender, e);
            }
            else if (_errorActionType == "RefreshAdapters")
            {
                LoadAdaptersAndState();
                RefreshListViewColors();
            }
            else if (_errorActionType == "RetryScan")
            {
                HideErrorBanner();
                OnScanOnlyClick(sender, e);
            }
        }

        private void OnElevateClick(object sender, EventArgs e)
        {
            if (NetworkDnsManager.RelaunchElevated())
            {
                ExitApplication();
            }
            else
            {
                ShowErrorBanner("Elevation was cancelled. Read-only benchmarking remains available.", "");
            }
        }

        private void InitializeTray()
        {
            _trayMenu = new ContextMenuStrip();
            _trayMenu.Renderer = new DarkToolStripRenderer();

            _trayOpenItem = new ToolStripMenuItem("Open VernierDNS");
            _trayOpenItem.Font = _fontBold;
            _trayOpenItem.Click += delegate { RestoreFromTray(); };

            ToolStripMenuItem scanItem = new ToolStripMenuItem("Scan && Switch Best Now");
            scanItem.Click += delegate
            {
                if (!_isScanning)
                {
                    StartScanAsync(true, "Tray manual scan");
                }
            };

            ToolStripMenuItem leakItem = new ToolStripMenuItem("Run DNS Leak Test");
            leakItem.Click += delegate
            {
                RestoreFromTray();
                SwitchActiveView("LeakTest");
                if (!_isLeakTesting)
                {
                    OnRunLeakTestClick(this, EventArgs.Empty);
                }
            };

            _trayAutoSwitchItem = new ToolStripMenuItem("Auto-Switch Enabled");
            _trayAutoSwitchItem.CheckOnClick = true;
            _trayAutoSwitchItem.Checked = _settings.AutoSwitchEnabled;
            _trayAutoSwitchItem.Click += delegate
            {
                _chkAutoSwitch.Checked = _trayAutoSwitchItem.Checked;
            };

            ToolStripMenuItem dhcpItem = new ToolStripMenuItem("Restore Automatic (DHCP)");
            dhcpItem.Click += OnRestoreDhcpClick;

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit VernierDNS");
            exitItem.Click += delegate { ExitApplication(); };

            _trayMenu.Items.Add(_trayOpenItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(scanItem);
            _trayMenu.Items.Add(leakItem);
            _trayMenu.Items.Add(_trayAutoSwitchItem);
            _trayMenu.Items.Add(dhcpItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _appIcon;
            _trayIcon.Text = "VernierDNS: DNS Benchmark and Auto-Switcher";
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { RestoreFromTray(); };
        }

        private void InitializeTimers()
        {
            _tickTimer = new System.Windows.Forms.Timer();
            _tickTimer.Interval = 1000;
            _tickTimer.Tick += OnTickTimer;
            _tickTimer.Start();

            _networkDebounceTimer = new System.Windows.Forms.Timer();
            _networkDebounceTimer.Interval = 6000;
            _networkDebounceTimer.Tick += delegate
            {
                _networkDebounceTimer.Stop();
                if (_settings.RescanOnNetworkChange && _settings.AutoSwitchEnabled && !_isScanning)
                {
                    LoadAdaptersAndState();
                    StartScanAsync(true, "Network change");
                }
            };

            _startupScanTimer = new System.Windows.Forms.Timer();
            _startupScanTimer.Interval = 2500;
            _startupScanTimer.Tick += delegate
            {
                _startupScanTimer.Stop();
                if (_settings.AutoSwitchEnabled && !_isScanning)
                {
                    StartScanAsync(true, "Startup check");
                }
            };
        }

        private void WireNetworkEvents()
        {
            NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;
            NetworkChange.NetworkAddressChanged += OnNetworkChanged;
        }

        private void OnNetworkChanged(object sender, EventArgs e)
        {
            if (_isExiting || IsDisposed)
            {
                return;
            }
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (_settings.RescanOnNetworkChange && !_isExiting)
                    {
                        _networkDebounceTimer.Stop();
                        _networkDebounceTimer.Start();
                        LogEvent("Network change detected; scheduling rescan in 6s.");
                    }
                });
            }
            catch
            {
            }
        }

        private void OnTickTimer(object sender, EventArgs e)
        {
            if (_showWindowEvent != null)
            {
                try
                {
                    if (_showWindowEvent.WaitOne(0))
                    {
                        RestoreFromTray();
                    }
                }
                catch
                {
                }
            }

            if (!_settings.AutoSwitchEnabled)
            {
                _lblCountdown.Text = "Auto-switch: Paused";
                return;
            }

            if (_isScanning)
            {
                _lblCountdown.Text = "Scanning...";
                return;
            }

            _secondsUntilNextScan--;
            if (_secondsUntilNextScan <= 0)
            {
                _secondsUntilNextScan = _settings.ScanIntervalMinutes * 60;
                StartScanAsync(true, "Scheduled scan");
            }
            else
            {
                int mins = _secondsUntilNextScan / 60;
                int secs = _secondsUntilNextScan % 60;
                _lblCountdown.Text = string.Format("Next auto-scan: {0:D2}:{1:D2}", mins, secs);
            }
        }

        private List<DnsProvider> GetFullCatalog()
        {
            List<DnsProvider> all = DnsCatalog.GetBuiltInProviders();
            if (_settings.CustomProviders != null)
            {
                for (int i = 0; i < _settings.CustomProviders.Count; i++)
                {
                    all.Add(_settings.CustomProviders[i]);
                }
            }
            return all;
        }

        private List<DnsProvider> GetFilteredCatalog()
        {
            List<DnsProvider> all = GetFullCatalog();
            List<DnsProvider> filtered = new List<DnsProvider>();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].MatchesFilter(_settings.CategoryFilter) && MatchesSearch(all[i]))
                {
                    filtered.Add(all[i]);
                }
            }
            return filtered;
        }

        private bool MatchesSearch(DnsProvider provider)
        {
            if (string.IsNullOrEmpty(_searchQuery))
            {
                return true;
            }
            string q = _searchQuery.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(q))
            {
                return true;
            }
            if ((provider.Name ?? "").ToLowerInvariant().Contains(q)) return true;
            if ((provider.PrimaryIPv4 ?? "").ToLowerInvariant().Contains(q)) return true;
            if ((provider.SecondaryIPv4 ?? "").ToLowerInvariant().Contains(q)) return true;
            if ((provider.GetCategoryBadges() ?? "").ToLowerInvariant().Contains(q)) return true;
            return false;
        }

        private DnsProvider FindProviderByIp(string ip, List<DnsProvider> catalog)
        {
            if (string.IsNullOrEmpty(ip) || catalog == null)
            {
                return null;
            }
            for (int i = 0; i < catalog.Count; i++)
            {
                DnsProvider p = catalog[i];
                if (string.Equals(p.PrimaryIPv4, ip, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(p.SecondaryIPv4, ip, StringComparison.OrdinalIgnoreCase))
                {
                    return p;
                }
            }
            return null;
        }

        private void LoadAdaptersAndState()
        {
            _suppressUiEvents = true;
            try
            {
                _adapters = NetworkDnsManager.GetAdapters(false);
                if (_adapters.Count == 0)
                {
                    _adapters = NetworkDnsManager.GetAdapters(true);
                }

                _cmbAdapter.Items.Clear();
                int selectedIdx = 0;
                for (int i = 0; i < _adapters.Count; i++)
                {
                    _cmbAdapter.Items.Add(_adapters[i]);
                    if (!string.IsNullOrEmpty(_settings.SelectedAdapterId) &&
                        _adapters[i].Id == _settings.SelectedAdapterId)
                    {
                        selectedIdx = i;
                    }
                }

                if (_adapters.Count > 0)
                {
                    _cmbAdapter.SelectedIndex = selectedIdx;
                    _selectedAdapter = _adapters[selectedIdx];
                    _settings.SelectedAdapterId = _selectedAdapter.Id;
                    if (_errorActionType == "RefreshAdapters")
                    {
                        HideErrorBanner();
                    }
                }
                else
                {
                    _selectedAdapter = null;
                    ShowErrorBanner("No network adapter detected. Connect Wi-Fi or Ethernet and refresh adapters.", "RefreshAdapters");
                }

                UpdateHeroDisplay();
                UpdateLeakMetaPreview();
            }
            finally
            {
                _suppressUiEvents = false;
            }
        }

        private void UpdateHeroDisplay()
        {
            if (_selectedAdapter == null)
            {
                _lblActiveProvider.Text = "No active network adapter found";
                _lblActiveIps.Text = "-";
                _lblActiveMeta.Text = "Connect Wi-Fi or Ethernet and click Refresh";
                _picActiveProvider.Image = ProviderIconRenderer.GetIconByBrandKey("default", 32);
                return;
            }

            string primaryIp = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
            List<DnsProvider> catalog = GetFullCatalog();
            string providerName = NetworkDnsManager.ResolveProviderName(primaryIp, catalog);
            DnsProvider matched = FindProviderByIp(primaryIp, catalog);

            _picActiveProvider.Image = matched != null
                ? ProviderIconRenderer.GetIcon(matched, 32)
                : ProviderIconRenderer.GetIconByBrandKey("current-active", 32);

            _lblActiveProvider.Text = providerName;
            if (_selectedAdapter.CurrentIpv4Dns.Count > 0)
            {
                _lblActiveIps.Text = string.Join(" / ", _selectedAdapter.CurrentIpv4Dns.ToArray());
            }
            else
            {
                _lblActiveIps.Text = "DHCP / No static DNS";
            }

            string dohLabel = _settings.EnableDoh ? "Windows 11 DoH: Enabled" : "Standard UDP DNS";
            string scanLabel = _lastScanTimeLocal == DateTime.MinValue
                ? "Last scan: Never"
                : string.Format("Last scan: {0:HH:mm:ss}", _lastScanTimeLocal);
            _lblActiveMeta.Text = string.Format("{0} | {1}", dohLabel, scanLabel);

            if (_trayIcon != null)
            {
                string trayText = string.Format("VernierDNS: {0}", providerName);
                if (trayText.Length > 63)
                {
                    trayText = trayText.Substring(0, 63);
                }
                _trayIcon.Text = trayText;
            }
        }

        private void UpdateLeakMetaPreview()
        {
            if (_lastLeakReport != null)
            {
                return;
            }
            string primaryIp = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
            string providerName = NetworkDnsManager.ResolveProviderName(primaryIp, GetFullCatalog());
            string ipDisplay = string.IsNullOrEmpty(primaryIp) ? "DHCP" : primaryIp;
            _lblLeakMeta.Text = string.Format("Active Windows DNS: {0} ({1}) | Ready to test", providerName, ipDisplay);
        }

        private void ApplySettingsToControls()
        {
            _suppressUiEvents = true;
            try
            {
                if (_settings.CategoryFilter == "Unfiltered") _cmbCategory.SelectedIndex = 1;
                else if (_settings.CategoryFilter == "AdBlocking") _cmbCategory.SelectedIndex = 2;
                else if (_settings.CategoryFilter == "Security") _cmbCategory.SelectedIndex = 3;
                else if (_settings.CategoryFilter == "Privacy") _cmbCategory.SelectedIndex = 4;
                else if (_settings.CategoryFilter == "Family") _cmbCategory.SelectedIndex = 5;
                else _cmbCategory.SelectedIndex = 0;

                _chkAutoSwitch.Checked = _settings.AutoSwitchEnabled;
                if (_trayAutoSwitchItem != null)
                {
                    _trayAutoSwitchItem.Checked = _settings.AutoSwitchEnabled;
                }

                if (_settings.ScanIntervalMinutes == 15) _cmbInterval.SelectedIndex = 0;
                else if (_settings.ScanIntervalMinutes == 60) _cmbInterval.SelectedIndex = 2;
                else if (_settings.ScanIntervalMinutes == 120) _cmbInterval.SelectedIndex = 3;
                else if (_settings.ScanIntervalMinutes == 360) _cmbInterval.SelectedIndex = 4;
                else _cmbInterval.SelectedIndex = 1;

                if (_settings.SwitchThresholdMs <= 0.1) _cmbThreshold.SelectedIndex = 0;
                else if (_settings.SwitchThresholdMs <= 3.1) _cmbThreshold.SelectedIndex = 1;
                else if (_settings.SwitchThresholdMs <= 5.1) _cmbThreshold.SelectedIndex = 2;
                else if (_settings.SwitchThresholdMs <= 10.1) _cmbThreshold.SelectedIndex = 3;
                else _cmbThreshold.SelectedIndex = 4;

                _chkDoh.Checked = _settings.EnableDoh;
            }
            finally
            {
                _suppressUiEvents = false;
            }
        }

        private void OnAdapterChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents)
            {
                return;
            }
            _selectedAdapter = _cmbAdapter.SelectedItem as AdapterInfo;
            if (_selectedAdapter != null)
            {
                _settings.SelectedAdapterId = _selectedAdapter.Id;
                SettingsStore.Save(_settings, null);
                UpdateHeroDisplay();
                UpdateLeakMetaPreview();
                RefreshListViewColors();
            }
        }

        private void OnSearchChanged(object sender, EventArgs e)
        {
            _searchQuery = _txtSearch.Text ?? "";
            _btnClearSearch.Enabled = !string.IsNullOrEmpty(_searchQuery);
            if (_isScanning)
            {
                return;
            }
            if (_lastResults.Count > 0)
            {
                RenderResults(_lastResults);
            }
            else
            {
                PopulateInitialRows();
            }
        }

        private void OnControlSettingChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents)
            {
                return;
            }

            string prevCategory = _settings.CategoryFilter;
            int catIdx = _cmbCategory.SelectedIndex;
            if (catIdx == 1) _settings.CategoryFilter = "Unfiltered";
            else if (catIdx == 2) _settings.CategoryFilter = "AdBlocking";
            else if (catIdx == 3) _settings.CategoryFilter = "Security";
            else if (catIdx == 4) _settings.CategoryFilter = "Privacy";
            else if (catIdx == 5) _settings.CategoryFilter = "Family";
            else _settings.CategoryFilter = "All";
            bool categoryChanged = !string.Equals(prevCategory, _settings.CategoryFilter, StringComparison.Ordinal);

            _settings.AutoSwitchEnabled = _chkAutoSwitch.Checked;
            if (_trayAutoSwitchItem != null)
            {
                _trayAutoSwitchItem.Checked = _settings.AutoSwitchEnabled;
            }

            int intIdx = _cmbInterval.SelectedIndex;
            if (intIdx == 0) _settings.ScanIntervalMinutes = 15;
            else if (intIdx == 2) _settings.ScanIntervalMinutes = 60;
            else if (intIdx == 3) _settings.ScanIntervalMinutes = 120;
            else if (intIdx == 4) _settings.ScanIntervalMinutes = 360;
            else _settings.ScanIntervalMinutes = 30;
            _secondsUntilNextScan = _settings.ScanIntervalMinutes * 60;

            int thIdx = _cmbThreshold.SelectedIndex;
            if (thIdx == 0) _settings.SwitchThresholdMs = 0.0;
            else if (thIdx == 1) _settings.SwitchThresholdMs = 3.0;
            else if (thIdx == 2) _settings.SwitchThresholdMs = 5.0;
            else if (thIdx == 3) _settings.SwitchThresholdMs = 10.0;
            else _settings.SwitchThresholdMs = 15.0;

            _settings.EnableDoh = _chkDoh.Checked;
            SettingsStore.Save(_settings, null);

            UpdateHeroDisplay();
            if (!_isScanning)
            {
                if (categoryChanged || _lastResults.Count == 0)
                {
                    _lastResults.Clear();
                    PopulateInitialRows();
                }
                else
                {
                    RefreshListViewColors();
                }
            }
        }

        private void PopulateInitialRows()
        {
            List<DnsProvider> pool = GetFilteredCatalog();
            _listResults.BeginUpdate();
            _listResults.Items.Clear();
            for (int i = 0; i < pool.Count; i++)
            {
                BenchmarkResult placeholder = new BenchmarkResult();
                placeholder.Provider = pool[i];
                placeholder.StatusText = "Ready";
                placeholder.IsReachable = false;
                ListViewItem item = BuildListViewItem(i + 1, placeholder, true);
                _listResults.Items.Add(item);
            }
            _listResults.EndUpdate();

            if (_activeView == "Benchmark")
            {
                _pnlZeroMatchOverlay.Visible = (pool.Count == 0);
                _pnlEmptyBanner.Visible = (_lastResults.Count == 0 && pool.Count > 0);
                if (_pnlEmptyBanner.Visible)
                {
                    string catDisplay = _cmbCategory.SelectedItem != null ? _cmbCategory.SelectedItem.ToString() : "All Free DNS";
                    _lblEmptyBannerText.Text = string.Format(
                        "No benchmark results yet for pool '{0}' ({1} servers). Run Scan Only (F5) or Scan & Switch Best (Ctrl+Shift+S).",
                        catDisplay, pool.Count);
                }
                UpdateMiddleLayout();
            }
        }

        private static string FormatStatusDisplay(BenchmarkResult res, bool isPlaceholder, bool isActive)
        {
            if (isPlaceholder)
            {
                return "READY";
            }
            if (isActive)
            {
                return "ACTIVE";
            }
            if (!res.IsReachable)
            {
                if (string.Equals(res.StatusText, "Timeout", StringComparison.OrdinalIgnoreCase))
                {
                    return "TIMEOUT";
                }
                return (res.StatusText ?? "UNREACHABLE").ToUpperInvariant();
            }
            if (res.HijackDetected)
            {
                return "HIJACK";
            }
            if (string.Equals(res.StatusText, "Healthy", StringComparison.OrdinalIgnoreCase))
            {
                return "OK";
            }
            if (res.StatusText != null && res.StatusText.StartsWith("Loss", StringComparison.OrdinalIgnoreCase))
            {
                return res.StatusText.ToUpperInvariant();
            }
            return (res.StatusText ?? "OK").ToUpperInvariant();
        }

        private ListViewItem BuildListViewItem(int rank, BenchmarkResult res, bool isPlaceholder)
        {
            DnsProvider p = res.Provider;
            ListViewItem item = new ListViewItem(isPlaceholder ? "-" : rank.ToString());
            item.Tag = res;
            item.SubItems.Add(p.Name);
            item.SubItems.Add(p.GetIpDisplay());
            item.SubItems.Add(p.GetCategoryBadges());

            if (isPlaceholder)
            {
                item.SubItems.Add("-");
                item.SubItems.Add("-");
                item.SubItems.Add("-");
                item.SubItems.Add("-");
                item.SubItems.Add("READY");
            }
            else if (!res.IsReachable)
            {
                item.SubItems.Add("Timeout");
                item.SubItems.Add("-");
                item.SubItems.Add(string.Format("{0:F0}%", res.PacketLossPct));
                item.SubItems.Add("-");
                item.SubItems.Add(FormatStatusDisplay(res, false, false));
            }
            else
            {
                item.SubItems.Add(string.Format("{0:F1} ms", res.MedianMs));
                item.SubItems.Add(string.Format("{0:F1} ms", res.JitterMs));
                item.SubItems.Add(string.Format("{0:F0}%", res.PacketLossPct));
                item.SubItems.Add(string.Format("{0:F1}", res.Score));

                string activeIp = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
                bool isActive = !string.IsNullOrEmpty(activeIp) &&
                    string.Equals(activeIp, p.PrimaryIPv4, StringComparison.OrdinalIgnoreCase);
                item.SubItems.Add(FormatStatusDisplay(res, false, isActive));
            }

            return item;
        }

        private void OnListColumnClick(object sender, ColumnClickEventArgs e)
        {
            if (_lastResults == null || _lastResults.Count == 0)
            {
                return;
            }
            if (e.Column != 0 && e.Column != 1 && e.Column != 4 && e.Column != 5 && e.Column != 6 && e.Column != 7)
            {
                return;
            }

            if (_sortColumn == e.Column)
            {
                _sortAscending = !_sortAscending;
            }
            else
            {
                _sortColumn = e.Column;
                _sortAscending = true;
            }

            _lastResults.Sort(delegate(BenchmarkResult a, BenchmarkResult b)
            {
                if (a.IsReachable != b.IsReachable)
                {
                    return a.IsReachable ? -1 : 1;
                }
                int cmp = 0;
                if (_sortColumn == 1)
                {
                    cmp = string.Compare(a.Provider.Name, b.Provider.Name, StringComparison.OrdinalIgnoreCase);
                }
                else if (_sortColumn == 4)
                {
                    cmp = a.MedianMs.CompareTo(b.MedianMs);
                }
                else if (_sortColumn == 5)
                {
                    cmp = a.JitterMs.CompareTo(b.JitterMs);
                }
                else if (_sortColumn == 6)
                {
                    cmp = a.PacketLossPct.CompareTo(b.PacketLossPct);
                }
                else
                {
                    cmp = a.Score.CompareTo(b.Score);
                }
                return _sortAscending ? cmp : -cmp;
            });

            RenderResults(_lastResults);
            _listResults.Invalidate();
        }

        private void CancelActiveScan()
        {
            if (_scanCts != null)
            {
                _scanCts.Cancel();
                _lblScanStatus.Text = "Cancelling benchmark...";
            }
        }

        private void OnScanAndSwitchClick(object sender, EventArgs e)
        {
            if (_isScanning)
            {
                CancelActiveScan();
                return;
            }
            SwitchActiveView("Benchmark");
            StartScanAsync(true, "Manual Scan & Switch", true);
        }

        private void OnScanOnlyClick(object sender, EventArgs e)
        {
            if (_isScanning)
            {
                return;
            }
            SwitchActiveView("Benchmark");
            StartScanAsync(false, "Manual Scan Only", false);
        }

        private void StartScanAsync(bool allowSwitch, string triggerReason)
        {
            StartScanAsync(allowSwitch, triggerReason, false);
        }

        private async void StartScanAsync(bool allowSwitch, string triggerReason, bool forceSwitchToBest)
        {
            if (_isScanning)
            {
                return;
            }

            if (allowSwitch && !_isAdmin && forceSwitchToBest)
            {
                ShowErrorBanner("Administrator privileges are required to switch DNS settings. Use Scan Only (F5) or elevate.", "Elevate");
            }

            string currentIp = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
            List<DnsProvider> pool = DnsCatalog.EnsureCurrentDnsInPool(GetFilteredCatalog(), currentIp);
            if (pool.Count == 0)
            {
                _pnlZeroMatchOverlay.Visible = true;
                _pnlEmptyBanner.Visible = false;
                UpdateMiddleLayout();
                _lblScanStatus.Text = "No DNS servers match the selected filter.";
                return;
            }

            _isScanning = true;
            _scanCts = new CancellationTokenSource();
            CancellationToken ct = _scanCts.Token;

            _btnScanAndSwitch.Text = "Cancel Scan";
            ApplyScanButtonTheme();
            _btnScanOnly.Enabled = false;
            _btnRestoreDhcp.Enabled = false;
            _cmbCategory.Enabled = false;
            _cmbAdapter.Enabled = false;
            _btnRefreshAdapters.Enabled = false;
            _btnEmptyBannerAction.Enabled = false;
            _pnlProgressFill.Width = 0;

            _lblScanStatus.Text = string.Format("Benchmarking 1 of {0}: starting UDP probes ({1})...", pool.Count, triggerReason);
            LogEvent(string.Format("Started scan ({0}) across {1} servers [Pool: {2}].",
                triggerReason, pool.Count, _settings.CategoryFilter));

            List<BenchmarkResult> liveResults = new List<BenchmarkResult>();
            string scanExceptionMsg = null;
            try
            {
                liveResults = await DnsWireBenchmark.BenchmarkAllAsync(
                    pool,
                    delegate(BenchmarkResult res, int done, int total)
                    {
                        if (IsDisposed || _isExiting)
                        {
                            return;
                        }
                        try
                        {
                            BeginInvoke((MethodInvoker)delegate
                            {
                                double pct = total > 0 ? ((double)done / (double)total) : 0.0;
                                _pnlProgressFill.Width = (int)(_pnlProgressTrack.Width * pct);
                                string outcome = res.IsReachable
                                    ? string.Format("{0:F1} ms", res.MedianMs)
                                    : res.StatusText;
                                _lblScanStatus.Text = string.Format("Benchmarking {0} of {1}: {2} - {3}",
                                    done, total, res.Provider.Name, outcome);
                            });
                        }
                        catch
                        {
                        }
                    },
                    ct,
                    6,
                    53,
                    1200);
            }
            catch (Exception ex)
            {
                scanExceptionMsg = ex.Message;
                LogEvent("Scan error: " + ex.Message);
            }
            finally
            {
                _isScanning = false;
                if (_scanCts != null)
                {
                    _scanCts.Dispose();
                    _scanCts = null;
                }
            }

            _btnScanAndSwitch.Text = "Scan & Switch Best";
            ApplyScanButtonTheme();
            _btnScanOnly.Enabled = true;
            _btnRestoreDhcp.Enabled = true;
            _cmbCategory.Enabled = true;
            _cmbAdapter.Enabled = true;
            _btnRefreshAdapters.Enabled = true;
            _btnEmptyBannerAction.Enabled = true;

            if (ct.IsCancellationRequested)
            {
                _lblScanStatus.Text = "Scan cancelled by user.";
                _pnlProgressFill.Width = 0;
                LogEvent("Scan cancelled.");
                return;
            }

            if (!string.IsNullOrEmpty(scanExceptionMsg))
            {
                ShowErrorBanner("DNS benchmark failed: " + scanExceptionMsg, "RetryScan");
                _lblScanStatus.Text = "Scan failed. See error banner above.";
                return;
            }

            _sortColumn = 0;
            _sortAscending = true;
            _lastResults = liveResults;
            _lastScanTimeLocal = DateTime.Now;
            _secondsUntilNextScan = _settings.ScanIntervalMinutes * 60;
            _pnlProgressFill.Width = _pnlProgressTrack.Width;

            _pnlEmptyBanner.Visible = false;
            _pnlZeroMatchOverlay.Visible = false;
            UpdateMiddleLayout();
            RenderResults(_lastResults);

            bool anyReachable = false;
            for (int i = 0; i < _lastResults.Count; i++)
            {
                if (_lastResults[i].IsReachable)
                {
                    anyReachable = true;
                    break;
                }
            }

            if (!anyReachable)
            {
                ShowErrorBanner("All benchmarked DNS servers timed out. Check internet connectivity or firewall UDP port 53.", "RetryScan");
                _lblScanStatus.Text = "Scan complete. No reachable DNS server found.";
                UpdateHeroDisplay();
                return;
            }

            if (allowSwitch && _selectedAdapter != null)
            {
                string activeIpNow = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
                SwitchDecision decision = AutoSwitchDecider.Evaluate(
                    _lastResults, activeIpNow, _settings.SwitchThresholdMs, forceSwitchToBest);

                if (decision.ShouldSwitch && decision.TargetProvider != null)
                {
                    DnsOperationResult op = NetworkDnsManager.ApplyDns(
                        _selectedAdapter, decision.TargetProvider, _settings.EnableDoh, _settings.ConfigureIpv6);
                    if (op.Success)
                    {
                        HideErrorBanner();
                        LoadAdaptersAndState();
                        RenderResults(_lastResults);
                        _lblScanStatus.Text = op.Message;
                        LogEvent(op.Message + " (" + decision.Reason + ")");
                        ShowTrayNotification("VernierDNS Switched DNS", op.Message);
                    }
                    else
                    {
                        string actionType = op.Message.IndexOf("Administrator", StringComparison.OrdinalIgnoreCase) >= 0
                            ? "Elevate"
                            : "RefreshAdapters";
                        ShowErrorBanner(op.Message, actionType);
                        _lblScanStatus.Text = op.Message;
                        LogEvent("Switch failed: " + op.Message);
                    }
                }
                else
                {
                    HideErrorBanner();
                    _lblScanStatus.Text = decision.Reason;
                    LogEvent(decision.Reason);
                }
            }
            else
            {
                HideErrorBanner();
                string summary = string.Format("Scan complete. Fastest: {0} ({1:F1} ms).",
                    _lastResults[0].Provider.Name, _lastResults[0].MedianMs);
                _lblScanStatus.Text = summary;
                LogEvent(summary);
            }

            UpdateHeroDisplay();
        }

        private void RenderResults(List<BenchmarkResult> results)
        {
            List<BenchmarkResult> visible = new List<BenchmarkResult>();
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].Provider != null && MatchesSearch(results[i].Provider))
                {
                    visible.Add(results[i]);
                }
            }

            _listResults.BeginUpdate();
            _listResults.Items.Clear();
            for (int i = 0; i < visible.Count; i++)
            {
                _listResults.Items.Add(BuildListViewItem(i + 1, visible[i], false));
            }
            _listResults.EndUpdate();

            if (_activeView == "Benchmark")
            {
                _pnlZeroMatchOverlay.Visible = (visible.Count == 0);
                UpdateMiddleLayout();
            }
        }

        private void RefreshListViewColors()
        {
            if (_lastResults != null && _lastResults.Count > 0)
            {
                RenderResults(_lastResults);
            }
            else
            {
                _listResults.Invalidate();
            }
        }

        // DNS Leak Test Execution
        private void CancelLeakTest()
        {
            if (_leakCts != null)
            {
                _leakCts.Cancel();
                _lblScanStatus.Text = "Cancelling DNS leak test...";
            }
        }

        private async void OnRunLeakTestClick(object sender, EventArgs e)
        {
            if (_isLeakTesting)
            {
                CancelLeakTest();
                return;
            }

            _isLeakTesting = true;
            _leakCts = new CancellationTokenSource();
            CancellationToken ct = _leakCts.Token;

            _btnRunLeakTest.Text = "Cancel Leak Test";
            ApplyLeakTestButtonTheme();
            _btnCopyLeakReport.Enabled = false;
            _pnlLeakEmptyBanner.Visible = false;
            _pnlProgressFill.Width = 0;
            UpdateMiddleLayout();

            string primaryIp = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
            string providerName = NetworkDnsManager.ResolveProviderName(primaryIp, GetFullCatalog());
            _lblLeakBadge.Text = "TESTING";
            _lblLeakTitle.Text = "Running DNS leak probe...";
            _lblLeakDetail.Text = "Sending unique subdomain lookups through the Windows DNS resolver stack.";
            _lblLeakRecommendation.Text = "Please wait while egress resolvers are identified.";
            ApplyLeakSummaryColors();
            LogEvent(string.Format("Started DNS leak test (active DNS: {0} {1}).", providerName, primaryIp));

            DnsLeakReport report = null;
            try
            {
                report = await DnsLeakTestService.RunLeakTestAsync(
                    _selectedAdapter,
                    providerName,
                    _settings.EnableDoh,
                    delegate(string msg, int pct)
                    {
                        if (IsDisposed || _isExiting) return;
                        try
                        {
                            BeginInvoke((MethodInvoker)delegate
                            {
                                _pnlProgressFill.Width = (int)(_pnlProgressTrack.Width * (pct / 100.0));
                                _lblScanStatus.Text = msg;
                            });
                        }
                        catch
                        {
                        }
                    },
                    ct);
            }
            catch (Exception ex)
            {
                report = new DnsLeakReport();
                report.VerdictCode = "Error";
                report.VerdictTitle = "DNS leak test failed";
                report.VerdictDetail = ex.Message;
            }
            finally
            {
                _isLeakTesting = false;
                if (_leakCts != null)
                {
                    _leakCts.Dispose();
                    _leakCts = null;
                }
            }

            _btnRunLeakTest.Text = "Run DNS Leak Test";
            ApplyLeakTestButtonTheme();
            _lastLeakReport = report;
            _pnlProgressFill.Width = report != null && report.Success ? _pnlProgressTrack.Width : 0;

            RenderLeakReport(report);
            UpdateMiddleLayout();
        }

        private void RenderLeakReport(DnsLeakReport report)
        {
            if (report == null)
            {
                return;
            }

            if (report.VerdictCode == "NoLeak") _lblLeakBadge.Text = "NO LEAK";
            else if (report.VerdictCode == "LeakDetected") _lblLeakBadge.Text = "LEAK";
            else if (report.VerdictCode == "Mixed") _lblLeakBadge.Text = "MIXED";
            else _lblLeakBadge.Text = "ERROR";

            _lblLeakTitle.Text = report.VerdictTitle;
            _lblLeakDetail.Text = string.IsNullOrEmpty(report.VerdictDetail) ? report.ErrorMessage : report.VerdictDetail;
            _lblLeakRecommendation.Text = report.Recommendation;

            string clientPart = string.IsNullOrEmpty(report.ClientIp)
                ? "Public IP: Unavailable"
                : string.Format("Public IP: {0} ({1})", report.ClientIp, string.IsNullOrEmpty(report.ClientAsn) ? report.ClientCountry : report.ClientAsn);
            string dnsPart = string.Format("Configured DNS: {0}", string.IsNullOrEmpty(report.ConfiguredProviderName) ? "DHCP" : report.ConfiguredProviderName);
            string srcPart = string.IsNullOrEmpty(report.SourceUsed)
                ? ""
                : string.Format(" | Source: {0} at {1:HH:mm:ss}", report.SourceUsed, report.TestedAtLocal);
            _lblLeakMeta.Text = string.Format("{0} | {1}{2}", clientPart, dnsPart, srcPart);

            ApplyLeakSummaryColors();

            _listLeakResolvers.BeginUpdate();
            _listLeakResolvers.Items.Clear();
            if (report.Resolvers != null)
            {
                for (int i = 0; i < report.Resolvers.Count; i++)
                {
                    LeakResolverEntry entry = report.Resolvers[i];
                    ListViewItem item = new ListViewItem((i + 1).ToString());
                    item.Tag = entry;
                    item.SubItems.Add(entry.Ip);
                    item.SubItems.Add(string.IsNullOrEmpty(entry.Asn) ? "Unknown ASN" : entry.Asn);
                    item.SubItems.Add(string.IsNullOrEmpty(entry.Country) ? "Unknown" : entry.Country);
                    item.SubItems.Add(entry.Assessment);
                    _listLeakResolvers.Items.Add(item);
                }
            }
            _listLeakResolvers.EndUpdate();

            _btnCopyLeakReport.Enabled = report.Resolvers != null && report.Resolvers.Count > 0;
            _lblScanStatus.Text = string.Format("DNS Leak Test: {0} ({1} resolver(s) observed).",
                report.VerdictTitle, report.Resolvers != null ? report.Resolvers.Count : 0);
            LogEvent(string.Format("DNS Leak Test: {0} ({1}).", report.VerdictTitle, report.VerdictDetail));
        }

        private void OnCopyLeakReportClick(object sender, EventArgs e)
        {
            if (_lastLeakReport == null)
            {
                return;
            }
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(string.Format("VernierDNS Leak Test ({0:yyyy-MM-dd HH:mm:ss})", _lastLeakReport.TestedAtLocal));
            sb.AppendLine("Verdict: " + _lastLeakReport.VerdictTitle);
            sb.AppendLine("Detail: " + _lastLeakReport.VerdictDetail);
            sb.AppendLine("Recommendation: " + _lastLeakReport.Recommendation);
            sb.AppendLine("Public IP: " + _lastLeakReport.ClientIp + " (" + _lastLeakReport.ClientAsn + ")");
            sb.AppendLine("Configured DNS: " + _lastLeakReport.ConfiguredProviderName + " (" + _lastLeakReport.ConfiguredPrimaryIp + ")");
            sb.AppendLine("Observed Resolvers:");
            if (_lastLeakReport.Resolvers != null)
            {
                for (int i = 0; i < _lastLeakReport.Resolvers.Count; i++)
                {
                    LeakResolverEntry r = _lastLeakReport.Resolvers[i];
                    sb.AppendLine(string.Format("  {0}. {1} | {2} | {3} | {4}", i + 1, r.Ip, r.Asn, r.Country, r.Assessment));
                }
            }
            Clipboard.SetText(sb.ToString());
            _lblScanStatus.Text = "Copied DNS leak report to clipboard.";
        }

        private void OnRestoreDhcpClick(object sender, EventArgs e)
        {
            if (_selectedAdapter == null)
            {
                ShowErrorBanner("No network adapter selected. Refresh adapters before restoring DHCP.", "RefreshAdapters");
                return;
            }
            DnsOperationResult op = NetworkDnsManager.RestoreDhcp(_selectedAdapter, _settings.ConfigureIpv6);
            _lblScanStatus.Text = op.Message;
            LogEvent(op.Message);
            if (op.Success)
            {
                HideErrorBanner();
                LoadAdaptersAndState();
                RefreshListViewColors();
                ShowTrayNotification("VernierDNS", op.Message);
            }
            else
            {
                string actionType = op.Message.IndexOf("Administrator", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "Elevate"
                    : "RefreshAdapters";
                ShowErrorBanner(op.Message, actionType);
            }
        }

        private void OnOpenSettingsClick(object sender, EventArgs e)
        {
            using (SettingsDialog dlg = new SettingsDialog(_settings))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    SettingsStore.Save(_settings, null);
                    UpdateHeroDisplay();
                    if (!_isScanning && _lastResults.Count == 0)
                    {
                        PopulateInitialRows();
                    }
                    LogEvent("Settings saved.");
                }
            }
        }

        private void OnRowDoubleClick(object sender, EventArgs e)
        {
            SwitchSelectedRow();
        }

        private void OnListKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                SwitchSelectedRow();
            }
        }

        private void OnContextSwitchClick(object sender, EventArgs e)
        {
            SwitchSelectedRow();
        }

        private void SwitchSelectedRow()
        {
            if (_listResults.SelectedItems.Count == 0 || _selectedAdapter == null)
            {
                return;
            }
            BenchmarkResult res = _listResults.SelectedItems[0].Tag as BenchmarkResult;
            if (res == null || res.Provider == null)
            {
                return;
            }
            DnsOperationResult op = NetworkDnsManager.ApplyDns(
                _selectedAdapter, res.Provider, _settings.EnableDoh, _settings.ConfigureIpv6);
            _lblScanStatus.Text = op.Message;
            LogEvent(op.Message);
            if (op.Success)
            {
                HideErrorBanner();
                LoadAdaptersAndState();
                RefreshListViewColors();
                ShowTrayNotification("VernierDNS Switched DNS", op.Message);
            }
            else
            {
                string actionType = op.Message.IndexOf("Administrator", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "Elevate"
                    : "RefreshAdapters";
                ShowErrorBanner(op.Message, actionType);
            }
        }

        private void OnContextCopyClick(object sender, EventArgs e)
        {
            if (_listResults.SelectedItems.Count == 0)
            {
                return;
            }
            BenchmarkResult res = _listResults.SelectedItems[0].Tag as BenchmarkResult;
            if (res != null && res.Provider != null)
            {
                Clipboard.SetText(res.Provider.GetIpDisplay());
                _lblScanStatus.Text = "Copied DNS IPs to clipboard: " + res.Provider.GetIpDisplay();
            }
        }

        private async void OnContextBenchmarkSingleClick(object sender, EventArgs e)
        {
            if (_isScanning || _listResults.SelectedItems.Count == 0)
            {
                return;
            }
            BenchmarkResult res = _listResults.SelectedItems[0].Tag as BenchmarkResult;
            if (res == null || res.Provider == null)
            {
                return;
            }

            _lblScanStatus.Text = string.Format("Benchmarking {0}...", res.Provider.Name);
            BenchmarkResult updated = await System.Threading.Tasks.Task.Run(delegate()
            {
                return DnsWireBenchmark.BenchmarkProvider(res.Provider, CancellationToken.None, 53, 1200);
            });

            for (int i = 0; i < _lastResults.Count; i++)
            {
                if (_lastResults[i].Provider.Id == updated.Provider.Id)
                {
                    _lastResults[i] = updated;
                    break;
                }
            }
            if (_lastResults.Count > 0)
            {
                _lastResults.Sort(delegate(BenchmarkResult a, BenchmarkResult b)
                {
                    if (a.IsReachable != b.IsReachable) return a.IsReachable ? -1 : 1;
                    return a.Score.CompareTo(b.Score);
                });
                RenderResults(_lastResults);
            }
            _lblScanStatus.Text = string.Format("{0}: {1}",
                updated.Provider.Name,
                updated.IsReachable ? string.Format("{0:F1} ms (Jitter {1:F1} ms)", updated.MedianMs, updated.JitterMs) : updated.StatusText);
        }

        private void OnActivityLogClick(object sender, EventArgs e)
        {
            using (Form logDlg = new Form())
            {
                logDlg.Text = "VernierDNS: Activity Log";
                logDlg.ClientSize = new Size(700, 440);
                logDlg.MinimumSize = new Size(520, 320);
                logDlg.StartPosition = FormStartPosition.CenterParent;
                logDlg.KeyPreview = true;
                logDlg.BackColor = DarkTheme.BgRoot;
                logDlg.ForeColor = DarkTheme.TextPrimary;
                logDlg.Font = _fontBase;
                logDlg.HandleCreated += delegate { DarkTheme.EnableDarkTitleBar(logDlg.Handle); };

                TextBox txt = new TextBox();
                txt.Multiline = true;
                txt.ReadOnly = true;
                txt.ScrollBars = ScrollBars.Vertical;
                txt.Location = new Point(16, 16);
                txt.Size = new Size(668, 360);
                txt.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                txt.BackColor = DarkTheme.BgCard;
                txt.ForeColor = DarkTheme.TextPrimary;
                txt.Font = _fontMono;
                txt.BorderStyle = BorderStyle.FixedSingle;
                txt.TabIndex = 0;
                txt.AccessibleName = "Activity Log Entries";
                txt.HandleCreated += delegate { DarkTheme.ApplyControlDarkChrome(txt); };
                txt.Text = _activityLog.Count > 0
                    ? string.Join(Environment.NewLine, _activityLog.ToArray())
                    : "No activity recorded yet.";
                txt.SelectionStart = 0;
                txt.SelectionLength = 0;
                logDlg.Controls.Add(txt);

                ModernButton btnClose = new ModernButton();
                btnClose.Text = "Close";
                btnClose.Location = new Point(584, 390);
                btnClose.Size = new Size(100, 34);
                btnClose.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                btnClose.NormalBackColor = DarkTheme.BgCardAlt;
                btnClose.HoverBackColor = DarkTheme.BgHover;
                btnClose.BorderColor = DarkTheme.Border;
                btnClose.ForeColor = DarkTheme.TextPrimary;
                btnClose.TabIndex = 1;
                btnClose.AccessibleName = "Close Activity Log";
                btnClose.Click += delegate { logDlg.Close(); };
                logDlg.Controls.Add(btnClose);
                logDlg.CancelButton = btnClose;

                logDlg.ShowDialog(this);
            }
        }

        private void LogEvent(string message)
        {
            string entry = string.Format("[{0:HH:mm:ss}] {1}", DateTime.Now, message);
            _activityLog.Insert(0, entry);
            if (_activityLog.Count > 200)
            {
                _activityLog.RemoveAt(_activityLog.Count - 1);
            }
        }

        private void ShowTrayNotification(string title, string message)
        {
            if (_trayIcon != null && _trayIcon.Visible)
            {
                _trayIcon.ShowBalloonTip(3000, title, message, ToolTipIcon.Info);
            }
        }

        private void RestoreFromTray()
        {
            ShowInTaskbar = true;
            Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Activate();
            BringToFront();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_isExiting && _settings.MinimizeToTrayOnClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                ShowInTaskbar = false;
                ShowTrayNotification("VernierDNS Running in Background",
                    "VernierDNS continues monitoring DNS performance from the system tray.");
                return;
            }
            base.OnFormClosing(e);
        }

        private void ExitApplication()
        {
            _isExiting = true;
            try
            {
                NetworkChange.NetworkAvailabilityChanged -= OnNetworkChanged;
                NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
                if (_scanCts != null) _scanCts.Cancel();
                if (_leakCts != null) _leakCts.Cancel();
                if (_tickTimer != null) _tickTimer.Stop();
                if (_networkDebounceTimer != null) _networkDebounceTimer.Stop();
                if (_startupScanTimer != null) _startupScanTimer.Stop();
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                SettingsStore.Save(_settings, null);
            }
            catch
            {
            }
            Application.Exit();
        }

        // Owner-draw ListView rendering
        private void OnDrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (SolidBrush bg = new SolidBrush(DarkTheme.BgCardAlt))
            using (Pen border = new Pen(DarkTheme.BorderSubtle, 1f))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
                e.Graphics.DrawLine(border, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(border, e.Bounds.Right - 1, e.Bounds.Top + 4, e.Bounds.Right - 1, e.Bounds.Bottom - 4);
            }

            string headerText = e.Header.Text ?? "";
            if (sender == _listResults && _lastResults != null && _lastResults.Count > 0 && e.ColumnIndex == _sortColumn)
            {
                headerText = headerText + (_sortAscending ? " ^" : " v");
            }

            Rectangle textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 16), e.Bounds.Height);
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (e.Header.TextAlign == HorizontalAlignment.Right) flags |= TextFormatFlags.Right;
            else if (e.Header.TextAlign == HorizontalAlignment.Center) flags |= TextFormatFlags.HorizontalCenter;
            else flags |= TextFormatFlags.Left;

            TextRenderer.DrawText(e.Graphics, headerText, _fontHeader,
                textRect, DarkTheme.TextSecondary, flags);
        }

        private void OnDrawItem(object sender, DrawListViewItemEventArgs e)
        {
            e.DrawDefault = false;
        }

        private void OnDrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            BenchmarkResult res = e.Item.Tag as BenchmarkResult;
            string activeIp = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
            bool isActive = res != null && res.Provider != null && !string.IsNullOrEmpty(activeIp) &&
                string.Equals(activeIp, res.Provider.PrimaryIPv4, StringComparison.OrdinalIgnoreCase);

            Color rowBg = (e.ItemIndex % 2 == 0) ? DarkTheme.BgCard : DarkTheme.BgRowAlt;
            if (isActive)
            {
                rowBg = DarkTheme.BgActiveRow;
            }
            if (e.Item.Selected)
            {
                rowBg = DarkTheme.BgHover;
            }

            using (SolidBrush bg = new SolidBrush(rowBg))
            using (Pen sep = new Pen(DarkTheme.BorderSubtle, 1f))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
                e.Graphics.DrawLine(sep, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }

            int col = e.ColumnIndex;
            string text = e.SubItem.Text ?? "";

            // Provider Column with 22x22 Brand Icon
            if (col == 1 && res != null && res.Provider != null)
            {
                Bitmap iconBmp = ProviderIconRenderer.GetIcon(res.Provider, 22);
                int iconY = e.Bounds.Y + Math.Max(0, (e.Bounds.Height - 22) / 2);
                e.Graphics.DrawImage(iconBmp, e.Bounds.X + 8, iconY, 22, 22);

                Color nameCol = isActive ? DarkTheme.Success : DarkTheme.TextPrimary;
                Rectangle nameRect = new Rectangle(e.Bounds.X + 36, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 42), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, text, _fontBold, nameRect, nameCol,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                return;
            }

            // Custom latency bar in Column 4
            if (col == 4 && res != null && res.IsReachable)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int barAreaW = Math.Max(20, e.Bounds.Width - 82);
                int barX = e.Bounds.X + 8;
                int barY = e.Bounds.Y + (e.Bounds.Height - 8) / 2;
                double clamped = Math.Min(150.0, Math.Max(1.0, res.MedianMs));
                int fillW = Math.Max(6, (int)((clamped / 150.0) * barAreaW));

                Color barColor = DarkTheme.Success;
                if (res.MedianMs >= 110.0) barColor = DarkTheme.Danger;
                else if (res.MedianMs >= 65.0) barColor = DarkTheme.Warning;
                else if (res.MedianMs >= 30.0) barColor = DarkTheme.AccentTextOnSurface;

                using (GraphicsPath trackPath = DarkTheme.CreateRoundedRect(new Rectangle(barX, barY, barAreaW, 8), 3))
                using (GraphicsPath fillPath = DarkTheme.CreateRoundedRect(new Rectangle(barX, barY, fillW, 8), 3))
                using (SolidBrush track = new SolidBrush(DarkTheme.BgCardAlt))
                using (SolidBrush fill = new SolidBrush(barColor))
                {
                    e.Graphics.FillPath(track, trackPath);
                    e.Graphics.FillPath(fill, fillPath);
                }

                Rectangle latRect = new Rectangle(barX + barAreaW + 6, e.Bounds.Y, 68, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, text, _fontMonoBold,
                    latRect, barColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
                return;
            }

            Color fg = DarkTheme.TextPrimary;
            Font font = _fontBase;
            if (col == 0)
            {
                fg = (e.ItemIndex == 0 && res != null && res.IsReachable) ? DarkTheme.Success : DarkTheme.TextMuted;
                font = _fontStatus;
            }
            else if (col == 2)
            {
                fg = DarkTheme.TextSecondary;
                font = _fontMono;
            }
            else if (col == 3)
            {
                fg = DarkTheme.TextMuted;
                font = _fontSmall;
            }
            else if (col == 5 || col == 6 || col == 7)
            {
                fg = DarkTheme.TextPrimary;
                font = _fontMono;
            }
            else if (col == 8)
            {
                font = _fontStatus;
                if (text == "ACTIVE" || text == "OK") fg = DarkTheme.Success;
                else if (text == "HIJACK" || text == "TIMEOUT" || text == "SERVFAIL" || text == "REFUSED" || text == "FORMERR") fg = DarkTheme.Danger;
                else if (text.StartsWith("LOSS") || text == "CANCELLED") fg = DarkTheme.Warning;
                else fg = DarkTheme.TextMuted;
            }

            Rectangle rect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 16), e.Bounds.Height);
            TextFormatFlags align = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            HorizontalAlignment hAlign = _listResults.Columns[col].TextAlign;
            if (hAlign == HorizontalAlignment.Right) align |= TextFormatFlags.Right;
            else if (hAlign == HorizontalAlignment.Center) align |= TextFormatFlags.HorizontalCenter;
            else align |= TextFormatFlags.Left;

            TextRenderer.DrawText(e.Graphics, text, font, rect, fg, align);
        }

        private void OnDrawLeakSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            LeakResolverEntry entry = e.Item.Tag as LeakResolverEntry;
            Color rowBg = (e.ItemIndex % 2 == 0) ? DarkTheme.BgCard : DarkTheme.BgRowAlt;
            if (e.Item.Selected)
            {
                rowBg = DarkTheme.BgHover;
            }

            using (SolidBrush bg = new SolidBrush(rowBg))
            using (Pen sep = new Pen(DarkTheme.BorderSubtle, 1f))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
                e.Graphics.DrawLine(sep, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }

            int col = e.ColumnIndex;
            string text = e.SubItem.Text ?? "";
            Color fg = DarkTheme.TextPrimary;
            Font font = _fontBase;

            if (col == 0)
            {
                fg = DarkTheme.TextMuted;
                font = _fontStatus;
            }
            else if (col == 1)
            {
                fg = DarkTheme.AccentTextOnSurface;
                font = _fontMonoBold;
            }
            else if (col == 3)
            {
                fg = DarkTheme.TextSecondary;
            }
            else if (col == 4)
            {
                font = _fontStatus;
                if (entry != null && entry.Assessment == "Matches Active DNS") fg = DarkTheme.Success;
                else if (entry != null && entry.Assessment == "ISP Leak") fg = DarkTheme.Danger;
                else fg = DarkTheme.Warning;
            }

            Rectangle rect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 16), e.Bounds.Height);
            TextFormatFlags align = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            HorizontalAlignment hAlign = _listLeakResolvers.Columns[col].TextAlign;
            if (hAlign == HorizontalAlignment.Right) align |= TextFormatFlags.Right;
            else if (hAlign == HorizontalAlignment.Center) align |= TextFormatFlags.HorizontalCenter;
            else align |= TextFormatFlags.Left;

            TextRenderer.DrawText(e.Graphics, text, font, rect, fg, align);
        }
    }
}
