using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VernierDNS
{
    public class MainForm : Form
    {
        private AppSettings _settings;
        private List<AdapterInfo> _adapters;
        private AdapterInfo _selectedAdapter;
        private NetworkContext _currentNetworkContext;
        private NetworkProfileRule _matchedRule;
        private List<BenchmarkResult> _lastResults;
        private DnsLeakReport _lastLeakReport;
        private List<DnsInspectionRow> _lastInspectorRows;
        private DnsProvider _inspectorTargetProvider;
        private List<string> _activityLog;
        private Icon _appIcon;
        private ImageList _rowHeightSpacer;

        private bool _isScanning;
        private bool _isLeakTesting;
        private bool _isInspecting;
        private bool _isExiting;
        private bool _suppressUiEvents;
        private bool _isAdmin;
        private string _activeView; // "Benchmark", "LeakTest", or "Inspector"
        private string _searchQuery;
        private int _sortColumn;
        private bool _sortAscending;
        private CancellationTokenSource _scanCts;
        private CancellationTokenSource _leakCts;
        private CancellationTokenSource _inspectorCts;
        private CancellationTokenSource _contextCts;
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
        private readonly Font _fontTitle = new Font("Segoe UI", 15.5f, FontStyle.Bold);
        private readonly Font _fontSubTitle = new Font("Segoe UI", 12.0f, FontStyle.Bold);
        private readonly Font _fontActionPrimary = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        private readonly Font _fontStatus = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        private readonly Font _fontSmall = new Font("Segoe UI", 8.5f);
        private readonly Font _fontSmallBold = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        private readonly Font _fontMono = new Font("Consolas", 9.0f);
        private readonly Font _fontMonoBold = new Font("Consolas", 9.5f, FontStyle.Bold);

        // Hero Controls
        private RoundedPanel _pnlHero;
        private Label _lblAdapter;
        private ThemedComboBox _cmbAdapter;
        private ModernButton _btnRefreshAdapters;
        private Label _lblAdminBadge;
        private ModernButton _btnElevate;
        private ModernButton _btnThemeToggle;
        private Label _lblContextBadge;
        private Label _lblPolicyBadge;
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
        private ModernButton _btnTabInspector;
        private Label _lblSearch;
        private TextBox _txtSearch;
        private ModernButton _btnClearSearch;

        // Control Strip (Benchmark View)
        private RoundedPanel _pnlControls;
        private Label _lblSwitchMode;
        private ThemedComboBox _cmbSwitchMode;
        private Label _lblCat;
        private ThemedComboBox _cmbCategory;
        private ThemedCheckBox _chkAutoSwitch;
        private Label _lblEvery;
        private ThemedComboBox _cmbInterval;
        private Label _lblThresh;
        private ThemedComboBox _cmbThreshold;
        private ThemedCheckBox _chkDoh;
        private ThemedCheckBox _chkIpv6;
        private Label _lblPolicyHint;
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
        private ToolStripMenuItem _miPinFailover;
        private ToolStripMenuItem _miDisableProvider;
        private ToolStripMenuItem _miInspectWithResolver;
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
        private ModernButton _btnEnableIpv6AndReapply;
        private ModernButton _btnCopyLeakReport;
        private RoundedPanel _pnlLeakEmptyBanner;
        private Label _lblLeakEmptyText;
        private BufferedListView _listLeakResolvers;

        // DNS Inspector View (Tab 3)
        private RoundedPanel _pnlInspectorBar;
        private Label _lblInspectorDomain;
        private TextBox _txtInspectorDomain;
        private Label _lblInspectorType;
        private ThemedComboBox _cmbInspectorQType;
        private Label _lblInspectorScope;
        private ThemedComboBox _cmbInspectorScope;
        private ThemedCheckBox _chkInspectorDoh;
        private Label _lblInspectorHint;
        private ModernButton _btnRunLookup;
        private ModernButton _btnCopyInspector;
        private RoundedPanel _pnlInspectorSummary;
        private Label _lblInspectorBadge;
        private Label _lblInspectorSummaryTitle;
        private Label _lblInspectorSummaryDetail;
        private BufferedListView _listInspector;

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
            _lastInspectorRows = new List<DnsInspectionRow>();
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
            DarkTheme.ApplyControlDarkChrome(_listInspector);
            DarkTheme.ApplyControlDarkChrome(_txtSearch);
            DarkTheme.ApplyControlDarkChrome(_txtInspectorDomain);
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
                if (_inspectorCts != null)
                {
                    _inspectorCts.Dispose();
                    _inspectorCts = null;
                }
                if (_contextCts != null)
                {
                    _contextCts.Dispose();
                    _contextCts = null;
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
                else if (_activeView == "Inspector")
                {
                    if (!_isInspecting)
                    {
                        OnRunLookupClick(this, EventArgs.Empty);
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
            if (keyData == (Keys.Control | Keys.D3) || keyData == (Keys.Control | Keys.NumPad3))
            {
                SwitchActiveView("Inspector");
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
                if (_isInspecting)
                {
                    CancelInspection();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void InitializeUi()
        {
            Text = "VernierDNS: DNS Control Plane, Benchmark, Leak Test and Inspector";
            Icon = _appIcon;
            ClientSize = new Size(1220, 772);
            MinimumSize = new Size(1040, 660);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            BackColor = DarkTheme.BgRoot;
            ForeColor = DarkTheme.TextPrimary;
            Font = _fontBase;

            // 1. Hero Instrument Panel
            _pnlHero = new RoundedPanel();
            _pnlHero.Location = new Point(16, 10);
            _pnlHero.Size = new Size(1188, 174);
            _pnlHero.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlHero.TabIndex = 0;
            Controls.Add(_pnlHero);

            _lblAdapter = MakeLabel("Network adapter", _fontSmallBold, 18, 8);
            _pnlHero.Controls.Add(_lblAdapter);

            _cmbAdapter = new ThemedComboBox();
            _cmbAdapter.Location = new Point(18, 26);
            _cmbAdapter.Size = new Size(310, 28);
            _cmbAdapter.TabIndex = 0;
            _cmbAdapter.AccessibleName = "Network adapter";
            _cmbAdapter.AccessibleDescription = "Selects the Windows network interface to monitor and configure.";
            _cmbAdapter.SelectedIndexChanged += OnAdapterChanged;
            _pnlHero.Controls.Add(_cmbAdapter);

            _btnRefreshAdapters = new ModernButton();
            _btnRefreshAdapters.Text = "Refresh";
            _btnRefreshAdapters.Location = new Point(336, 26);
            _btnRefreshAdapters.Size = new Size(72, 28);
            _btnRefreshAdapters.Font = _fontSmallBold;
            _btnRefreshAdapters.TabIndex = 1;
            _btnRefreshAdapters.AccessibleName = "Refresh network adapters";
            _btnRefreshAdapters.AccessibleDescription = "Re-reads active network adapters, network context, and current DNS settings.";
            _btnRefreshAdapters.Click += delegate { LoadAdaptersAndState(); RefreshListViewColors(); };
            _pnlHero.Controls.Add(_btnRefreshAdapters);

            _lblAdminBadge = MakeLabel("Admin: Elevated", _fontSmallBold, 416, 31);
            _lblAdminBadge.AutoSize = false;
            _lblAdminBadge.Size = new Size(126, 20);
            _lblAdminBadge.Visible = _isAdmin;
            _lblAdminBadge.AccessibleName = "Privilege status";
            _pnlHero.Controls.Add(_lblAdminBadge);

            _btnElevate = new ModernButton();
            _btnElevate.Text = "Elevate as Admin";
            _btnElevate.Location = new Point(416, 26);
            _btnElevate.Size = new Size(128, 28);
            _btnElevate.Font = _fontSmallBold;
            _btnElevate.TabIndex = 2;
            _btnElevate.Visible = !_isAdmin;
            _btnElevate.AccessibleName = "Elevate as Administrator";
            _btnElevate.AccessibleDescription = "Relaunches VernierDNS with Administrator privileges to allow changing system DNS.";
            _btnElevate.Click += OnElevateClick;
            _pnlHero.Controls.Add(_btnElevate);

            _btnThemeToggle = new ModernButton();
            _btnThemeToggle.Text = "Switch to Light";
            _btnThemeToggle.Location = new Point(552, 26);
            _btnThemeToggle.Size = new Size(112, 28);
            _btnThemeToggle.Font = _fontSmallBold;
            _btnThemeToggle.TabIndex = 3;
            _btnThemeToggle.AccessibleName = "Switch Theme";
            _btnThemeToggle.AccessibleDescription = "Toggles between Dark and Light color themes (Ctrl+T).";
            _btnThemeToggle.Click += delegate { ToggleTheme(); };
            _pnlHero.Controls.Add(_btnThemeToggle);

            _lblContextBadge = MakePillBadge("Detecting network...", 18, 60);
            _lblContextBadge.AccessibleName = "Active Network Context";
            _pnlHero.Controls.Add(_lblContextBadge);

            _lblPolicyBadge = MakePillBadge("Policy: Fastest in Pool", 260, 60);
            _lblPolicyBadge.AccessibleName = "Active Switch Policy";
            _pnlHero.Controls.Add(_lblPolicyBadge);

            _lblActiveTitle = MakeLabel("Active DNS resolver", _fontSmallBold, 18, 88);
            _pnlHero.Controls.Add(_lblActiveTitle);

            _picActiveProvider = new PictureBox();
            _picActiveProvider.Location = new Point(18, 108);
            _picActiveProvider.Size = new Size(32, 32);
            _picActiveProvider.SizeMode = PictureBoxSizeMode.CenterImage;
            _picActiveProvider.BackColor = Color.Transparent;
            _pnlHero.Controls.Add(_picActiveProvider);

            _lblActiveProvider = MakeLabel("Detecting...", _fontTitle, 58, 105);
            _lblActiveProvider.AutoSize = false;
            _lblActiveProvider.Size = new Size(780, 30);
            _lblActiveProvider.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlHero.Controls.Add(_lblActiveProvider);

            _lblActiveIps = MakeLabel("-", _fontMono, 58, 136);
            _lblActiveIps.AutoSize = false;
            _lblActiveIps.Size = new Size(1110, 18);
            _lblActiveIps.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlHero.Controls.Add(_lblActiveIps);

            _lblActiveMeta = MakeLabel("DoH: Pending | IPv6 DNS: Off | Last scan: Never", _fontSmall, 58, 154);
            _lblActiveMeta.AutoSize = false;
            _lblActiveMeta.Size = new Size(1110, 18);
            _lblActiveMeta.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlHero.Controls.Add(_lblActiveMeta);

            _btnScanAndSwitch = new ModernButton();
            _btnScanAndSwitch.Text = "Scan & Switch Best";
            _btnScanAndSwitch.Location = new Point(874, 16);
            _btnScanAndSwitch.Size = new Size(296, 44);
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
            _btnScanOnly.Location = new Point(874, 68);
            _btnScanOnly.Size = new Size(144, 34);
            _btnScanOnly.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnScanOnly.TabIndex = 5;
            _btnScanOnly.AccessibleName = "Scan Only";
            _btnScanOnly.AccessibleDescription = "Benchmarks all DNS servers in the selected pool without changing system DNS (F5).";
            _btnScanOnly.Click += OnScanOnlyClick;
            _pnlHero.Controls.Add(_btnScanOnly);

            _btnRestoreDhcp = new ModernButton();
            _btnRestoreDhcp.Text = "Restore DHCP";
            _btnRestoreDhcp.Location = new Point(1026, 68);
            _btnRestoreDhcp.Size = new Size(144, 34);
            _btnRestoreDhcp.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnRestoreDhcp.TabIndex = 6;
            _btnRestoreDhcp.AccessibleName = "Restore DHCP";
            _btnRestoreDhcp.AccessibleDescription = "Restores automatic router or ISP DNS assignment via DHCP on the selected adapter.";
            _btnRestoreDhcp.Click += OnRestoreDhcpClick;
            _pnlHero.Controls.Add(_btnRestoreDhcp);

            // 2. View Navigation Tabs + Quick Search
            _pnlTabs = new Panel();
            _pnlTabs.Location = new Point(16, 190);
            _pnlTabs.Size = new Size(1188, 34);
            _pnlTabs.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlTabs.TabIndex = 1;
            Controls.Add(_pnlTabs);

            _btnTabBenchmark = new ModernButton();
            _btnTabBenchmark.Text = "DNS Benchmark";
            _btnTabBenchmark.Location = new Point(0, 2);
            _btnTabBenchmark.Size = new Size(148, 32);
            _btnTabBenchmark.TabIndex = 0;
            _btnTabBenchmark.AccessibleName = "DNS Benchmark view";
            _btnTabBenchmark.AccessibleDescription = "Switches to the DNS server benchmark table (Ctrl+1).";
            _btnTabBenchmark.Click += delegate { SwitchActiveView("Benchmark"); };
            _pnlTabs.Controls.Add(_btnTabBenchmark);

            _btnTabLeakTest = new ModernButton();
            _btnTabLeakTest.Text = "DNS Leak Test";
            _btnTabLeakTest.Location = new Point(156, 2);
            _btnTabLeakTest.Size = new Size(148, 32);
            _btnTabLeakTest.TabIndex = 1;
            _btnTabLeakTest.AccessibleName = "DNS Leak Test view";
            _btnTabLeakTest.AccessibleDescription = "Switches to the DNS leak test view (Ctrl+2).";
            _btnTabLeakTest.Click += delegate { SwitchActiveView("LeakTest"); };
            _pnlTabs.Controls.Add(_btnTabLeakTest);

            _btnTabInspector = new ModernButton();
            _btnTabInspector.Text = "DNS Inspector";
            _btnTabInspector.Location = new Point(312, 2);
            _btnTabInspector.Size = new Size(148, 32);
            _btnTabInspector.TabIndex = 2;
            _btnTabInspector.AccessibleName = "DNS Inspector view";
            _btnTabInspector.AccessibleDescription = "Switches to the multi-resolver DNS record inspector (Ctrl+3).";
            _btnTabInspector.Click += delegate { SwitchActiveView("Inspector"); };
            _pnlTabs.Controls.Add(_btnTabInspector);

            _lblSearch = MakeLabel("Filter:", _fontSmallBold, 858, 9);
            _lblSearch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _pnlTabs.Controls.Add(_lblSearch);

            _txtSearch = new TextBox();
            _txtSearch.Location = new Point(904, 6);
            _txtSearch.Size = new Size(216, 24);
            _txtSearch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _txtSearch.TabIndex = 3;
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
            _btnClearSearch.TabIndex = 4;
            _btnClearSearch.Enabled = false;
            _btnClearSearch.AccessibleName = "Clear search filter";
            _btnClearSearch.Click += delegate { _txtSearch.Text = ""; _txtSearch.Focus(); };
            _pnlTabs.Controls.Add(_btnClearSearch);

            // 3. Control Strip (Benchmark View, 2 clean rows)
            _pnlControls = new RoundedPanel();
            _pnlControls.Location = new Point(16, 230);
            _pnlControls.Size = new Size(1188, 80);
            _pnlControls.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlControls.TabIndex = 2;
            Controls.Add(_pnlControls);

            _lblSwitchMode = MakeLabel("Mode:", _fontBase, 14, 14);
            _pnlControls.Controls.Add(_lblSwitchMode);

            _cmbSwitchMode = new ThemedComboBox();
            _cmbSwitchMode.Location = new Point(64, 9);
            _cmbSwitchMode.Size = new Size(144, 28);
            _cmbSwitchMode.TabIndex = 0;
            _cmbSwitchMode.AccessibleName = "Switch Policy Mode";
            _cmbSwitchMode.AccessibleDescription = "Selects whether VernierDNS switches to fastest in pool, uses the ordered failover chain, or monitors only.";
            _cmbSwitchMode.Items.AddRange(new object[]
            {
                "Fastest in Pool",
                "Failover Chain",
                "Monitor Only"
            });
            _cmbSwitchMode.SelectedIndexChanged += OnControlSettingChanged;
            _pnlControls.Controls.Add(_cmbSwitchMode);

            _lblCat = MakeLabel("Pool:", _fontBase, 220, 14);
            _pnlControls.Controls.Add(_lblCat);

            _cmbCategory = new ThemedComboBox();
            _cmbCategory.Location = new Point(262, 9);
            _cmbCategory.Size = new Size(152, 28);
            _cmbCategory.TabIndex = 1;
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
            _chkAutoSwitch.Location = new Point(428, 11);
            _chkAutoSwitch.Size = new Size(110, 24);
            _chkAutoSwitch.TabIndex = 2;
            _chkAutoSwitch.AccessibleName = "Auto-Switch";
            _chkAutoSwitch.AccessibleDescription = "Enables scheduled DNS benchmarks and automatic switching according to active policy.";
            _chkAutoSwitch.CheckedChanged += OnControlSettingChanged;
            _pnlControls.Controls.Add(_chkAutoSwitch);

            _lblEvery = MakeLabel("Every:", _fontBase, 550, 14);
            _pnlControls.Controls.Add(_lblEvery);

            _cmbInterval = new ThemedComboBox();
            _cmbInterval.Location = new Point(598, 9);
            _cmbInterval.Size = new Size(88, 28);
            _cmbInterval.TabIndex = 3;
            _cmbInterval.AccessibleName = "Scan Interval";
            _cmbInterval.AccessibleDescription = "Time between scheduled background DNS benchmarks.";
            _cmbInterval.Items.AddRange(new object[] { "15 min", "30 min", "60 min", "2 hours", "6 hours" });
            _cmbInterval.SelectedIndexChanged += OnControlSettingChanged;
            _pnlControls.Controls.Add(_cmbInterval);

            _btnSettings = new ModernButton();
            _btnSettings.Text = "Settings & Profiles";
            _btnSettings.Location = new Point(1004, 9);
            _btnSettings.Size = new Size(170, 30);
            _btnSettings.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnSettings.Font = _fontSmallBold;
            _btnSettings.TabIndex = 8;
            _btnSettings.AccessibleName = "Settings and Profiles";
            _btnSettings.AccessibleDescription = "Opens policy, network profiles, benchmark probes, and custom DNS settings.";
            _btnSettings.Click += OnOpenSettingsClick;
            _pnlControls.Controls.Add(_btnSettings);

            _lblThresh = MakeLabel("Min Gain:", _fontBase, 14, 49);
            _pnlControls.Controls.Add(_lblThresh);

            _cmbThreshold = new ThemedComboBox();
            _cmbThreshold.Location = new Point(84, 44);
            _cmbThreshold.Size = new Size(78, 28);
            _cmbThreshold.TabIndex = 4;
            _cmbThreshold.AccessibleName = "Minimum Gain Threshold";
            _cmbThreshold.AccessibleDescription = "Minimum score improvement required before auto-switching DNS in Fastest in Pool mode.";
            _cmbThreshold.Items.AddRange(new object[] { "0 ms", "3 ms", "5 ms", "10 ms", "15 ms" });
            _cmbThreshold.SelectedIndexChanged += OnControlSettingChanged;
            _pnlControls.Controls.Add(_cmbThreshold);

            _chkDoh = new ThemedCheckBox();
            _chkDoh.Text = "Win11 DoH";
            _chkDoh.Location = new Point(174, 46);
            _chkDoh.Size = new Size(124, 24);
            _chkDoh.TabIndex = 5;
            _chkDoh.AccessibleName = "Windows 11 DoH";
            _chkDoh.AccessibleDescription = "Registers Windows 11 DNS-over-HTTPS auto-upgrade when switching providers.";
            _chkDoh.CheckedChanged += OnControlSettingChanged;
            _pnlControls.Controls.Add(_chkDoh);

            _chkIpv6 = new ThemedCheckBox();
            _chkIpv6.Text = "IPv6 DNS";
            _chkIpv6.Location = new Point(308, 46);
            _chkIpv6.Size = new Size(102, 24);
            _chkIpv6.TabIndex = 6;
            _chkIpv6.AccessibleName = "Configure IPv6 DNS";
            _chkIpv6.AccessibleDescription = "Applies provider IPv6 DNS addresses alongside IPv4 when switching.";
            _chkIpv6.CheckedChanged += OnControlSettingChanged;
            _pnlControls.Controls.Add(_chkIpv6);

            _lblPolicyHint = MakeLabel("", _fontSmall, 424, 49);
            _lblPolicyHint.AutoSize = false;
            _lblPolicyHint.Size = new Size(748, 20);
            _lblPolicyHint.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlControls.Controls.Add(_lblPolicyHint);

            // 4. Inline Error / Elevation Banner
            _pnlErrorBanner = new RoundedPanel();
            _pnlErrorBanner.Location = new Point(16, 332);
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
            _pnlEmptyBanner.Location = new Point(16, 332);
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
            _pnlZeroMatchOverlay.Location = new Point(16, 386);
            _pnlZeroMatchOverlay.Size = new Size(1188, 320);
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
            _listResults.Location = new Point(16, 386);
            _listResults.Size = new Size(1188, 320);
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

            _listResults.Columns.Add("#", 38, HorizontalAlignment.Center);
            _listResults.Columns.Add("Provider", 200, HorizontalAlignment.Left);
            _listResults.Columns.Add("DNS Servers (IPv4)", 190, HorizontalAlignment.Left);
            _listResults.Columns.Add("Capabilities", 150, HorizontalAlignment.Left);
            _listResults.Columns.Add("UDP Median", 154, HorizontalAlignment.Left);
            _listResults.Columns.Add("DoH RTT", 74, HorizontalAlignment.Right);
            _listResults.Columns.Add("Jitter", 66, HorizontalAlignment.Right);
            _listResults.Columns.Add("Loss", 52, HorizontalAlignment.Right);
            _listResults.Columns.Add("DNSSEC", 72, HorizontalAlignment.Center);
            _listResults.Columns.Add("Score", 58, HorizontalAlignment.Right);
            _listResults.Columns.Add("Status", 86, HorizontalAlignment.Center);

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
            _miSwitchRow = new ToolStripMenuItem("Switch to this DNS");
            _miPinFailover = new ToolStripMenuItem("Pin to Failover Chain (#1)");
            _miDisableProvider = new ToolStripMenuItem("Disable/Exclude Provider");
            _miInspectWithResolver = new ToolStripMenuItem("Inspect Domain with this Resolver");
            _miCopyIps = new ToolStripMenuItem("Copy IPv4 Addresses");
            _miBenchmarkSingle = new ToolStripMenuItem("Re-benchmark this server");

            _miSwitchRow.Click += OnContextSwitchClick;
            _miPinFailover.Click += OnContextPinFailoverClick;
            _miDisableProvider.Click += OnContextDisableProviderClick;
            _miInspectWithResolver.Click += OnContextInspectWithResolverClick;
            _miCopyIps.Click += OnContextCopyClick;
            _miBenchmarkSingle.Click += OnContextBenchmarkSingleClick;
            _rowMenu.Opening += OnRowMenuOpening;

            _rowMenu.Items.Add(_miSwitchRow);
            _rowMenu.Items.Add(_miPinFailover);
            _rowMenu.Items.Add(_miDisableProvider);
            _rowMenu.Items.Add(_miInspectWithResolver);
            _rowMenu.Items.Add(new ToolStripSeparator());
            _rowMenu.Items.Add(_miCopyIps);
            _rowMenu.Items.Add(_miBenchmarkSingle);
            _listResults.ContextMenuStrip = _rowMenu;
            Controls.Add(_listResults);

            // 8. DNS Leak Test View
            _pnlLeakSummary = new RoundedPanel();
            _pnlLeakSummary.Location = new Point(16, 230);
            _pnlLeakSummary.Size = new Size(1188, 128);
            _pnlLeakSummary.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlLeakSummary.TabIndex = 2;
            _pnlLeakSummary.Visible = false;
            Controls.Add(_pnlLeakSummary);

            _lblLeakBadge = MakeLabel("READY", _fontSmallBold, 18, 14);
            _lblLeakBadge.AutoSize = false;
            _lblLeakBadge.Size = new Size(106, 22);
            _lblLeakBadge.TextAlign = ContentAlignment.MiddleCenter;
            _pnlLeakSummary.Controls.Add(_lblLeakBadge);

            _lblLeakTitle = MakeLabel("DNS Leak Test", _fontSubTitle, 134, 10);
            _lblLeakTitle.AutoSize = false;
            _lblLeakTitle.Size = new Size(730, 28);
            _lblLeakTitle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlLeakSummary.Controls.Add(_lblLeakTitle);

            _lblLeakDetail = MakeLabel("Checks which external DNS resolvers observe your Windows queries and compares their ASN against your ISP.", _fontBase, 18, 42);
            _lblLeakDetail.AutoSize = false;
            _lblLeakDetail.Size = new Size(850, 22);
            _lblLeakDetail.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlLeakSummary.Controls.Add(_lblLeakDetail);

            _lblLeakRecommendation = MakeLabel("Click Run DNS Leak Test to verify your current DNS and VPN/DoH routing.", _fontSmall, 18, 66);
            _lblLeakRecommendation.AutoSize = false;
            _lblLeakRecommendation.Size = new Size(850, 20);
            _lblLeakRecommendation.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlLeakSummary.Controls.Add(_lblLeakRecommendation);

            _lblLeakMeta = MakeLabel("Public IP: Not checked | Active Windows DNS: Detecting...", _fontMono, 18, 92);
            _lblLeakMeta.AutoSize = false;
            _lblLeakMeta.Size = new Size(850, 20);
            _lblLeakMeta.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlLeakSummary.Controls.Add(_lblLeakMeta);

            _btnRunLeakTest = new ModernButton();
            _btnRunLeakTest.Text = "Run DNS Leak Test";
            _btnRunLeakTest.Location = new Point(888, 12);
            _btnRunLeakTest.Size = new Size(282, 38);
            _btnRunLeakTest.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnRunLeakTest.Font = _fontActionPrimary;
            _btnRunLeakTest.IsAccentButton = true;
            _btnRunLeakTest.TabIndex = 0;
            _btnRunLeakTest.AccessibleName = "Run DNS Leak Test";
            _btnRunLeakTest.AccessibleDescription = "Probes the Windows DNS resolver stack and inspects observed egress resolvers.";
            _btnRunLeakTest.Click += OnRunLeakTestClick;
            _pnlLeakSummary.Controls.Add(_btnRunLeakTest);

            _btnEnableIpv6AndReapply = new ModernButton();
            _btnEnableIpv6AndReapply.Text = "Enable IPv6 DNS & Re-Apply";
            _btnEnableIpv6AndReapply.Location = new Point(888, 56);
            _btnEnableIpv6AndReapply.Size = new Size(282, 30);
            _btnEnableIpv6AndReapply.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnEnableIpv6AndReapply.Font = _fontSmallBold;
            _btnEnableIpv6AndReapply.TabIndex = 1;
            _btnEnableIpv6AndReapply.Visible = false;
            _btnEnableIpv6AndReapply.AccessibleName = "Enable IPv6 DNS and Re-Apply";
            _btnEnableIpv6AndReapply.AccessibleDescription = "Enables IPv6 DNS configuration and re-applies the active DNS provider to stop IPv6 DNS leaks.";
            _btnEnableIpv6AndReapply.Click += OnEnableIpv6AndReapplyClick;
            _pnlLeakSummary.Controls.Add(_btnEnableIpv6AndReapply);

            _btnCopyLeakReport = new ModernButton();
            _btnCopyLeakReport.Text = "Copy Leak Report";
            _btnCopyLeakReport.Location = new Point(888, 58);
            _btnCopyLeakReport.Size = new Size(282, 34);
            _btnCopyLeakReport.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnCopyLeakReport.Font = _fontSmallBold;
            _btnCopyLeakReport.TabIndex = 2;
            _btnCopyLeakReport.Enabled = false;
            _btnCopyLeakReport.AccessibleName = "Copy Leak Report";
            _btnCopyLeakReport.AccessibleDescription = "Copies the DNS leak test summary and resolver list to the clipboard.";
            _btnCopyLeakReport.Click += OnCopyLeakReportClick;
            _pnlLeakSummary.Controls.Add(_btnCopyLeakReport);

            _pnlLeakEmptyBanner = new RoundedPanel();
            _pnlLeakEmptyBanner.Location = new Point(16, 388);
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
            _listLeakResolvers.Location = new Point(16, 440);
            _listLeakResolvers.Size = new Size(1188, 266);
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

            // 9. DNS Inspector View (Tab 3)
            _pnlInspectorBar = new RoundedPanel();
            _pnlInspectorBar.Location = new Point(16, 244);
            _pnlInspectorBar.Size = new Size(1188, 80);
            _pnlInspectorBar.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlInspectorBar.TabIndex = 2;
            _pnlInspectorBar.Visible = false;
            Controls.Add(_pnlInspectorBar);

            _lblInspectorDomain = MakeLabel("Domain:", _fontBase, 14, 14);
            _pnlInspectorBar.Controls.Add(_lblInspectorDomain);

            _txtInspectorDomain = new TextBox();
            _txtInspectorDomain.Location = new Point(74, 11);
            _txtInspectorDomain.Size = new Size(226, 24);
            _txtInspectorDomain.Font = _fontMono;
            _txtInspectorDomain.Text = "cloudflare.com";
            _txtInspectorDomain.TabIndex = 0;
            _txtInspectorDomain.AccessibleName = "Domain to inspect";
            _txtInspectorDomain.AccessibleDescription = "Enter a domain name to query across resolvers (press Enter or F5 to run lookup).";
            _txtInspectorDomain.KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.Enter)
                {
                    ke.Handled = true;
                    ke.SuppressKeyPress = true;
                    if (!_isInspecting)
                    {
                        OnRunLookupClick(this, EventArgs.Empty);
                    }
                }
            };
            _pnlInspectorBar.Controls.Add(_txtInspectorDomain);

            _lblInspectorType = MakeLabel("Type:", _fontBase, 312, 14);
            _pnlInspectorBar.Controls.Add(_lblInspectorType);

            _cmbInspectorQType = new ThemedComboBox();
            _cmbInspectorQType.Location = new Point(356, 9);
            _cmbInspectorQType.Size = new Size(84, 28);
            _cmbInspectorQType.TabIndex = 1;
            _cmbInspectorQType.AccessibleName = "DNS Record Type";
            _cmbInspectorQType.AccessibleDescription = "Selects the DNS record type to query.";
            _cmbInspectorQType.Items.AddRange(new object[] { "A", "AAAA", "TXT", "MX", "CNAME", "NS" });
            _cmbInspectorQType.SelectedIndex = 0;
            _pnlInspectorBar.Controls.Add(_cmbInspectorQType);

            _lblInspectorScope = MakeLabel("Scope:", _fontBase, 452, 14);
            _pnlInspectorBar.Controls.Add(_lblInspectorScope);

            _cmbInspectorScope = new ThemedComboBox();
            _cmbInspectorScope.Location = new Point(502, 9);
            _cmbInspectorScope.Size = new Size(190, 28);
            _cmbInspectorScope.TabIndex = 2;
            _cmbInspectorScope.AccessibleName = "Inspector Resolver Scope";
            _cmbInspectorScope.AccessibleDescription = "Selects which resolvers to query in the DNS Inspector.";
            _cmbInspectorScope.Items.AddRange(new object[] { "Active + Top 6", "All Enabled", "Failover Chain" });
            _cmbInspectorScope.SelectedIndex = 0;
            _pnlInspectorBar.Controls.Add(_cmbInspectorScope);

            _btnRunLookup = new ModernButton();
            _btnRunLookup.Text = "Run Lookup";
            _btnRunLookup.Location = new Point(910, 9);
            _btnRunLookup.Size = new Size(142, 32);
            _btnRunLookup.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnRunLookup.Font = _fontBold;
            _btnRunLookup.IsAccentButton = true;
            _btnRunLookup.TabIndex = 4;
            _btnRunLookup.AccessibleName = "Run Lookup";
            _btnRunLookup.AccessibleDescription = "Queries the selected DNS resolvers and compares answers for consensus or divergence (F5).";
            _btnRunLookup.Click += OnRunLookupClick;
            _pnlInspectorBar.Controls.Add(_btnRunLookup);

            _btnCopyInspector = new ModernButton();
            _btnCopyInspector.Text = "Copy Results";
            _btnCopyInspector.Location = new Point(1060, 9);
            _btnCopyInspector.Size = new Size(114, 32);
            _btnCopyInspector.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnCopyInspector.Font = _fontSmallBold;
            _btnCopyInspector.TabIndex = 5;
            _btnCopyInspector.Enabled = false;
            _btnCopyInspector.AccessibleName = "Copy Inspector Results";
            _btnCopyInspector.AccessibleDescription = "Copies the DNS Inspector consensus and per-resolver answers to the clipboard.";
            _btnCopyInspector.Click += OnCopyInspectorResultsClick;
            _pnlInspectorBar.Controls.Add(_btnCopyInspector);

            _chkInspectorDoh = new ThemedCheckBox();
            _chkInspectorDoh.Text = "Use DoH when available";
            _chkInspectorDoh.Location = new Point(14, 46);
            _chkInspectorDoh.Size = new Size(206, 24);
            _chkInspectorDoh.TabIndex = 3;
            _chkInspectorDoh.Checked = _settings.EnableDoh;
            _chkInspectorDoh.AccessibleName = "Use DoH when available";
            _chkInspectorDoh.AccessibleDescription = "Queries resolvers via RFC 8484 DNS-over-HTTPS when the provider supports DoH, otherwise UDP port 53.";
            _pnlInspectorBar.Controls.Add(_chkInspectorDoh);

            _lblInspectorHint = MakeLabel("Compares live DNS answers across resolvers to spot censorship, split-horizon DNS, or resolver failures.", _fontSmall, 228, 49);
            _lblInspectorHint.AutoSize = false;
            _lblInspectorHint.Size = new Size(944, 20);
            _lblInspectorHint.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlInspectorBar.Controls.Add(_lblInspectorHint);

            _pnlInspectorSummary = new RoundedPanel();
            _pnlInspectorSummary.Location = new Point(16, 332);
            _pnlInspectorSummary.Size = new Size(1188, 68);
            _pnlInspectorSummary.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlInspectorSummary.TabIndex = 3;
            _pnlInspectorSummary.Visible = false;
            Controls.Add(_pnlInspectorSummary);

            _lblInspectorBadge = MakeLabel("READY", _fontSmallBold, 16, 12);
            _lblInspectorBadge.AutoSize = false;
            _lblInspectorBadge.Size = new Size(106, 22);
            _lblInspectorBadge.TextAlign = ContentAlignment.MiddleCenter;
            _pnlInspectorSummary.Controls.Add(_lblInspectorBadge);

            _lblInspectorSummaryTitle = MakeLabel("DNS Inspector Ready", _fontSubTitle, 132, 10);
            _lblInspectorSummaryTitle.AutoSize = false;
            _lblInspectorSummaryTitle.Size = new Size(1040, 26);
            _lblInspectorSummaryTitle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlInspectorSummary.Controls.Add(_lblInspectorSummaryTitle);

            _lblInspectorSummaryDetail = MakeLabel("Enter a domain and click Run Lookup (F5) to compare answers across resolvers.", _fontBase, 16, 40);
            _lblInspectorSummaryDetail.AutoSize = false;
            _lblInspectorSummaryDetail.Size = new Size(1156, 20);
            _lblInspectorSummaryDetail.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlInspectorSummary.Controls.Add(_lblInspectorSummaryDetail);

            _listInspector = new BufferedListView();
            _listInspector.Location = new Point(16, 408);
            _listInspector.Size = new Size(1188, 300);
            _listInspector.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _listInspector.TabIndex = 4;
            _listInspector.View = View.Details;
            _listInspector.FullRowSelect = true;
            _listInspector.GridLines = false;
            _listInspector.MultiSelect = false;
            _listInspector.HideSelection = false;
            _listInspector.HotTracking = false;
            _listInspector.HoverSelection = false;
            _listInspector.BorderStyle = BorderStyle.FixedSingle;
            _listInspector.OwnerDraw = true;
            _listInspector.SmallImageList = _rowHeightSpacer;
            _listInspector.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _listInspector.Visible = false;
            _listInspector.AccessibleName = "DNS Inspector results";
            _listInspector.AccessibleDescription = "Per-resolver DNS lookup results and consensus comparison.";

            _listInspector.Columns.Add("Resolver", 180, HorizontalAlignment.Left);
            _listInspector.Columns.Add("Endpoint / Transport", 230, HorizontalAlignment.Left);
            _listInspector.Columns.Add("Latency", 84, HorizontalAlignment.Right);
            _listInspector.Columns.Add("RCode", 92, HorizontalAlignment.Center);
            _listInspector.Columns.Add("Min TTL", 74, HorizontalAlignment.Right);
            _listInspector.Columns.Add("Answers", 410, HorizontalAlignment.Left);
            _listInspector.Columns.Add("Divergence", 98, HorizontalAlignment.Center);

            _listInspector.DrawColumnHeader += OnDrawColumnHeader;
            _listInspector.DrawItem += OnDrawItem;
            _listInspector.DrawSubItem += OnDrawInspectorSubItem;
            _listInspector.SizeChanged += delegate { AdjustInspectorColumns(); };
            Controls.Add(_listInspector);

            // 10. Footer
            _pnlFooter = new RoundedPanel();
            _pnlFooter.Location = new Point(16, 714);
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

            Resize += delegate
            {
                LayoutHeroBadges();
                UpdateMiddleLayout();
                AdjustListColumns();
                AdjustLeakColumns();
                AdjustInspectorColumns();
            };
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

        private Label MakePillBadge(string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = _fontSmallBold;
            lbl.UseMnemonic = false;
            lbl.AutoSize = false;
            lbl.Location = new Point(x, y);
            lbl.Size = new Size(180, 22);
            lbl.Tag = "normal";
            lbl.Paint += OnPaintPillBadge;
            return lbl;
        }

        private void OnPaintPillBadge(object sender, PaintEventArgs e)
        {
            Label lbl = sender as Label;
            if (lbl == null)
            {
                return;
            }
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = lbl.Parent != null ? lbl.Parent.BackColor : DarkTheme.BgCard;
            g.Clear(parentBg);

            string style = lbl.Tag as string;
            Color fill = DarkTheme.BgCardAlt;
            Color border = DarkTheme.Border;
            Color fg = DarkTheme.TextPrimary;

            if (style == "paused")
            {
                fill = DarkTheme.BgErrorBanner;
                border = DarkTheme.Danger;
                fg = DarkTheme.DangerTextOnBanner;
            }
            else if (style == "rule")
            {
                fill = DarkTheme.BgActiveRow;
                border = DarkTheme.Success;
                fg = DarkTheme.Success;
            }
            else if (style == "policy")
            {
                fill = DarkTheme.BgCardAlt;
                border = DarkTheme.Border;
                fg = DarkTheme.AccentTextOnSurface;
            }

            Rectangle rect = new Rectangle(0, 0, Math.Max(4, lbl.Width - 1), Math.Max(4, lbl.Height - 1));
            using (GraphicsPath path = DarkTheme.CreateRoundedRect(rect, 5))
            using (SolidBrush bg = new SolidBrush(fill))
            using (Pen pen = new Pen(border, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            Rectangle textRect = new Rectangle(8, 0, Math.Max(4, lbl.Width - 16), lbl.Height);
            TextRenderer.DrawText(g, lbl.Text ?? "", lbl.Font, textRect, fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void LayoutHeroBadges()
        {
            if (_pnlHero == null || _lblContextBadge == null || _lblPolicyBadge == null)
            {
                return;
            }

            int maxRight = Math.Max(360, _pnlHero.Width - 332);
            int maxAvail = maxRight - 18;
            if (maxAvail < 200)
            {
                return;
            }

            Size ctxSz = TextRenderer.MeasureText(_lblContextBadge.Text ?? "", _lblContextBadge.Font,
                new Size(int.MaxValue, 22), TextFormatFlags.NoPrefix);
            Size polSz = TextRenderer.MeasureText(_lblPolicyBadge.Text ?? "", _lblPolicyBadge.Font,
                new Size(int.MaxValue, 22), TextFormatFlags.NoPrefix);

            int polW = Math.Min(Math.Max(130, polSz.Width + 18), (int)(maxAvail * 0.45));
            int ctxMaxW = Math.Max(140, maxAvail - polW - 8);
            int ctxW = Math.Min(Math.Max(130, ctxSz.Width + 18), ctxMaxW);

            _lblContextBadge.Location = new Point(18, 60);
            _lblContextBadge.Size = new Size(ctxW, 22);
            _lblPolicyBadge.Location = new Point(_lblContextBadge.Right + 8, 60);
            _lblPolicyBadge.Size = new Size(polW, 22);

            _lblContextBadge.Invalidate();
            _lblPolicyBadge.Invalidate();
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
            else if (_activeView == "Inspector")
            {
                AdjustInspectorColumns();
            }
            else
            {
                AdjustListColumns();
            }
        }

        private void ApplyTabStyles()
        {
            bool isBench = _activeView == "Benchmark";
            bool isLeak = _activeView == "LeakTest";
            bool isInspector = _activeView == "Inspector";

            StyleTabButton(_btnTabBenchmark, isBench);
            StyleTabButton(_btnTabLeakTest, isLeak);
            StyleTabButton(_btnTabInspector, isInspector);

            _lblSearch.Visible = isBench;
            _txtSearch.Visible = isBench;
            _btnClearSearch.Visible = isBench;
        }

        private void StyleTabButton(ModernButton btn, bool active)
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
                StyleSecondaryButton(btn);
            }
        }

        private void AdjustListColumns()
        {
            if (_listResults == null || _listResults.Columns.Count < 11)
            {
                return;
            }
            int avail = _listResults.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 6;
            if (avail < 860)
            {
                return;
            }
            // Fixed: #(38) + UDP Median(154) + DoH RTT(74) + Jitter(66) + Loss(52) + DNSSEC(72) + Score(58) + Status(86) = 600
            int fixedTotal = 38 + 154 + 74 + 66 + 52 + 72 + 58 + 86;
            int flex = avail - fixedTotal;
            int wProvider = Math.Max(150, (int)(flex * 0.39));
            int wIps = Math.Max(130, (int)(flex * 0.34));
            int wCaps = Math.Max(80, flex - wProvider - wIps);

            _listResults.Columns[0].Width = 38;
            _listResults.Columns[1].Width = wProvider;
            _listResults.Columns[2].Width = wIps;
            _listResults.Columns[3].Width = wCaps;
            _listResults.Columns[4].Width = 154;
            _listResults.Columns[5].Width = 74;
            _listResults.Columns[6].Width = 66;
            _listResults.Columns[7].Width = 52;
            _listResults.Columns[8].Width = 72;
            _listResults.Columns[9].Width = 58;
            _listResults.Columns[10].Width = 86;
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

        private void AdjustInspectorColumns()
        {
            if (_listInspector == null || _listInspector.Columns.Count < 7)
            {
                return;
            }
            int avail = _listInspector.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 6;
            if (avail < 780)
            {
                return;
            }
            // Fixed: Latency(84) + RCode(92) + MinTTL(74) + Divergence(98) = 348
            int fixedTotal = 84 + 92 + 74 + 98;
            int flex = avail - fixedTotal;
            int wResolver = Math.Max(150, (int)(flex * 0.24));
            int wEndpoint = Math.Max(170, (int)(flex * 0.30));
            int wAnswers = Math.Max(180, flex - wResolver - wEndpoint);

            _listInspector.Columns[0].Width = wResolver;
            _listInspector.Columns[1].Width = wEndpoint;
            _listInspector.Columns[2].Width = 84;
            _listInspector.Columns[3].Width = 92;
            _listInspector.Columns[4].Width = 74;
            _listInspector.Columns[5].Width = wAnswers;
            _listInspector.Columns[6].Width = 98;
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
            DarkTheme.ApplyControlDarkChrome(_listInspector);
            DarkTheme.ApplyControlDarkChrome(_txtSearch);
            DarkTheme.ApplyControlDarkChrome(_txtInspectorDomain);

            BackColor = DarkTheme.BgRoot;
            ForeColor = DarkTheme.TextPrimary;

            ApplyPanelTheme(_pnlHero, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlControls, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlFooter, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlEmptyBanner, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlZeroMatchOverlay, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlErrorBanner, DarkTheme.BgErrorBanner,
                _errorActionType == "Elevate" ? DarkTheme.Warning : DarkTheme.Danger);
            ApplyPanelTheme(_pnlLeakSummary, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlLeakEmptyBanner, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlInspectorBar, DarkTheme.BgCard, DarkTheme.BorderSubtle);
            ApplyPanelTheme(_pnlInspectorSummary, DarkTheme.BgCard, DarkTheme.BorderSubtle);

            _pnlTabs.BackColor = DarkTheme.BgRoot;
            ApplyTabStyles();

            _lblAdapter.ForeColor = DarkTheme.TextMuted;
            _lblActiveTitle.ForeColor = DarkTheme.TextMuted;
            _lblActiveProvider.ForeColor = DarkTheme.TextPrimary;
            _lblActiveIps.ForeColor = DarkTheme.AccentTextOnSurface;
            _lblActiveMeta.ForeColor = DarkTheme.TextSecondary;
            _lblAdminBadge.ForeColor = DarkTheme.Success;

            _lblContextBadge.Invalidate();
            _lblPolicyBadge.Invalidate();

            _lblSearch.ForeColor = DarkTheme.TextSecondary;
            DarkTheme.StyleTextBox(_txtSearch);
            StyleSecondaryButton(_btnClearSearch);

            _lblSwitchMode.ForeColor = DarkTheme.TextSecondary;
            _lblCat.ForeColor = DarkTheme.TextSecondary;
            _lblEvery.ForeColor = DarkTheme.TextSecondary;
            _lblThresh.ForeColor = DarkTheme.TextSecondary;
            _lblPolicyHint.ForeColor = DarkTheme.TextMuted;
            _chkAutoSwitch.ForeColor = DarkTheme.TextPrimary;
            _chkDoh.ForeColor = DarkTheme.TextPrimary;
            _chkIpv6.ForeColor = DarkTheme.TextPrimary;
            _chkAutoSwitch.Invalidate();
            _chkDoh.Invalidate();
            _chkIpv6.Invalidate();

            _lblErrorText.ForeColor = DarkTheme.DangerTextOnBanner;
            _lblEmptyBannerText.ForeColor = DarkTheme.TextSecondary;
            _lblZeroMatchTitle.ForeColor = DarkTheme.TextPrimary;
            _lblZeroMatchBody.ForeColor = DarkTheme.TextSecondary;
            _lblScanStatus.ForeColor = DarkTheme.TextSecondary;
            _lblCountdown.ForeColor = DarkTheme.TextMuted;

            StyleCombo(_cmbAdapter);
            StyleCombo(_cmbSwitchMode);
            StyleCombo(_cmbCategory);
            StyleCombo(_cmbInterval);
            StyleCombo(_cmbThreshold);
            StyleCombo(_cmbInspectorQType);
            StyleCombo(_cmbInspectorScope);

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
            StyleSecondaryButton(_btnCopyInspector);

            _btnEnableIpv6AndReapply.NormalBackColor = DarkTheme.BgCardAlt;
            _btnEnableIpv6AndReapply.HoverBackColor = DarkTheme.BgHover;
            _btnEnableIpv6AndReapply.BorderColor = DarkTheme.Warning;
            _btnEnableIpv6AndReapply.ForeColor = DarkTheme.Warning;

            _btnElevate.NormalBackColor = DarkTheme.BgCardAlt;
            _btnElevate.HoverBackColor = DarkTheme.BgHover;
            _btnElevate.BorderColor = DarkTheme.Warning;
            _btnElevate.ForeColor = DarkTheme.Warning;

            ApplyErrorActionButtonTheme();

            _btnZeroMatchReset.NormalBackColor = DarkTheme.Accent;
            _btnZeroMatchReset.HoverBackColor = DarkTheme.AccentHover;
            _btnZeroMatchReset.BorderColor = DarkTheme.Accent;
            _btnZeroMatchReset.ForeColor = DarkTheme.AccentText;

            _lblInspectorDomain.ForeColor = DarkTheme.TextSecondary;
            _lblInspectorType.ForeColor = DarkTheme.TextSecondary;
            _lblInspectorScope.ForeColor = DarkTheme.TextSecondary;
            _lblInspectorHint.ForeColor = DarkTheme.TextMuted;
            _chkInspectorDoh.ForeColor = DarkTheme.TextPrimary;
            _chkInspectorDoh.Invalidate();
            DarkTheme.StyleTextBox(_txtInspectorDomain);

            ApplyScanButtonTheme();
            ApplyLeakTestButtonTheme();
            ApplyLeakSummaryColors();
            ApplyInspectorButtonTheme();
            ApplyInspectorSummaryColors();

            _pnlProgressTrack.BackColor = DarkTheme.BgCardAlt;
            _pnlProgressFill.BackColor = DarkTheme.Accent;

            _listResults.BackColor = DarkTheme.BgCard;
            _listResults.ForeColor = DarkTheme.TextPrimary;
            _listResults.Invalidate(true);

            _listLeakResolvers.BackColor = DarkTheme.BgCard;
            _listLeakResolvers.ForeColor = DarkTheme.TextPrimary;
            _listLeakResolvers.Invalidate(true);

            _listInspector.BackColor = DarkTheme.BgCard;
            _listInspector.ForeColor = DarkTheme.TextPrimary;
            _listInspector.Invalidate(true);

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

        private void StyleCombo(ThemedComboBox cb)
        {
            cb.BackColor = DarkTheme.BgCardAlt;
            cb.ForeColor = DarkTheme.TextPrimary;
            cb.Invalidate();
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

        private void ApplyErrorActionButtonTheme()
        {
            if (_errorActionType == "Elevate")
            {
                _btnErrorAction.IsAccentButton = true;
                _btnErrorAction.NormalBackColor = DarkTheme.Accent;
                _btnErrorAction.HoverBackColor = DarkTheme.AccentHover;
                _btnErrorAction.BorderColor = DarkTheme.Accent;
                _btnErrorAction.ForeColor = DarkTheme.AccentText;
            }
            else
            {
                _btnErrorAction.IsAccentButton = false;
                _btnErrorAction.NormalBackColor = DarkTheme.DangerFill;
                _btnErrorAction.HoverBackColor = DarkTheme.DangerHover;
                _btnErrorAction.BorderColor = DarkTheme.Danger;
                _btnErrorAction.ForeColor = Color.White;
            }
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

        private void ApplyInspectorButtonTheme()
        {
            if (_isInspecting)
            {
                _btnRunLookup.IsAccentButton = false;
                _btnRunLookup.NormalBackColor = DarkTheme.DangerFill;
                _btnRunLookup.HoverBackColor = DarkTheme.DangerHover;
                _btnRunLookup.BorderColor = DarkTheme.Danger;
                _btnRunLookup.ForeColor = Color.White;
            }
            else
            {
                _btnRunLookup.IsAccentButton = true;
                _btnRunLookup.NormalBackColor = DarkTheme.Accent;
                _btnRunLookup.HoverBackColor = DarkTheme.AccentHover;
                _btnRunLookup.BorderColor = DarkTheme.Accent;
                _btnRunLookup.ForeColor = DarkTheme.AccentText;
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

        private void ApplyInspectorSummaryColors()
        {
            _lblInspectorSummaryTitle.ForeColor = DarkTheme.TextPrimary;
            _lblInspectorSummaryDetail.ForeColor = DarkTheme.TextSecondary;

            string badgeText = _lblInspectorBadge.Text ?? "READY";
            if (badgeText == "CONSENSUS")
            {
                _lblInspectorBadge.BackColor = DarkTheme.SuccessFill;
                _lblInspectorBadge.ForeColor = Color.White;
            }
            else if (badgeText == "DIVERGENT")
            {
                _lblInspectorBadge.BackColor = DarkTheme.DangerFill;
                _lblInspectorBadge.ForeColor = Color.White;
            }
            else if (badgeText == "PARTIAL")
            {
                _lblInspectorBadge.BackColor = DarkTheme.BgCardAlt;
                _lblInspectorBadge.ForeColor = DarkTheme.Warning;
            }
            else if (badgeText == "ERROR")
            {
                _lblInspectorBadge.BackColor = DarkTheme.BgErrorBanner;
                _lblInspectorBadge.ForeColor = DarkTheme.DangerTextOnBanner;
            }
            else
            {
                _lblInspectorBadge.BackColor = DarkTheme.BgCardAlt;
                _lblInspectorBadge.ForeColor = DarkTheme.TextSecondary;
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
            bool isLeak = _activeView == "LeakTest";
            bool isInspector = _activeView == "Inspector";

            _pnlControls.Visible = isBench;
            _pnlLeakSummary.Visible = isLeak;
            _pnlInspectorBar.Visible = isInspector;
            _pnlInspectorSummary.Visible = isInspector;
            _listInspector.Visible = isInspector;

            if (isBench)
            {
                _pnlLeakEmptyBanner.Visible = false;
                _listLeakResolvers.Visible = false;

                _pnlControls.Location = new Point(16, topY);
                _pnlControls.Size = new Size(width, 80);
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

                int listHeight = Math.Max(60, bottomLimit - topY);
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
            else if (isLeak)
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
                _pnlLeakSummary.Size = new Size(width, 128);
                if (_btnEnableIpv6AndReapply.Visible)
                {
                    _btnEnableIpv6AndReapply.Location = new Point(width - 300, 56);
                    _btnCopyLeakReport.Location = new Point(width - 300, 92);
                    _btnCopyLeakReport.Size = new Size(282, 26);
                }
                else
                {
                    _btnCopyLeakReport.Location = new Point(width - 300, 58);
                    _btnCopyLeakReport.Size = new Size(282, 34);
                }
                topY = _pnlLeakSummary.Bottom + 8;

                bool showLeakEmpty = _lastLeakReport == null && !_isLeakTesting;
                _pnlLeakEmptyBanner.Visible = showLeakEmpty;
                if (showLeakEmpty)
                {
                    _pnlLeakEmptyBanner.Location = new Point(16, topY);
                    _pnlLeakEmptyBanner.Size = new Size(width, 44);
                    topY = _pnlLeakEmptyBanner.Bottom + 8;
                }

                int leakListHeight = Math.Max(60, bottomLimit - topY);
                _listLeakResolvers.Location = new Point(16, topY);
                _listLeakResolvers.Size = new Size(width, leakListHeight);
                _listLeakResolvers.Visible = true;
            }
            else
            {
                _pnlEmptyBanner.Visible = false;
                _pnlZeroMatchOverlay.Visible = false;
                _listResults.Visible = false;
                _pnlLeakEmptyBanner.Visible = false;
                _listLeakResolvers.Visible = false;

                if (_pnlErrorBanner.Visible)
                {
                    _pnlErrorBanner.Location = new Point(16, topY);
                    _pnlErrorBanner.Size = new Size(width, 46);
                    topY = _pnlErrorBanner.Bottom + 8;
                }

                _pnlInspectorBar.Location = new Point(16, topY);
                _pnlInspectorBar.Size = new Size(width, 80);
                topY = _pnlInspectorBar.Bottom + 8;

                _pnlInspectorSummary.Location = new Point(16, topY);
                _pnlInspectorSummary.Size = new Size(width, 68);
                topY = _pnlInspectorSummary.Bottom + 8;

                int inspHeight = Math.Max(60, bottomLimit - topY);
                _listInspector.Location = new Point(16, topY);
                _listInspector.Size = new Size(width, inspHeight);
                _listInspector.Visible = true;
            }
        }

        private void ShowErrorBanner(string message, string actionType)
        {
            _errorActionType = actionType ?? "";
            if (_errorActionType == "Elevate")
            {
                _lblErrorText.Text = "[ADMIN REQUIRED] " + message;
                _btnErrorAction.Text = "Elevate as Admin";
                _btnErrorAction.Visible = true;
            }
            else if (_errorActionType == "RefreshAdapters")
            {
                _lblErrorText.Text = "[ERROR] " + message;
                _btnErrorAction.Text = "Refresh Adapters";
                _btnErrorAction.Visible = true;
            }
            else if (_errorActionType == "RetryScan")
            {
                _lblErrorText.Text = "[ERROR] " + message;
                _btnErrorAction.Text = "Retry Scan (F5)";
                _btnErrorAction.Visible = true;
            }
            else
            {
                _lblErrorText.Text = "[ERROR] " + message;
                _btnErrorAction.Visible = false;
            }

            ApplyPanelTheme(_pnlErrorBanner, DarkTheme.BgErrorBanner,
                _errorActionType == "Elevate" ? DarkTheme.Warning : DarkTheme.Danger);
            ApplyErrorActionButtonTheme();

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
                ShowErrorBanner("Elevation was cancelled. Benchmarking, Leak Testing, and DNS Inspection remain available.", "");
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
                    StartScanAsync(true, "Tray manual scan", true);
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

            ToolStripMenuItem inspectItem = new ToolStripMenuItem("Open DNS Inspector");
            inspectItem.Click += delegate
            {
                RestoreFromTray();
                SwitchActiveView("Inspector");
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
            _trayMenu.Items.Add(inspectItem);
            _trayMenu.Items.Add(_trayAutoSwitchItem);
            _trayMenu.Items.Add(dhcpItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _appIcon;
            _trayIcon.Text = "VernierDNS: DNS Control Plane";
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
                if (!_isScanning && !_isExiting)
                {
                    LoadAdaptersAndState();
                    if (_settings.RescanOnNetworkChange && _settings.AutoSwitchEnabled)
                    {
                        StartScanAsync(true, "Network change");
                    }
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
                    if (!_isExiting)
                    {
                        _networkDebounceTimer.Stop();
                        _networkDebounceTimer.Start();
                        if (_settings.RescanOnNetworkChange)
                        {
                            LogEvent("Network change detected; scheduling refresh/rescan in 6s.");
                        }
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

            if (IsContextPausedForAutoSwitch())
            {
                _lblCountdown.Text = "Auto-switch: Paused (Context)";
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

        private bool IsContextPausedForAutoSwitch()
        {
            if (_currentNetworkContext != null)
            {
                if (_settings.PauseOnCaptivePortal && _currentNetworkContext.CaptivePortalDetected)
                {
                    return true;
                }
                if (_settings.PauseOnVpn && _currentNetworkContext.VpnDetected)
                {
                    return true;
                }
            }
            if (_matchedRule != null)
            {
                if (_matchedRule.Action == NetworkProfileAction.KeepDhcpPause ||
                    _matchedRule.Action == NetworkProfileAction.MonitorOnly)
                {
                    return true;
                }
            }
            return _settings.SwitchMode == SwitchPolicyMode.ManualOnly;
        }

        private List<DnsProvider> GetFullCatalog(bool includeDisabled)
        {
            return DnsCatalog.GetAllProviders(
                _settings.CustomProviders,
                _settings.DisabledProviderIds,
                includeDisabled);
        }

        private List<DnsProvider> GetFilteredCatalog(string categoryOverride)
        {
            string catFilter = !string.IsNullOrEmpty(categoryOverride) ? categoryOverride : _settings.CategoryFilter;
            List<DnsProvider> all = GetFullCatalog(false);
            List<DnsProvider> filtered = new List<DnsProvider>();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].MatchesFilter(catFilter) && MatchesSearch(all[i]))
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

            RefreshNetworkContextAsync(_settings.PauseOnCaptivePortal);
        }

        private async void RefreshNetworkContextAsync(bool checkCaptivePortal)
        {
            if (_contextCts != null)
            {
                _contextCts.Cancel();
                _contextCts.Dispose();
                _contextCts = null;
            }

            _contextCts = new CancellationTokenSource();
            CancellationToken ct = _contextCts.Token;
            AdapterInfo adapterSnapshot = _selectedAdapter;

            try
            {
                NetworkContext ctx = await NetworkContextService.CaptureContextAsync(adapterSnapshot, checkCaptivePortal, ct);
                if (ct.IsCancellationRequested || IsDisposed || _isExiting)
                {
                    return;
                }
                _currentNetworkContext = ctx;
                _matchedRule = NetworkContextService.MatchProfile(ctx, _settings.NetworkProfiles);
                UpdateHeroDisplay();
                UpdatePolicyHint();
            }
            catch
            {
            }
        }

        private void UpdateHeroDisplay()
        {
            UpdateHeroBadges();

            if (_selectedAdapter == null)
            {
                _lblActiveProvider.Text = "No active network adapter found";
                _lblActiveIps.Text = "IPv4: -  |  IPv6: -";
                _lblActiveMeta.Text = "Connect Wi-Fi or Ethernet and click Refresh";
                _picActiveProvider.Image = ProviderIconRenderer.GetIconByBrandKey("default", 32);
                return;
            }

            string primaryIp = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
            List<DnsProvider> catalog = GetFullCatalog(true);
            string providerName = NetworkDnsManager.ResolveProviderName(primaryIp, catalog);
            DnsProvider matched = FindProviderByIp(primaryIp, catalog);

            _picActiveProvider.Image = matched != null
                ? ProviderIconRenderer.GetIcon(matched, 32)
                : ProviderIconRenderer.GetIconByBrandKey("current-active", 32);

            _lblActiveProvider.Text = providerName;

            string ipv4Display = (_selectedAdapter.CurrentIpv4Dns != null && _selectedAdapter.CurrentIpv4Dns.Count > 0)
                ? string.Join(" / ", _selectedAdapter.CurrentIpv4Dns.ToArray())
                : "DHCP / Auto";
            string ipv6Display = (_selectedAdapter.CurrentIpv6Dns != null && _selectedAdapter.CurrentIpv6Dns.Count > 0)
                ? string.Join(" / ", _selectedAdapter.CurrentIpv6Dns.ToArray())
                : (GetEffectiveIpv6Setting() ? "DHCP / None" : "Off (DHCP)");
            _lblActiveIps.Text = string.Format("IPv4: {0}  |  IPv6: {1}", ipv4Display, ipv6Display);

            bool effDoh = GetEffectiveDohSetting();
            bool effIpv6 = GetEffectiveIpv6Setting();
            string dohSource = (_matchedRule != null && _matchedRule.UseCustomDohOverride) ? " (Profile)" : "";
            string ipv6Source = (_matchedRule != null && _matchedRule.UseCustomIpv6Override) ? " (Profile)" : "";

            string dohLabel = effDoh ? ("Windows 11 DoH: Enabled" + dohSource) : ("Standard UDP DNS" + dohSource);
            string ipv6Label = effIpv6 ? ("IPv6 DNS: Enabled" + ipv6Source) : ("IPv6 DNS: Off" + ipv6Source);
            string scanLabel = _lastScanTimeLocal == DateTime.MinValue
                ? "Last scan: Never"
                : string.Format("Last scan: {0:HH:mm:ss}", _lastScanTimeLocal);
            _lblActiveMeta.Text = string.Format("{0}  |  {1}  |  {2}", dohLabel, ipv6Label, scanLabel);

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

        private void UpdateHeroBadges()
        {
            _matchedRule = NetworkContextService.MatchProfile(_currentNetworkContext, _settings.NetworkProfiles);

            // Network Context badge
            string ctxText;
            string ctxStyle = "normal";

            if (_currentNetworkContext != null && _currentNetworkContext.CaptivePortalDetected && _settings.PauseOnCaptivePortal)
            {
                ctxText = "Captive Portal — Auto-Switch Paused";
                ctxStyle = "paused";
            }
            else if (_currentNetworkContext != null && _currentNetworkContext.VpnDetected && _settings.PauseOnVpn)
            {
                string vpnPart = string.IsNullOrEmpty(_currentNetworkContext.VpnAdapterName)
                    ? "VPN Active"
                    : string.Format("VPN Active ({0})", _currentNetworkContext.VpnAdapterName);
                ctxText = vpnPart + " — Auto-Switch Paused";
                ctxStyle = "paused";
            }
            else if (_currentNetworkContext != null)
            {
                ctxText = _currentNetworkContext.SummaryLabel;
                if (_matchedRule != null)
                {
                    string ruleName = string.IsNullOrEmpty(_matchedRule.Name) ? "Matched Profile" : _matchedRule.Name;
                    ctxText = string.Format("{0} · Profile: {1}", ctxText, ruleName);
                    ctxStyle = (_matchedRule.Action == NetworkProfileAction.KeepDhcpPause) ? "paused" : "rule";
                }
            }
            else if (_selectedAdapter != null)
            {
                ctxText = _selectedAdapter.Name;
            }
            else
            {
                ctxText = "No Active Network";
            }

            _lblContextBadge.Text = ctxText;
            _lblContextBadge.Tag = ctxStyle;

            // Switch Policy badge
            string policyText;
            if (_matchedRule != null && _matchedRule.Action == NetworkProfileAction.KeepDhcpPause)
            {
                policyText = "Policy: Keep DHCP (Paused)";
            }
            else if (_matchedRule != null && _matchedRule.Action == NetworkProfileAction.MonitorOnly)
            {
                policyText = "Policy: Monitor Only (Profile)";
            }
            else if (_matchedRule != null && _matchedRule.Action == NetworkProfileAction.PinProvider)
            {
                DnsProvider pinned = DnsCatalog.FindProviderById(_matchedRule.PinnedProviderId, GetFullCatalog(true));
                string pinnedName = pinned != null ? pinned.Name : _matchedRule.PinnedProviderId;
                policyText = string.Format("Policy: Pinned ({0})", string.IsNullOrEmpty(pinnedName) ? "Profile" : pinnedName);
            }
            else if (_settings.SwitchMode == SwitchPolicyMode.FailoverOnly)
            {
                policyText = "Policy: Failover Chain";
            }
            else if (_settings.SwitchMode == SwitchPolicyMode.ManualOnly)
            {
                policyText = "Policy: Monitor Only";
            }
            else
            {
                policyText = "Policy: Fastest in Pool";
            }

            if (_currentNetworkContext != null &&
                ((_settings.PauseOnVpn && _currentNetworkContext.VpnDetected) ||
                 (_settings.PauseOnCaptivePortal && _currentNetworkContext.CaptivePortalDetected)) &&
                policyText.IndexOf("Paused", StringComparison.OrdinalIgnoreCase) < 0)
            {
                policyText = policyText + " (Paused)";
            }

            _lblPolicyBadge.Text = policyText;
            _lblPolicyBadge.Tag = "policy";

            LayoutHeroBadges();
        }

        private bool GetEffectiveDohSetting()
        {
            if (_matchedRule != null && _matchedRule.UseCustomDohOverride)
            {
                return _matchedRule.EnableDohOverride;
            }
            return _settings.EnableDoh;
        }

        private bool GetEffectiveIpv6Setting()
        {
            if (_matchedRule != null && _matchedRule.UseCustomIpv6Override)
            {
                return _matchedRule.ConfigureIpv6Override;
            }
            return _settings.ConfigureIpv6;
        }

        private string GetEffectiveCategoryFilter()
        {
            if (_matchedRule != null && !string.IsNullOrEmpty(_matchedRule.CategoryFilterOverride))
            {
                return _matchedRule.CategoryFilterOverride;
            }
            return _settings.CategoryFilter;
        }

        private void UpdateLeakMetaPreview()
        {
            if (_lastLeakReport != null)
            {
                return;
            }
            string primaryIp = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
            string providerName = NetworkDnsManager.ResolveProviderName(primaryIp, GetFullCatalog(true));
            string ipDisplay = string.IsNullOrEmpty(primaryIp) ? "DHCP" : primaryIp;
            _lblLeakMeta.Text = string.Format("Active Windows DNS: {0} ({1}) | Ready to test", providerName, ipDisplay);
        }

        private void UpdatePolicyHint()
        {
            if (_lblPolicyHint == null)
            {
                return;
            }
            BenchmarkConfig cfg = _settings.Benchmark ?? new BenchmarkConfig();
            string transportStr = "UDP + DoH";
            if (cfg.TransportMode == BenchmarkTransportMode.UdpOnly) transportStr = "UDP Only";
            else if (cfg.TransportMode == BenchmarkTransportMode.DohPreferred) transportStr = "DoH Preferred";

            int chainCount = _settings.FailoverChainIds != null ? _settings.FailoverChainIds.Count : 0;
            string dnssecStr = cfg.VerifyDnssec ? "On" : "Off";
            string excludedStr = (_settings.DisabledProviderIds != null && _settings.DisabledProviderIds.Count > 0)
                ? string.Format("  |  Excluded: {0}", _settings.DisabledProviderIds.Count)
                : "";

            _lblPolicyHint.Text = string.Format("Transport: {0}  |  DNSSEC Check: {1}  |  Failover Chain: {2}{3}",
                transportStr, dnssecStr, chainCount, excludedStr);
        }

        private void ApplySettingsToControls()
        {
            _suppressUiEvents = true;
            try
            {
                if (_settings.SwitchMode == SwitchPolicyMode.FailoverOnly) _cmbSwitchMode.SelectedIndex = 1;
                else if (_settings.SwitchMode == SwitchPolicyMode.ManualOnly) _cmbSwitchMode.SelectedIndex = 2;
                else _cmbSwitchMode.SelectedIndex = 0;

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
                _chkIpv6.Checked = _settings.ConfigureIpv6;
                UpdatePolicyHint();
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
                RefreshNetworkContextAsync(_settings.PauseOnCaptivePortal);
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

            int modeIdx = _cmbSwitchMode.SelectedIndex;
            if (modeIdx == 1) _settings.SwitchMode = SwitchPolicyMode.FailoverOnly;
            else if (modeIdx == 2) _settings.SwitchMode = SwitchPolicyMode.ManualOnly;
            else _settings.SwitchMode = SwitchPolicyMode.FastestInPool;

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
            _settings.ConfigureIpv6 = _chkIpv6.Checked;
            SettingsStore.Save(_settings, null);

            UpdateHeroDisplay();
            UpdatePolicyHint();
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
            List<DnsProvider> pool = GetFilteredCatalog(null);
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
                return res.HijackDetected ? "ACTIVE (HIJACK)" : "ACTIVE";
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

        private static string FormatDnssecDisplay(BenchmarkResult res, bool isPlaceholder)
        {
            if (isPlaceholder || res == null || !res.IsReachable)
            {
                return "--";
            }
            if (res.DnssecStatus == 1)
            {
                return "Verified";
            }
            if (res.DnssecStatus == -1)
            {
                return "Fail";
            }
            return "--";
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
                item.SubItems.Add("--");
                item.SubItems.Add("-");
                item.SubItems.Add("-");
                item.SubItems.Add("--");
                item.SubItems.Add("-");
                item.SubItems.Add("READY");
            }
            else if (!res.IsReachable)
            {
                item.SubItems.Add("Timeout");
                item.SubItems.Add("--");
                item.SubItems.Add("-");
                item.SubItems.Add(string.Format("{0:F0}%", res.PacketLossPct));
                item.SubItems.Add("--");
                item.SubItems.Add("-");
                item.SubItems.Add(FormatStatusDisplay(res, false, false));
            }
            else
            {
                item.SubItems.Add(string.Format("{0:F1} ms", res.MedianMs));
                item.SubItems.Add(res.DohReachable && res.DohMedianMs >= 0.0
                    ? string.Format("{0:F1} ms", res.DohMedianMs)
                    : "--");
                item.SubItems.Add(string.Format("{0:F1} ms", res.JitterMs));
                item.SubItems.Add(string.Format("{0:F0}%", res.PacketLossPct));
                item.SubItems.Add(FormatDnssecDisplay(res, false));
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
            if (e.Column != 0 && e.Column != 1 && e.Column != 4 && e.Column != 5 &&
                e.Column != 6 && e.Column != 7 && e.Column != 8 && e.Column != 9)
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
                    if (a.DohReachable != b.DohReachable)
                    {
                        return a.DohReachable ? -1 : 1;
                    }
                    cmp = a.DohMedianMs.CompareTo(b.DohMedianMs);
                }
                else if (_sortColumn == 6)
                {
                    cmp = a.JitterMs.CompareTo(b.JitterMs);
                }
                else if (_sortColumn == 7)
                {
                    cmp = a.PacketLossPct.CompareTo(b.PacketLossPct);
                }
                else if (_sortColumn == 8)
                {
                    cmp = b.DnssecStatus.CompareTo(a.DnssecStatus);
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
                ShowErrorBanner("Administrator privileges are required to switch DNS settings. Benchmarking read-only — click Elevate as Admin to apply.", "Elevate");
            }

            _isScanning = true;
            _scanCts = new CancellationTokenSource();
            CancellationToken ct = _scanCts.Token;

            _btnScanAndSwitch.Text = "Cancel Scan";
            ApplyScanButtonTheme();
            _btnScanOnly.Enabled = false;
            _btnRestoreDhcp.Enabled = false;
            _cmbSwitchMode.Enabled = false;
            _cmbCategory.Enabled = false;
            _cmbAdapter.Enabled = false;
            _btnRefreshAdapters.Enabled = false;
            _btnEmptyBannerAction.Enabled = false;
            _pnlProgressFill.Width = 0;

            try
            {
                NetworkContext freshCtx = await NetworkContextService.CaptureContextAsync(
                    _selectedAdapter, _settings.PauseOnCaptivePortal, ct);
                if (!ct.IsCancellationRequested && !IsDisposed && !_isExiting)
                {
                    _currentNetworkContext = freshCtx;
                    _matchedRule = NetworkContextService.MatchProfile(freshCtx, _settings.NetworkProfiles);
                    UpdateHeroDisplay();
                    UpdatePolicyHint();
                }
            }
            catch
            {
            }

            if (ct.IsCancellationRequested)
            {
                FinishScanUiReset();
                _lblScanStatus.Text = "Scan cancelled by user.";
                _pnlProgressFill.Width = 0;
                return;
            }

            NetworkProfileRule activeRule = !forceSwitchToBest ? _matchedRule : null;
            string effectiveCategory = (!forceSwitchToBest && activeRule != null && !string.IsNullOrEmpty(activeRule.CategoryFilterOverride))
                ? activeRule.CategoryFilterOverride
                : _settings.CategoryFilter;

            string currentIp = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
            List<DnsProvider> pool = DnsCatalog.EnsureCurrentDnsInPool(GetFilteredCatalog(effectiveCategory), currentIp);

            if (activeRule != null && activeRule.Action == NetworkProfileAction.PinProvider && !string.IsNullOrEmpty(activeRule.PinnedProviderId))
            {
                DnsProvider pinnedProvider = DnsCatalog.FindProviderById(activeRule.PinnedProviderId, GetFullCatalog(true));
                if (pinnedProvider != null)
                {
                    bool alreadyInPool = false;
                    for (int i = 0; i < pool.Count; i++)
                    {
                        if (string.Equals(pool[i].Id, pinnedProvider.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            alreadyInPool = true;
                            break;
                        }
                    }
                    if (!alreadyInPool)
                    {
                        pool.Add(pinnedProvider);
                    }
                }
            }

            if (pool.Count == 0)
            {
                FinishScanUiReset();
                _pnlZeroMatchOverlay.Visible = true;
                _pnlEmptyBanner.Visible = false;
                UpdateMiddleLayout();
                _lblScanStatus.Text = "No DNS servers match the selected filter.";
                return;
            }

            _lblScanStatus.Text = string.Format("Benchmarking 1 of {0}: starting probes ({1})...", pool.Count, triggerReason);
            LogEvent(string.Format("Started scan ({0}) across {1} servers [Pool: {2}, Mode: {3}].",
                triggerReason, pool.Count, effectiveCategory, _settings.SwitchMode));

            List<BenchmarkResult> liveResults = new List<BenchmarkResult>();
            string scanExceptionMsg = null;

            Progress<BenchmarkProgress> progress = new Progress<BenchmarkProgress>(delegate(BenchmarkProgress p)
            {
                if (IsDisposed || _isExiting || p == null || p.Result == null)
                {
                    return;
                }
                double pct = p.Total > 0 ? ((double)p.Completed / (double)p.Total) : 0.0;
                _pnlProgressFill.Width = (int)(_pnlProgressTrack.Width * pct);
                string outcome = p.Result.IsReachable
                    ? string.Format("{0:F1} ms", p.Result.MedianMs)
                    : p.Result.StatusText;
                _lblScanStatus.Text = string.Format("Benchmarking {0} of {1}: {2} - {3}",
                    p.Completed, p.Total, p.Result.Provider != null ? p.Result.Provider.Name : "Resolver", outcome);
            });

            try
            {
                liveResults = await DnsWireBenchmark.BenchmarkAllAsync(
                    pool,
                    _settings.Benchmark,
                    _settings.Scoring,
                    progress,
                    ct);
            }
            catch (Exception ex)
            {
                scanExceptionMsg = ex.Message;
                LogEvent("Scan error: " + ex.Message);
            }
            finally
            {
                FinishScanUiReset();
            }

            if (IsDisposed || _isExiting)
            {
                return;
            }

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
            int hijackCount = 0;
            bool activeHijacked = false;
            string firstHijackedName = "";
            string activeIpNow = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);

            for (int i = 0; i < _lastResults.Count; i++)
            {
                BenchmarkResult r = _lastResults[i];
                if (r.IsReachable)
                {
                    anyReachable = true;
                }
                if (r.HijackDetected)
                {
                    hijackCount++;
                    if (string.IsNullOrEmpty(firstHijackedName) && r.Provider != null)
                    {
                        firstHijackedName = r.Provider.Name;
                    }
                    if (r.Provider != null && !string.IsNullOrEmpty(activeIpNow) &&
                        string.Equals(r.Provider.PrimaryIPv4, activeIpNow, StringComparison.OrdinalIgnoreCase))
                    {
                        activeHijacked = true;
                    }
                }
            }

            if (hijackCount > 0)
            {
                string hijackLog = activeHijacked
                    ? string.Format("NXDOMAIN hijack detected on active DNS and {0} total resolver(s).", hijackCount)
                    : string.Format("NXDOMAIN hijack detected on {0} resolver(s) (first: {1}).", hijackCount, firstHijackedName);
                LogEvent(hijackLog);
                if (_settings.NotifyOnHijack)
                {
                    ShowTrayNotification("VernierDNS Hijack Warning", hijackLog, ToolTipIcon.Warning);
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
                SwitchDecision decision = EvaluateEffectiveDecision(_lastResults, activeIpNow, _currentNetworkContext, _matchedRule, forceSwitchToBest);

                if (decision.ShouldSwitch && decision.TargetProvider != null)
                {
                    if (!_isAdmin)
                    {
                        ShowErrorBanner(
                            string.Format("Recommended switch to {0} requires Administrator privileges. Click Elevate as Admin to apply.", decision.TargetProvider.Name),
                            "Elevate");
                        _lblScanStatus.Text = decision.Reason + " (Elevation required to apply)";
                        LogEvent("Switch skipped (not elevated): " + decision.Reason);
                    }
                    else
                    {
                        bool effDoh = GetEffectiveDohSetting();
                        bool effIpv6 = GetEffectiveIpv6Setting();
                        DnsOperationResult op = NetworkDnsManager.ApplyDns(
                            _selectedAdapter, decision.TargetProvider, effDoh, effIpv6);
                        if (op.Success)
                        {
                            HideErrorBanner();
                            LoadAdaptersAndState();
                            RenderResults(_lastResults);
                            _lblScanStatus.Text = op.Message;
                            LogEvent(op.Message + " (" + decision.Reason + ")");
                            if (!forceSwitchToBest && _settings.NotifyOnFailover)
                            {
                                ShowTrayNotification("VernierDNS Auto-Switched DNS", op.Message, ToolTipIcon.Info);
                            }
                            else if (forceSwitchToBest && _settings.NotifyOnFailover)
                            {
                                ShowTrayNotification("VernierDNS Switched DNS", op.Message, ToolTipIcon.Info);
                            }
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
                }
                else
                {
                    if (!forceSwitchToBest || _isAdmin)
                    {
                        HideErrorBanner();
                    }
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

        private void FinishScanUiReset()
        {
            _isScanning = false;
            if (_scanCts != null)
            {
                _scanCts.Dispose();
                _scanCts = null;
            }

            if (IsDisposed || _isExiting)
            {
                return;
            }

            _btnScanAndSwitch.Text = "Scan & Switch Best";
            ApplyScanButtonTheme();
            _btnScanOnly.Enabled = true;
            _btnRestoreDhcp.Enabled = true;
            _cmbSwitchMode.Enabled = true;
            _cmbCategory.Enabled = true;
            _cmbAdapter.Enabled = true;
            _btnRefreshAdapters.Enabled = true;
            _btnEmptyBannerAction.Enabled = true;
        }

        private SwitchDecision EvaluateEffectiveDecision(
            List<BenchmarkResult> rankedResults,
            string currentPrimaryIp,
            NetworkContext ctx,
            NetworkProfileRule rule,
            bool forceBest)
        {
            if (!forceBest)
            {
                if (_settings.PauseOnCaptivePortal && ctx != null && ctx.CaptivePortalDetected)
                {
                    SwitchDecision d = new SwitchDecision();
                    d.ShouldSwitch = false;
                    d.Reason = "Captive portal detected — auto-switch paused.";
                    return d;
                }
                if (_settings.PauseOnVpn && ctx != null && ctx.VpnDetected)
                {
                    SwitchDecision d = new SwitchDecision();
                    d.ShouldSwitch = false;
                    d.Reason = string.Format("VPN active ({0}) — auto-switch paused.",
                        string.IsNullOrEmpty(ctx.VpnAdapterName) ? "VPN" : ctx.VpnAdapterName);
                    return d;
                }
                if (rule != null)
                {
                    if (rule.Action == NetworkProfileAction.KeepDhcpPause)
                    {
                        SwitchDecision d = new SwitchDecision();
                        d.ShouldSwitch = false;
                        d.Reason = string.Format("Network profile '{0}': Keep DHCP / auto-switch paused.", rule.Name);
                        return d;
                    }
                    if (rule.Action == NetworkProfileAction.MonitorOnly)
                    {
                        SwitchDecision d = new SwitchDecision();
                        d.ShouldSwitch = false;
                        d.Reason = string.Format("Network profile '{0}': Monitor Only mode.", rule.Name);
                        return d;
                    }
                    if (rule.Action == NetworkProfileAction.PinProvider && !string.IsNullOrEmpty(rule.PinnedProviderId))
                    {
                        DnsProvider pinned = DnsCatalog.FindProviderById(rule.PinnedProviderId, GetFullCatalog(true));
                        if (pinned != null)
                        {
                            SwitchDecision d = new SwitchDecision();
                            if (!string.IsNullOrEmpty(currentPrimaryIp) &&
                                string.Equals(currentPrimaryIp.Trim(), pinned.PrimaryIPv4, StringComparison.OrdinalIgnoreCase))
                            {
                                d.ShouldSwitch = false;
                                d.TargetProvider = pinned;
                                d.Reason = string.Format("Network profile '{0}': keeping pinned DNS {1}.", rule.Name, pinned.Name);
                                return d;
                            }

                            BenchmarkResult pinnedRes = null;
                            for (int i = 0; i < rankedResults.Count; i++)
                            {
                                if (rankedResults[i].Provider != null &&
                                    string.Equals(rankedResults[i].Provider.Id, pinned.Id, StringComparison.OrdinalIgnoreCase))
                                {
                                    pinnedRes = rankedResults[i];
                                    break;
                                }
                            }

                            if (pinnedRes != null && (!pinnedRes.IsReachable || pinnedRes.HijackDetected))
                            {
                                d.ShouldSwitch = false;
                                d.Reason = string.Format("Network profile '{0}': pinned DNS {1} is unhealthy ({2}); holding current DNS.",
                                    rule.Name, pinned.Name, pinnedRes.StatusText);
                                return d;
                            }

                            d.ShouldSwitch = true;
                            d.TargetProvider = pinned;
                            d.BestResult = pinnedRes;
                            d.Reason = string.Format("Network profile '{0}': switching to pinned DNS {1}.", rule.Name, pinned.Name);
                            return d;
                        }
                    }
                }
            }

            return AutoSwitchDecider.EvaluatePolicy(rankedResults, currentPrimaryIp, _settings, forceBest);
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
            _btnEnableIpv6AndReapply.Visible = false;
            _pnlLeakEmptyBanner.Visible = false;
            _pnlProgressFill.Width = 0;
            UpdateMiddleLayout();

            string primaryIp = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
            string providerName = NetworkDnsManager.ResolveProviderName(primaryIp, GetFullCatalog(true));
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
                    GetEffectiveDohSetting(),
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

            if (IsDisposed || _isExiting)
            {
                return;
            }

            _btnRunLeakTest.Text = "Run DNS Leak Test";
            ApplyLeakTestButtonTheme();
            _lastLeakReport = report;
            _pnlProgressFill.Width = report != null && report.Success ? _pnlProgressTrack.Width : 0;

            RenderLeakReport(report);
            UpdateMiddleLayout();
        }

        private static bool DoesReportIndicateIpv6Leak(DnsLeakReport report)
        {
            if (report == null)
            {
                return false;
            }
            if (report.VerdictCode != "LeakDetected" && report.VerdictCode != "Mixed")
            {
                return false;
            }
            if (report.VerdictCode == "Mixed" && string.IsNullOrEmpty(report.ConfiguredPrimaryIp))
            {
                return false;
            }

            bool hasIpv6Resolver = false;
            if (report.Resolvers != null)
            {
                for (int i = 0; i < report.Resolvers.Count; i++)
                {
                    string ip = report.Resolvers[i].Ip ?? "";
                    if (ip.IndexOf(':') >= 0)
                    {
                        hasIpv6Resolver = true;
                        break;
                    }
                }
            }

            bool recMentionsIpv6 = (report.Recommendation ?? "").IndexOf("IPv6", StringComparison.OrdinalIgnoreCase) >= 0;
            return report.ConfiguredIpv6Count == 0 || hasIpv6Resolver || recMentionsIpv6;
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

            _btnEnableIpv6AndReapply.Visible = !_settings.ConfigureIpv6 && DoesReportIndicateIpv6Leak(report);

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

        private void OnEnableIpv6AndReapplyClick(object sender, EventArgs e)
        {
            if (!_isAdmin)
            {
                ShowErrorBanner("Administrator privileges are required to enable IPv6 DNS and re-apply adapter settings.", "Elevate");
                return;
            }
            if (_selectedAdapter == null)
            {
                ShowErrorBanner("No network adapter selected. Refresh adapters before re-applying DNS.", "RefreshAdapters");
                return;
            }

            _settings.ConfigureIpv6 = true;
            _suppressUiEvents = true;
            try
            {
                _chkIpv6.Checked = true;
            }
            finally
            {
                _suppressUiEvents = false;
            }
            SettingsStore.Save(_settings, null);
            UpdateHeroDisplay();
            UpdatePolicyHint();

            string primaryIp = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
            DnsProvider activeProvider = FindProviderByIp(primaryIp, GetFullCatalog(true));
            if (activeProvider == null)
            {
                _btnEnableIpv6AndReapply.Visible = false;
                UpdateMiddleLayout();
                _lblScanStatus.Text = "IPv6 DNS enabled. Switch to a DNS provider on the Benchmark tab to apply IPv6 DNS.";
                LogEvent("Enabled IPv6 DNS setting (no static provider active to re-apply).");
                return;
            }

            DnsOperationResult op = NetworkDnsManager.ApplyDns(
                _selectedAdapter, activeProvider, GetEffectiveDohSetting(), true);
            _lblScanStatus.Text = op.Message;
            LogEvent("IPv6 remediation: " + op.Message);
            if (op.Success)
            {
                HideErrorBanner();
                _btnEnableIpv6AndReapply.Visible = false;
                LoadAdaptersAndState();
                RefreshListViewColors();
                UpdateMiddleLayout();
                _lblScanStatus.Text = op.Message + " Re-run DNS Leak Test to verify.";
            }
            else
            {
                string actionType = op.Message.IndexOf("Administrator", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "Elevate"
                    : "RefreshAdapters";
                ShowErrorBanner(op.Message, actionType);
            }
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

        // DNS Inspector Execution (Tab 3)
        private void CancelInspection()
        {
            if (_inspectorCts != null)
            {
                _inspectorCts.Cancel();
                _lblScanStatus.Text = "Cancelling DNS Inspector lookup...";
            }
        }

        private ushort GetSelectedInspectorQType()
        {
            string selected = _cmbInspectorQType.SelectedItem != null ? _cmbInspectorQType.SelectedItem.ToString() : "A";
            if (selected == "AAAA") return DnsInspectorService.QTypeAaaa;
            if (selected == "TXT") return DnsInspectorService.QTypeTxt;
            if (selected == "MX") return DnsInspectorService.QTypeMx;
            if (selected == "CNAME") return DnsInspectorService.QTypeCname;
            if (selected == "NS") return DnsInspectorService.QTypeNs;
            return DnsInspectorService.QTypeA;
        }

        private List<DnsProvider> GetInspectorTargetResolvers()
        {
            List<DnsProvider> targets = new List<DnsProvider>();
            HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenIps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<DnsProvider> allEnabled = GetFullCatalog(false);
            List<DnsProvider> allCatalog = GetFullCatalog(true);

            string scope = _cmbInspectorScope.SelectedItem != null ? _cmbInspectorScope.SelectedItem.ToString() : "Active + Top 6";
            if (scope.StartsWith("Resolver:", StringComparison.Ordinal) && _inspectorTargetProvider != null)
            {
                targets.Add(_inspectorTargetProvider);
                return targets;
            }

            if (scope == "All Enabled")
            {
                for (int i = 0; i < allEnabled.Count; i++)
                {
                    AddUniqueResolver(targets, seenIds, seenIps, allEnabled[i]);
                }
                string activeIpAll = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
                if (!string.IsNullOrEmpty(activeIpAll) && !seenIps.Contains(activeIpAll))
                {
                    DnsProvider activeMatch = FindProviderByIp(activeIpAll, allCatalog);
                    if (activeMatch == null)
                    {
                        activeMatch = new DnsProvider("current-active", "Active DNS (" + activeIpAll + ")",
                            activeIpAll, "", "", "", "", DnsCategory.Unfiltered, "Active adapter DNS", false, false, false);
                    }
                    targets.Insert(0, activeMatch);
                }
                return targets;
            }

            if (scope == "Failover Chain")
            {
                if (_settings.FailoverChainIds != null)
                {
                    for (int i = 0; i < _settings.FailoverChainIds.Count; i++)
                    {
                        DnsProvider p = DnsCatalog.FindProviderById(_settings.FailoverChainIds[i], allCatalog);
                        if (p != null)
                        {
                            AddUniqueResolver(targets, seenIds, seenIps, p);
                        }
                    }
                }
                if (targets.Count > 0)
                {
                    return targets;
                }
            }

            // Default: Active + Top 6
            string activeIp = NetworkDnsManager.GetCurrentPrimaryIpv4(_selectedAdapter);
            if (!string.IsNullOrEmpty(activeIp))
            {
                DnsProvider activeMatch = FindProviderByIp(activeIp, allCatalog);
                if (activeMatch == null)
                {
                    activeMatch = new DnsProvider("current-active", "Active DNS (" + activeIp + ")",
                        activeIp, "", "", "", "", DnsCategory.Unfiltered, "Active adapter DNS", false, false, false);
                }
                AddUniqueResolver(targets, seenIds, seenIps, activeMatch);
            }

            int addedTop = 0;
            if (_lastResults != null && _lastResults.Count > 0)
            {
                for (int i = 0; i < _lastResults.Count && addedTop < 6; i++)
                {
                    if (_lastResults[i].IsReachable && _lastResults[i].Provider != null)
                    {
                        if (AddUniqueResolver(targets, seenIds, seenIps, _lastResults[i].Provider))
                        {
                            addedTop++;
                        }
                    }
                }
            }

            for (int i = 0; i < allEnabled.Count && addedTop < 6; i++)
            {
                if (AddUniqueResolver(targets, seenIds, seenIps, allEnabled[i]))
                {
                    addedTop++;
                }
            }

            return targets;
        }

        private static bool AddUniqueResolver(
            List<DnsProvider> list,
            HashSet<string> seenIds,
            HashSet<string> seenIps,
            DnsProvider provider)
        {
            if (provider == null)
            {
                return false;
            }
            string id = (provider.Id ?? "").Trim();
            string ip = (provider.PrimaryIPv4 ?? "").Trim();
            if (!string.IsNullOrEmpty(id) && seenIds.Contains(id))
            {
                return false;
            }
            if (!string.IsNullOrEmpty(ip) && seenIps.Contains(ip))
            {
                return false;
            }
            if (!string.IsNullOrEmpty(id)) seenIds.Add(id);
            if (!string.IsNullOrEmpty(ip)) seenIps.Add(ip);
            list.Add(provider);
            return true;
        }

        private async void OnRunLookupClick(object sender, EventArgs e)
        {
            if (_isInspecting)
            {
                CancelInspection();
                return;
            }

            string domain = DnsInspectorService.NormalizeDomain(_txtInspectorDomain.Text);
            if (!DnsInspectorService.IsValidDomain(domain))
            {
                ShowErrorBanner("Enter a valid domain name to inspect (for example: cloudflare.com).", "");
                _txtInspectorDomain.Focus();
                return;
            }
            HideErrorBanner();
            _txtInspectorDomain.Text = domain;

            List<DnsProvider> resolvers = GetInspectorTargetResolvers();
            if (resolvers.Count == 0)
            {
                ShowErrorBanner("No resolvers available for the selected Inspector scope.", "");
                return;
            }

            ushort qtype = GetSelectedInspectorQType();
            string qtypeName = DnsInspectorService.FormatQTypeName(qtype);
            bool preferDoh = _chkInspectorDoh.Checked;
            int timeoutMs = _settings.Benchmark != null ? Math.Max(1500, _settings.Benchmark.TimeoutMs) : 1500;

            _isInspecting = true;
            _inspectorCts = new CancellationTokenSource();
            CancellationToken ct = _inspectorCts.Token;

            _btnRunLookup.Text = "Cancel Lookup";
            ApplyInspectorButtonTheme();
            _btnCopyInspector.Enabled = false;
            _cmbInspectorQType.Enabled = false;
            _cmbInspectorScope.Enabled = false;
            _pnlProgressFill.Width = (int)(_pnlProgressTrack.Width * 0.25);

            _lblInspectorBadge.Text = "PROBING";
            _lblInspectorSummaryTitle.Text = string.Format("Querying {0} ({1}) across {2} resolver(s)...", domain, qtypeName, resolvers.Count);
            _lblInspectorSummaryDetail.Text = preferDoh
                ? "Using DNS-over-HTTPS when supported, with UDP port 53 fallback."
                : "Using direct UDP port 53 queries.";
            ApplyInspectorSummaryColors();
            _lblScanStatus.Text = string.Format("DNS Inspector: querying {0} ({1})...", domain, qtypeName);

            List<DnsInspectionRow> rows = new List<DnsInspectionRow>();
            string errorMsg = null;
            try
            {
                rows = await DnsInspectorService.InspectAcrossResolversAsync(
                    domain, qtype, resolvers, preferDoh, timeoutMs, ct);
            }
            catch (Exception ex)
            {
                errorMsg = ex.Message;
            }
            finally
            {
                _isInspecting = false;
                if (_inspectorCts != null)
                {
                    _inspectorCts.Dispose();
                    _inspectorCts = null;
                }
            }

            if (IsDisposed || _isExiting)
            {
                return;
            }

            _btnRunLookup.Text = "Run Lookup";
            ApplyInspectorButtonTheme();
            _cmbInspectorQType.Enabled = true;
            _cmbInspectorScope.Enabled = true;

            if (ct.IsCancellationRequested)
            {
                _pnlProgressFill.Width = 0;
                _lblInspectorBadge.Text = "CANCELLED";
                _lblInspectorSummaryTitle.Text = "Lookup cancelled";
                _lblInspectorSummaryDetail.Text = "DNS Inspector query was cancelled before completion.";
                ApplyInspectorSummaryColors();
                _lblScanStatus.Text = "DNS Inspector lookup cancelled.";
                return;
            }

            if (!string.IsNullOrEmpty(errorMsg))
            {
                _pnlProgressFill.Width = 0;
                _lblInspectorBadge.Text = "ERROR";
                _lblInspectorSummaryTitle.Text = "DNS Inspector failed";
                _lblInspectorSummaryDetail.Text = errorMsg;
                ApplyInspectorSummaryColors();
                ShowErrorBanner("DNS Inspector lookup failed: " + errorMsg, "");
                return;
            }

            _pnlProgressFill.Width = _pnlProgressTrack.Width;
            _lastInspectorRows = rows;
            RenderInspectorResults(domain, qtypeName, rows);
        }

        private void RenderInspectorResults(string domain, string qtypeName, List<DnsInspectionRow> rows)
        {
            List<DnsProvider> catalog = GetFullCatalog(true);
            _listInspector.BeginUpdate();
            _listInspector.Items.Clear();

            int successCount = 0;
            int divergentCount = 0;
            int failedCount = 0;
            string consensusSample = "";
            List<string> divergentNames = new List<string>();
            List<string> failedNames = new List<string>();

            for (int i = 0; i < rows.Count; i++)
            {
                DnsInspectionRow row = rows[i];
                ListViewItem item = new ListViewItem(row.ProviderName);
                item.Tag = row;

                string endpointDisplay = string.Format("{0} ({1})",
                    string.IsNullOrEmpty(row.Endpoint) ? "-" : row.Endpoint,
                    string.IsNullOrEmpty(row.Transport) ? "UDP" : row.Transport);
                item.SubItems.Add(endpointDisplay);
                item.SubItems.Add(row.Success || row.LatencyMs > 0.0
                    ? string.Format("{0:F1} ms", row.LatencyMs)
                    : "--");
                item.SubItems.Add(string.IsNullOrEmpty(row.RCodeName) ? "ERROR" : row.RCodeName);
                item.SubItems.Add(row.Success && row.MinTtlSeconds > 0
                    ? string.Format("{0} s", row.MinTtlSeconds)
                    : "--");
                item.SubItems.Add(string.IsNullOrEmpty(row.AnswersDisplay) ? "-" : row.AnswersDisplay);

                string divLabel;
                if (!row.Success)
                {
                    divLabel = "Error";
                    failedCount++;
                    failedNames.Add(string.Format("{0} ({1})", row.ProviderName, row.RCodeName));
                }
                else if (row.DivergesFromConsensus)
                {
                    divLabel = "DIVERGENT";
                    divergentCount++;
                    divergentNames.Add(row.ProviderName);
                }
                else
                {
                    divLabel = "Match";
                    successCount++;
                    if (string.IsNullOrEmpty(consensusSample))
                    {
                        consensusSample = row.AnswersDisplay;
                    }
                }
                item.SubItems.Add(divLabel);
                _listInspector.Items.Add(item);
            }
            _listInspector.EndUpdate();

            _btnCopyInspector.Enabled = rows.Count > 0;

            if (rows.Count == 0)
            {
                _lblInspectorBadge.Text = "ERROR";
                _lblInspectorSummaryTitle.Text = "No responses received";
                _lblInspectorSummaryDetail.Text = "No resolvers were queried.";
            }
            else if (successCount == 0)
            {
                _lblInspectorBadge.Text = "ERROR";
                _lblInspectorSummaryTitle.Text = string.Format("All {0} resolver(s) failed for {1} ({2})", rows.Count, domain, qtypeName);
                _lblInspectorSummaryDetail.Text = "Failures: " + string.Join(", ", failedNames.ToArray());
            }
            else if (divergentCount > 0)
            {
                _lblInspectorBadge.Text = "DIVERGENT";
                _lblInspectorSummaryTitle.Text = string.Format("{0} divergent resolver(s) detected for {1} ({2})", divergentCount, domain, qtypeName);
                string failedNote = failedCount > 0 ? (" | Failed: " + string.Join(", ", failedNames.ToArray())) : "";
                _lblInspectorSummaryDetail.Text = string.Format("Consensus ({0}): {1}  |  Divergent: {2}{3}",
                    successCount, consensusSample, string.Join(", ", divergentNames.ToArray()), failedNote);
            }
            else if (failedCount > 0)
            {
                _lblInspectorBadge.Text = "PARTIAL";
                _lblInspectorSummaryTitle.Text = string.Format("Consensus across {0}/{1} resolvers ({2} failed) for {3} ({4})",
                    successCount, rows.Count, failedCount, domain, qtypeName);
                _lblInspectorSummaryDetail.Text = string.Format("Answer: {0}  |  Failed: {1}",
                    consensusSample, string.Join(", ", failedNames.ToArray()));
            }
            else if (rows.Count == 1)
            {
                _lblInspectorBadge.Text = "CONSENSUS";
                _lblInspectorSummaryTitle.Text = string.Format("{0}: {1} ({2})", rows[0].ProviderName, domain, qtypeName);
                _lblInspectorSummaryDetail.Text = string.Format("Answer: {0}  |  TTL: {1} s  |  Latency: {2:F1} ms",
                    consensusSample, rows[0].MinTtlSeconds, rows[0].LatencyMs);
            }
            else
            {
                _lblInspectorBadge.Text = "CONSENSUS";
                _lblInspectorSummaryTitle.Text = string.Format("Full consensus ({0}/{0} agree) for {1} ({2})",
                    successCount, domain, qtypeName);
                _lblInspectorSummaryDetail.Text = "Consensus answer: " + consensusSample;
            }

            ApplyInspectorSummaryColors();
            _lblScanStatus.Text = string.Format("DNS Inspector: {0} ({1}) — {2} match, {3} divergent, {4} error.",
                domain, qtypeName, successCount, divergentCount, failedCount);
            LogEvent(string.Format("DNS Inspector {0} {1}: {2} match, {3} divergent, {4} error.",
                domain, qtypeName, successCount, divergentCount, failedCount));

            // Keep catalog reference used without warning
            if (catalog == null)
            {
                return;
            }
        }

        private void OnCopyInspectorResultsClick(object sender, EventArgs e)
        {
            if (_lastInspectorRows == null || _lastInspectorRows.Count == 0)
            {
                return;
            }
            string domain = DnsInspectorService.NormalizeDomain(_txtInspectorDomain.Text);
            string qtypeName = DnsInspectorService.FormatQTypeName(GetSelectedInspectorQType());

            StringBuilder sb = new StringBuilder();
            sb.AppendLine(string.Format("VernierDNS Inspector: {0} ({1})", domain, qtypeName));
            sb.AppendLine("Summary: " + _lblInspectorSummaryTitle.Text);
            sb.AppendLine("Detail: " + _lblInspectorSummaryDetail.Text);
            sb.AppendLine("Resolvers:");
            for (int i = 0; i < _lastInspectorRows.Count; i++)
            {
                DnsInspectionRow r = _lastInspectorRows[i];
                string div = !r.Success ? "Error" : (r.DivergesFromConsensus ? "DIVERGENT" : "Match");
                sb.AppendLine(string.Format("  {0} [{1} {2}] | {3:F1} ms | {4} | TTL {5}s | {6} | {7}",
                    r.ProviderName, r.Transport, r.Endpoint, r.LatencyMs, r.RCodeName, r.MinTtlSeconds, r.AnswersDisplay, div));
            }
            Clipboard.SetText(sb.ToString());
            _lblScanStatus.Text = "Copied DNS Inspector results to clipboard.";
        }

        private void OnRestoreDhcpClick(object sender, EventArgs e)
        {
            if (!_isAdmin)
            {
                ShowErrorBanner("Administrator privileges are required to restore DHCP DNS settings.", "Elevate");
                return;
            }
            if (_selectedAdapter == null)
            {
                ShowErrorBanner("No network adapter selected. Refresh adapters before restoring DHCP.", "RefreshAdapters");
                return;
            }
            DnsOperationResult op = NetworkDnsManager.RestoreDhcp(_selectedAdapter, GetEffectiveIpv6Setting());
            _lblScanStatus.Text = op.Message;
            LogEvent(op.Message);
            if (op.Success)
            {
                HideErrorBanner();
                LoadAdaptersAndState();
                RefreshListViewColors();
                if (_settings.NotifyOnFailover)
                {
                    ShowTrayNotification("VernierDNS", op.Message, ToolTipIcon.Info);
                }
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
            bool prevStartWithWindows = _settings.StartWithWindows;
            bool prevTaskEnabled = NetworkDnsManager.IsStartWithWindowsEnabled();
            using (SettingsDialog dlg = new SettingsDialog(_settings, _currentNetworkContext))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    SettingsStore.Save(_settings, null);
                    ApplySettingsToControls();
                    UpdateHeroDisplay();
                    RefreshNetworkContextAsync(_settings.PauseOnCaptivePortal);
                    if (!_isScanning)
                    {
                        if (_lastResults.Count == 0)
                        {
                            PopulateInitialRows();
                        }
                        else
                        {
                            RenderResults(_lastResults);
                        }
                    }

                    bool nowTaskEnabled = NetworkDnsManager.IsStartWithWindowsEnabled();
                    if (!_isAdmin && ((_settings.StartWithWindows && !nowTaskEnabled) ||
                        (prevStartWithWindows != _settings.StartWithWindows && nowTaskEnabled == prevTaskEnabled)))
                    {
                        ShowErrorBanner("Administrator privileges are required to update the Windows startup scheduled task.", "Elevate");
                    }

                    LogEvent("Settings and profiles saved.");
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

        private void OnRowMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_listResults.SelectedItems.Count == 0)
            {
                e.Cancel = true;
                return;
            }
            BenchmarkResult res = _listResults.SelectedItems[0].Tag as BenchmarkResult;
            bool hasProvider = res != null && res.Provider != null;
            bool isSynthetic = hasProvider && string.Equals(res.Provider.Id, "current-active", StringComparison.OrdinalIgnoreCase);

            _miSwitchRow.Enabled = hasProvider;
            _miPinFailover.Enabled = hasProvider && !isSynthetic;
            _miDisableProvider.Enabled = hasProvider && !isSynthetic;
            _miInspectWithResolver.Enabled = hasProvider;
            _miCopyIps.Enabled = hasProvider;
            _miBenchmarkSingle.Enabled = hasProvider && !_isScanning;
        }

        private void OnContextSwitchClick(object sender, EventArgs e)
        {
            SwitchSelectedRow();
        }

        private void OnContextPinFailoverClick(object sender, EventArgs e)
        {
            if (_listResults.SelectedItems.Count == 0)
            {
                return;
            }
            BenchmarkResult res = _listResults.SelectedItems[0].Tag as BenchmarkResult;
            if (res == null || res.Provider == null || string.IsNullOrEmpty(res.Provider.Id))
            {
                return;
            }
            string pid = res.Provider.Id.Trim();
            if (_settings.FailoverChainIds == null)
            {
                _settings.FailoverChainIds = new List<string>();
            }
            for (int i = _settings.FailoverChainIds.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_settings.FailoverChainIds[i], pid, StringComparison.OrdinalIgnoreCase))
                {
                    _settings.FailoverChainIds.RemoveAt(i);
                }
            }
            _settings.FailoverChainIds.Insert(0, pid);

            if (_settings.DisabledProviderIds != null)
            {
                for (int i = _settings.DisabledProviderIds.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(_settings.DisabledProviderIds[i], pid, StringComparison.OrdinalIgnoreCase))
                    {
                        _settings.DisabledProviderIds.RemoveAt(i);
                    }
                }
            }

            SettingsStore.Save(_settings, null);
            UpdatePolicyHint();
            UpdateHeroDisplay();
            _lblScanStatus.Text = string.Format("Pinned {0} to #1 in Failover Chain.", res.Provider.Name);
            LogEvent(string.Format("Pinned {0} ({1}) to #1 in Failover Chain.", res.Provider.Name, pid));
        }

        private void OnContextDisableProviderClick(object sender, EventArgs e)
        {
            if (_listResults.SelectedItems.Count == 0)
            {
                return;
            }
            BenchmarkResult res = _listResults.SelectedItems[0].Tag as BenchmarkResult;
            if (res == null || res.Provider == null || string.IsNullOrEmpty(res.Provider.Id))
            {
                return;
            }
            string pid = res.Provider.Id.Trim();
            if (string.Equals(pid, "current-active", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (_settings.DisabledProviderIds == null)
            {
                _settings.DisabledProviderIds = new List<string>();
            }
            bool exists = false;
            for (int i = 0; i < _settings.DisabledProviderIds.Count; i++)
            {
                if (string.Equals(_settings.DisabledProviderIds[i], pid, StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                    break;
                }
            }
            if (!exists)
            {
                _settings.DisabledProviderIds.Add(pid);
            }

            for (int i = _lastResults.Count - 1; i >= 0; i--)
            {
                if (_lastResults[i].Provider != null &&
                    string.Equals(_lastResults[i].Provider.Id, pid, StringComparison.OrdinalIgnoreCase))
                {
                    _lastResults.RemoveAt(i);
                }
            }

            SettingsStore.Save(_settings, null);
            UpdatePolicyHint();
            if (_lastResults.Count > 0)
            {
                RenderResults(_lastResults);
            }
            else
            {
                PopulateInitialRows();
            }
            _lblScanStatus.Text = string.Format("Excluded {0} from benchmark pool (re-enable in Settings & Profiles).", res.Provider.Name);
            LogEvent(string.Format("Disabled/excluded provider {0} ({1}).", res.Provider.Name, pid));
        }

        private void OnContextInspectWithResolverClick(object sender, EventArgs e)
        {
            if (_listResults.SelectedItems.Count == 0)
            {
                return;
            }
            BenchmarkResult res = _listResults.SelectedItems[0].Tag as BenchmarkResult;
            if (res == null || res.Provider == null)
            {
                return;
            }

            _inspectorTargetProvider = res.Provider;
            string resolverScopeText = "Resolver: " + res.Provider.Name;
            if (_cmbInspectorScope.Items.Count > 3)
            {
                _cmbInspectorScope.Items[3] = resolverScopeText;
            }
            else
            {
                _cmbInspectorScope.Items.Add(resolverScopeText);
            }
            _cmbInspectorScope.SelectedIndex = 3;

            SwitchActiveView("Inspector");
            if (!_isInspecting)
            {
                OnRunLookupClick(this, EventArgs.Empty);
            }
        }

        private void SwitchSelectedRow()
        {
            if (_listResults.SelectedItems.Count == 0)
            {
                return;
            }
            if (!_isAdmin)
            {
                ShowErrorBanner("Administrator privileges are required to switch DNS settings.", "Elevate");
                return;
            }
            if (_selectedAdapter == null)
            {
                ShowErrorBanner("No network adapter selected. Refresh adapters before switching DNS.", "RefreshAdapters");
                return;
            }
            BenchmarkResult res = _listResults.SelectedItems[0].Tag as BenchmarkResult;
            if (res == null || res.Provider == null)
            {
                return;
            }
            DnsOperationResult op = NetworkDnsManager.ApplyDns(
                _selectedAdapter, res.Provider, GetEffectiveDohSetting(), GetEffectiveIpv6Setting());
            _lblScanStatus.Text = op.Message;
            LogEvent(op.Message);
            if (op.Success)
            {
                HideErrorBanner();
                LoadAdaptersAndState();
                RefreshListViewColors();
                if (_settings.NotifyOnFailover)
                {
                    ShowTrayNotification("VernierDNS Switched DNS", op.Message, ToolTipIcon.Info);
                }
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
            BenchmarkResult updated = await DnsWireBenchmark.BenchmarkProviderAsync(
                res.Provider, _settings.Benchmark, _settings.Scoring, CancellationToken.None);

            if (IsDisposed || _isExiting)
            {
                return;
            }

            bool found = false;
            for (int i = 0; i < _lastResults.Count; i++)
            {
                if (_lastResults[i].Provider.Id == updated.Provider.Id)
                {
                    _lastResults[i] = updated;
                    found = true;
                    break;
                }
            }
            if (!found && _lastResults.Count > 0)
            {
                _lastResults.Add(updated);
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

        private void ShowTrayNotification(string title, string message, ToolTipIcon icon)
        {
            if (_trayIcon != null && _trayIcon.Visible)
            {
                _trayIcon.ShowBalloonTip(3000, title, message, icon);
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
                    "VernierDNS continues monitoring DNS performance from the system tray.", ToolTipIcon.Info);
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
                if (_inspectorCts != null) _inspectorCts.Cancel();
                if (_contextCts != null) _contextCts.Cancel();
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

            // Custom latency bar in Column 4 (UDP Median)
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
            else if (col == 5)
            {
                font = _fontMono;
                fg = (text == "--" || text == "-") ? DarkTheme.TextMuted : DarkTheme.TextSecondary;
            }
            else if (col == 6 || col == 7 || col == 9)
            {
                fg = DarkTheme.TextPrimary;
                font = _fontMono;
            }
            else if (col == 8)
            {
                font = _fontStatus;
                if (text == "Verified") fg = DarkTheme.Success;
                else if (text == "Fail") fg = DarkTheme.Danger;
                else fg = DarkTheme.TextMuted;
            }
            else if (col == 10)
            {
                font = _fontStatus;
                if (text == "ACTIVE" || text == "OK") fg = DarkTheme.Success;
                else if (text.IndexOf("HIJACK", StringComparison.Ordinal) >= 0 || text == "TIMEOUT" ||
                         text == "SERVFAIL" || text == "REFUSED" || text == "FORMERR") fg = DarkTheme.Danger;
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

        private void OnDrawInspectorSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            DnsInspectionRow row = e.Item.Tag as DnsInspectionRow;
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

            if (col == 0 && row != null)
            {
                string brandKey = !string.IsNullOrEmpty(row.ProviderId) ? row.ProviderId : "default";
                if (brandKey.IndexOf("cloudflare", StringComparison.OrdinalIgnoreCase) >= 0) brandKey = "cloudflare";
                else if (brandKey.IndexOf("google", StringComparison.OrdinalIgnoreCase) >= 0) brandKey = "google";
                else if (brandKey.IndexOf("quad9", StringComparison.OrdinalIgnoreCase) >= 0) brandKey = "quad9";
                else if (brandKey.IndexOf("opendns", StringComparison.OrdinalIgnoreCase) >= 0) brandKey = "opendns";
                else if (brandKey.IndexOf("adguard", StringComparison.OrdinalIgnoreCase) >= 0) brandKey = "adguard";
                else if (brandKey.IndexOf("controld", StringComparison.OrdinalIgnoreCase) >= 0) brandKey = "controld";
                else if (brandKey.IndexOf("mullvad", StringComparison.OrdinalIgnoreCase) >= 0) brandKey = "mullvad";
                else if (brandKey.IndexOf("nextdns", StringComparison.OrdinalIgnoreCase) >= 0) brandKey = "nextdns";
                else if (brandKey.IndexOf("cleanbrowsing", StringComparison.OrdinalIgnoreCase) >= 0) brandKey = "cleanbrowsing";
                else if (brandKey.IndexOf("custom-", StringComparison.OrdinalIgnoreCase) >= 0) brandKey = "custom";
                else if (brandKey == "current-active") brandKey = "current-active";

                Bitmap iconBmp = ProviderIconRenderer.GetIconByBrandKey(brandKey, 22);
                int iconY = e.Bounds.Y + Math.Max(0, (e.Bounds.Height - 22) / 2);
                e.Graphics.DrawImage(iconBmp, e.Bounds.X + 8, iconY, 22, 22);

                Rectangle nameRect = new Rectangle(e.Bounds.X + 36, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 42), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, text, _fontBold, nameRect, DarkTheme.TextPrimary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                return;
            }

            Color fg = DarkTheme.TextPrimary;
            Font font = _fontBase;

            if (col == 1)
            {
                fg = DarkTheme.TextSecondary;
                font = _fontMono;
            }
            else if (col == 2)
            {
                font = _fontMonoBold;
                if (row == null || (!row.Success && row.LatencyMs <= 0.0)) fg = DarkTheme.TextMuted;
                else if (row.LatencyMs >= 110.0) fg = DarkTheme.Danger;
                else if (row.LatencyMs >= 65.0) fg = DarkTheme.Warning;
                else if (row.LatencyMs >= 30.0) fg = DarkTheme.AccentTextOnSurface;
                else fg = DarkTheme.Success;
            }
            else if (col == 3)
            {
                font = _fontStatus;
                if (text == "NOERROR") fg = DarkTheme.Success;
                else if (text == "NXDOMAIN") fg = DarkTheme.Warning;
                else fg = DarkTheme.Danger;
            }
            else if (col == 4)
            {
                fg = text == "--" ? DarkTheme.TextMuted : DarkTheme.TextSecondary;
                font = _fontMono;
            }
            else if (col == 5)
            {
                font = _fontMono;
                if (row != null && !row.Success) fg = DarkTheme.DangerTextOnBanner;
                else if (row != null && row.DivergesFromConsensus) fg = DarkTheme.Warning;
                else fg = DarkTheme.TextPrimary;
            }
            else if (col == 6)
            {
                font = _fontStatus;
                if (text == "Match") fg = DarkTheme.Success;
                else if (text == "DIVERGENT" || text == "Error") fg = DarkTheme.Danger;
                else fg = DarkTheme.TextMuted;
            }

            Rectangle rect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 16), e.Bounds.Height);
            TextFormatFlags align = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            HorizontalAlignment hAlign = _listInspector.Columns[col].TextAlign;
            if (hAlign == HorizontalAlignment.Right) align |= TextFormatFlags.Right;
            else if (hAlign == HorizontalAlignment.Center) align |= TextFormatFlags.HorizontalCenter;
            else align |= TextFormatFlags.Left;

            TextRenderer.DrawText(e.Graphics, text, font, rect, fg, align);
        }
    }
}
