using System.Drawing;
using System.Diagnostics;
using System.Text.Json;
using System.Windows.Forms;
using TarkovEsp.Esp;
using TarkovEsp.Game;
using TarkovEsp.Mem;
using TarkovEsp.Offsets;
using TarkovEsp.Render;

namespace TarkovEsp;

public sealed class LauncherForm : Form
{
    // ── palette ───────────────────────────────────────────────────────────────
    private static readonly Color BgDeep      = Color.FromArgb(10,  10,  10);
    private static readonly Color BgPanel     = Color.FromArgb(18,  18,  18);
    private static readonly Color BgHighlight = Color.FromArgb(30,  30,  30);
    private static readonly Color Accent      = Color.FromArgb(0,   200, 100);
    private static readonly Color TextPrimary = Color.FromArgb(240, 240, 240);
    private static readonly Color TextMuted   = Color.FromArgb(120, 120, 120);
    private static readonly Color BorderColor = Color.FromArgb(45,  45,  45);

    // ── layout constants ──────────────────────────────────────────────────────
    private const int FormW     = 420;
    private const int FormH     = 540;
    private const int TitleH    = 36;
    private const int SidebarW  = 115;
    private const int BottomH   = 52;
    private const int LogH      = 90;

    // ── controls ──────────────────────────────────────────────────────────────
    private readonly Panel       _titleBar;
    private readonly Label       _titleLabel;
    private readonly Button      _closeBtn;
    private readonly Panel       _sidebar;
    private readonly Panel       _content;
    private readonly RichTextBox _logBox;
    private readonly Button      _actionBtn;   // Load → Stop
    private readonly Label       _statusLabel;

    // tab panels
    private readonly Panel _visualPanel;
    private readonly Panel _aimPanel;
    private readonly Panel _worldPanel;

    // visual tab controls
    private readonly CheckBox _boxToggle;

    // drag support
    private Point _dragStart;
    private bool  _dragging;

    // runtime state
    private ProcessMemory? _procMem;
    private EspLoop?       _espLoop;
    private OverlayWindow? _overlay;
    private D2DContext?    _d2d;
    private Painter?       _painter;
    private bool           _running;
    private bool            _showWhenLoaded;
    private AppConfig?      _runtimeConfig;
    private readonly System.Windows.Forms.Timer _gameTimer;
    private string          _targetProcessName = "EscapeFromTarkov";
    private int              _detectedPid;

    // ── paths ─────────────────────────────────────────────────────────────────
    private static readonly string RepoRoot   = FindRepoRoot();
    private static readonly string OffsetFile = Path.Combine(RepoRoot, "data", "offsets.json");
    private static readonly string ConfigFile = Path.Combine(RepoRoot, "data", "config.json");
    private static readonly string HashFile   = Path.Combine(RepoRoot, "data", "buildhash.txt");

    public event EventHandler? LoadCompleted;
    public event Action<string>? LoadFailed;
    public event EventHandler? RuntimeStopped;
    public bool IsRunning => _running;

    public LauncherForm()
    {
        // ── form ──────────────────────────────────────────────────────────────
        Text            = "TarkovEsp";
        Size            = new Size(FormW, FormH);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition   = FormStartPosition.CenterScreen;
        BackColor       = BgDeep;
        ForeColor       = TextPrimary;
        TopMost         = false;
        Font            = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);

        // ── title bar ─────────────────────────────────────────────────────────
        _titleBar = new Panel
        {
            Bounds    = new Rectangle(0, 0, FormW, TitleH),
            BackColor = BgPanel,
        };

        _titleLabel = new Label
        {
            Text      = "TARKOV ESP",
            ForeColor = Accent,
            Font      = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point),
            AutoSize  = false,
            Bounds    = new Rectangle(14, 0, 200, TitleH),
            TextAlign = ContentAlignment.MiddleLeft,
        };

        _closeBtn = MakeButton("×", FormW - 36, 0, 36, TitleH);
        _closeBtn.Font      = new Font("Segoe UI", 13f, FontStyle.Regular, GraphicsUnit.Point);
        _closeBtn.ForeColor = TextMuted;
        _closeBtn.Click    += (_, _) => CloseApp();

        _titleBar.Controls.AddRange(new Control[] { _titleLabel, _closeBtn });

        // drag on title bar
        _titleBar.MouseDown += (_, e) => { _dragging = true;  _dragStart = e.Location; };
        _titleBar.MouseMove += (_, e) =>
        {
            if (!_dragging) return;
            var s = PointToScreen(new Point(0, 0));
            Location = new Point(s.X + e.X - _dragStart.X, s.Y + e.Y - _dragStart.Y);
        };
        _titleBar.MouseUp   += (_, _) => _dragging = false;
        _titleLabel.MouseDown += (_, e) => { _dragging = true;  _dragStart = _titleBar.PointToClient(PointToScreen(e.Location)); };
        _titleLabel.MouseMove += (_, e) =>
        {
            if (!_dragging) return;
            var abs = _titleLabel.PointToScreen(e.Location);
            var s   = PointToScreen(new Point(0, 0));
            Location = new Point(abs.X - _dragStart.X, abs.Y - _dragStart.Y);
        };
        _titleLabel.MouseUp += (_, _) => _dragging = false;

        // ── sidebar ───────────────────────────────────────────────────────────
        int contentH = FormH - TitleH - BottomH;

        _sidebar = new Panel
        {
            Bounds    = new Rectangle(0, TitleH, SidebarW, contentH),
            BackColor = BgPanel,
        };

        var tabVisual = MakeTabButton("VISUAL",     0);
        var tabAim    = MakeTabButton("AIM ASSIST", 1);
        var tabWorld  = MakeTabButton("WORLD ESP",  2);

        tabVisual.BackColor = BgHighlight;   // active by default

        tabVisual.Click += (_, _) => ActivateTab(tabVisual, _visualPanel!, new[] { tabAim, tabWorld }, new Panel?[] { _aimPanel, _worldPanel });
        tabAim.Click    += (_, _) => ActivateTab(tabAim,    _aimPanel!,    new[] { tabVisual, tabWorld }, new Panel?[] { _visualPanel, _worldPanel });
        tabWorld.Click  += (_, _) => ActivateTab(tabWorld,  _worldPanel!,  new[] { tabVisual, tabAim },   new Panel?[] { _visualPanel, _aimPanel });

        _sidebar.Controls.AddRange(new Control[] { tabVisual, tabAim, tabWorld });

        // ── content area ──────────────────────────────────────────────────────
        int contentX = SidebarW + 1;   // +1 for border line
        int contentW = FormW - SidebarW - 1;

        _content = new Panel
        {
            Bounds    = new Rectangle(contentX, TitleH, contentW, contentH - LogH),
            BackColor = BgDeep,
        };

        // ── log box ───────────────────────────────────────────────────────────
        _logBox = new RichTextBox
        {
            Bounds         = new Rectangle(contentX, TitleH + contentH - LogH, contentW, LogH),
            BackColor      = Color.FromArgb(8, 8, 8),
            ForeColor      = Color.FromArgb(0, 200, 80),
            Font           = new Font("Consolas", 7.5f, FontStyle.Regular, GraphicsUnit.Point),
            ReadOnly       = true,
            BorderStyle    = BorderStyle.None,
            ScrollBars     = RichTextBoxScrollBars.Vertical,
            WordWrap       = false,
        };

        // ── tab panels ────────────────────────────────────────────────────────
        var panelBounds = new Rectangle(0, 0, contentW, contentH - LogH);

        _visualPanel = BuildVisualPanel(panelBounds);
        _aimPanel    = BuildComingSoonPanel(panelBounds, "AIM ASSIST");
        _worldPanel  = BuildComingSoonPanel(panelBounds, "WORLD ESP");

        _aimPanel.Visible   = false;
        _worldPanel.Visible = false;

        _content.Controls.AddRange(new Control[] { _visualPanel, _aimPanel, _worldPanel });

        // ── bottom bar ────────────────────────────────────────────────────────
        var bottomBar = new Panel
        {
            Bounds    = new Rectangle(0, FormH - BottomH, FormW, BottomH),
            BackColor = BgPanel,
        };

        _actionBtn = MakeButton("LOAD", 14, 10, 90, 32);
        _actionBtn.BackColor = BgHighlight;
        _actionBtn.ForeColor = TextMuted;
        _actionBtn.Enabled   = false;
        _actionBtn.Font      = new Font("Segoe UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
        _actionBtn.Click    += OnActionClicked;

        _statusLabel = new Label
        {
            Text      = "Waiting for Escape from Tarkov...",
            ForeColor = TextMuted,
            AutoSize  = false,
            Bounds    = new Rectangle(120, 10, FormW - 134, 32),
            TextAlign = ContentAlignment.MiddleLeft,
        };

        bottomBar.Controls.AddRange(new Control[] { _actionBtn, _statusLabel });

        // ── border lines ──────────────────────────────────────────────────────
        Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            // sidebar right edge
            e.Graphics.DrawLine(pen, SidebarW, TitleH, SidebarW, FormH - BottomH);
            // title bottom
            e.Graphics.DrawLine(pen, 0, TitleH, FormW, TitleH);
            // bottom bar top
            e.Graphics.DrawLine(pen, 0, FormH - BottomH, FormW, FormH - BottomH);
            // log box top
            e.Graphics.DrawLine(pen, contentX, TitleH + contentH - LogH, FormW, TitleH + contentH - LogH);
            // outer border
            e.Graphics.DrawRectangle(pen, 0, 0, FormW - 1, FormH - 1);
        };

        // ── visual tab checkbox wiring ────────────────────────────────────────
        _boxToggle = FindControl<CheckBox>(_visualPanel, "boxToggle")
                     ?? throw new InvalidOperationException("Visual panel is missing boxToggle.");
        _boxToggle.CheckedChanged += (_, _) =>
        {
            if (_runtimeConfig is null) return;
            _runtimeConfig.Features.Box = _boxToggle.Checked;
            try
            {
                File.WriteAllText(ConfigFile, JsonSerializer.Serialize(_runtimeConfig,
                    new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex) { LogErr($"Could not save config.json: {ex.Message}"); }
        };

        // ── assemble ──────────────────────────────────────────────────────────
        Controls.AddRange(new Control[]
        {
            _titleBar, _sidebar, _content, _logBox, bottomBar
        });

        _targetProcessName = ReadConfiguredProcessName();
        _gameTimer = new System.Windows.Forms.Timer { Interval = 500 };
        _gameTimer.Tick += (_, _) => RefreshGameState();
        _gameTimer.Start();
        RefreshGameState();
    }

    // ── tab panels ────────────────────────────────────────────────────────────

    private Panel BuildVisualPanel(Rectangle bounds)
    {
        var panel = new Panel { Bounds = bounds, BackColor = BgDeep };

        var header = new Label
        {
            Text      = "VISUAL",
            ForeColor = Accent,
            Font      = new Font("Segoe UI", 8.5f, FontStyle.Bold, GraphicsUnit.Point),
            AutoSize  = false,
            Bounds    = new Rectangle(14, 14, 160, 20),
        };

        var sep = new Panel
        {
            Bounds    = new Rectangle(14, 36, bounds.Width - 28, 1),
            BackColor = BorderColor,
        };

        // Box ESP toggle row
        var rowBox = new Panel
        {
            Bounds    = new Rectangle(14, 48, bounds.Width - 28, 32),
            BackColor = BgPanel,
        };

        var rowLabel = new Label
        {
            Text      = "Box ESP",
            ForeColor = TextPrimary,
            AutoSize  = false,
            Bounds    = new Rectangle(10, 0, 120, 32),
            TextAlign = ContentAlignment.MiddleLeft,
        };

        var toggle = new CheckBox
        {
            Name        = "boxToggle",
            Checked     = true,
            AutoSize    = false,
            Bounds      = new Rectangle(rowBox.Width - 50, 6, 36, 20),
            Appearance  = Appearance.Button,
            Text        = "",
            BackColor   = Accent,
            FlatStyle   = FlatStyle.Flat,
        };
        toggle.FlatAppearance.BorderColor = BorderColor;
        toggle.CheckedChanged += (_, _) =>
            toggle.BackColor = toggle.Checked ? Accent : BgHighlight;

        rowBox.Controls.AddRange(new Control[] { rowLabel, toggle });
        panel.Controls.AddRange(new Control[] { header, sep, rowBox });
        return panel;
    }

    private static Panel BuildComingSoonPanel(Rectangle bounds, string tabName)
    {
        var panel = new Panel { Bounds = bounds, BackColor = Color.FromArgb(10, 10, 10) };
        var lbl   = new Label
        {
            Text      = $"{tabName}\nComing Soon",
            ForeColor = Color.FromArgb(60, 60, 60),
            Font      = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point),
            AutoSize  = false,
            Bounds    = bounds,
            TextAlign = ContentAlignment.MiddleCenter,
        };
        panel.Controls.Add(lbl);
        return panel;
    }

    // ── tab switching ─────────────────────────────────────────────────────────

    private static void ActivateTab(Button active, Panel show, Button[] others, Panel?[] hide)
    {
        active.BackColor = Color.FromArgb(30, 30, 30);
        show.Visible     = true;
        show.BringToFront();
        foreach (var b in others) b.BackColor = Color.FromArgb(18, 18, 18);
        foreach (var p in hide)   if (p != null) p.Visible = false;
    }

    // ── load / stop ───────────────────────────────────────────────────────────

    private void OnActionClicked(object? sender, EventArgs e)
    {
        if (!_running) DoLoad();
        else           DoStop();
    }

    private void DoLoad()
    {
        if (_detectedPid == 0)
        {
            MessageBox.Show(
                $"Start {_targetProcessName} first.",
                "Game not running",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        Log("Loading…");
        _actionBtn.Enabled = false;

        Task.Run(() =>
        {
            var stage = "configuration";
            try
            {
                var cfg = ReadConfig();
                if (cfg is null)
                    throw new InvalidOperationException("Failed to read config.json.");
                _runtimeConfig = cfg;
                Invoke(() => _boxToggle.Checked = cfg.Features.Box);

                stage = "offset loading";
                var offsets = OffsetLoader.Load(OffsetFile);
                Log("Offsets loaded.");

                stage = "process attach";
                _procMem = new ProcessMemory(cfg.Process, cfg.Module);
                Log($"Attached  PID={_procMem.Pid}  Base=0x{_procMem.ModuleBase:X}");
                stage = "build validation";
                BuildGuard.Check(_procMem.ModulePath, HashFile, Log);

                stage = "GameObjectManager scan";
                var gomResolver = new GomResolver(_procMem, offsets);
                Log("Scanning for GOM…");
                var sw = System.Diagnostics.Stopwatch.StartNew();
                if (gomResolver.Resolve() == 0)
                    throw new InvalidOperationException("GOM not found.");
                sw.Stop();
                Log($"GOM found ({sw.ElapsedMilliseconds} ms)");

                var entityReader = new EntityReader(_procMem, offsets);
                var cameraReader = new CameraReader(_procMem, offsets);

                // overlay + D2D must be created on the UI thread or a dedicated STA thread
                OverlayWindow? overlay = null;
                D2DContext?    d2d     = null;
                Painter?       painter = null;

                stage = "overlay initialization";
                Invoke(() =>
                {
                    overlay = new OverlayWindow();
                    d2d     = new D2DContext(overlay.Handle, overlay.Width, overlay.Height);
                    painter = new Painter(d2d.DeviceContext, cfg);
                });

                _overlay = overlay!;
                _d2d     = d2d!;
                _painter = painter!;

                stage = "runtime startup";
                _espLoop = new EspLoop(
                    _procMem, offsets, gomResolver,
                    entityReader, cameraReader,
                    _d2d, _painter, _overlay, cfg, Log);
                _espLoop.Start();

                _running = true;

                Invoke(() =>
                {
                    _actionBtn.Text      = "STOP";
                    _actionBtn.BackColor = Color.FromArgb(180, 40, 40);
                    _actionBtn.ForeColor = Color.White;
                    _actionBtn.Enabled   = true;
                    _statusLabel.Text    = $"Running — PID {_procMem.Pid}";
                    _statusLabel.ForeColor = Accent;
                    _overlay?.SetVisible(IsTargetForeground(_procMem.Pid));
                    if (_showWhenLoaded)
                    {
                        Show();
                        Activate();
                    }
                    else
                    {
                        Hide();
                    }

                    LoadCompleted?.Invoke(this, EventArgs.Empty);
                });
            }
            catch (Exception ex)
            {
                var error = ex.GetBaseException().Message;
                LogErr($"Load failed during {stage}: {error}", ex);
                DisposeRuntime();
                Invoke(() =>
                {
                    _actionBtn.Text      = "LOAD";
                    _actionBtn.BackColor = Accent;
                    _actionBtn.ForeColor = Color.Black;
                    _actionBtn.Enabled   = _detectedPid != 0;
                    _statusLabel.Text    = _detectedPid != 0
                        ? "Game detected — ready to load"
                        : $"Start {_targetProcessName} first";
                    LoadFailed?.Invoke(error);
                });
            }
        });
    }

    public void StartFromLoader()
    {
        _showWhenLoaded = true;
        DoLoad();
    }

    private void DoStop()
    {
        var wasRunning = _running;
        DisposeRuntime();
        _running = false;

        if (_showWhenLoaded && wasRunning)
        {
            Hide();
            RuntimeStopped?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            Show();
            Activate();
        }

        _actionBtn.Text       = "LOAD";
        _actionBtn.BackColor  = Accent;
        _actionBtn.ForeColor  = Color.Black;
        _statusLabel.Text     = "Stopped";
        _statusLabel.ForeColor = TextMuted;
        Log("Stopped.");
    }

    private void DisposeRuntime()
    {
        _espLoop?.Dispose();  _espLoop  = null;
        _painter?.Dispose();  _painter  = null;
        _d2d?.Dispose();      _d2d      = null;
        _overlay?.Dispose();  _overlay  = null;
        _procMem?.Dispose();  _procMem  = null;
        _runtimeConfig = null;
    }

    private void CloseApp()
    {
        _gameTimer.Stop();
        if (_running) DoStop();
        Application.Exit();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private void Log(string msg)
    {
        var line = $"[{DateTime.UtcNow:HH:mm:ss}] {msg}";
        AppLogger.Info("Launcher", msg);

        if (IsDisposed || Disposing) return;
        try
        {
            if (InvokeRequired) Invoke(() => AppendLog(line));
            else AppendLog(line);
        }
        catch
        {
            // The form may be closing while a reader thread reports an error.
        }
    }

    private void LogErr(string msg, Exception? exception = null)
    {
        AppLogger.Error("Launcher", msg, exception);
        AppendUiLog($"ERR: {msg}");
    }

    private void AppendUiLog(string line)
    {
        if (IsDisposed || Disposing) return;
        try
        {
            if (InvokeRequired) Invoke(() => AppendLog(line));
            else AppendLog(line);
        }
        catch { /* The form may close while another thread logs. */ }
    }

    private void AppendLog(string line)
    {
        _logBox.AppendText(line + "\n");
        _logBox.ScrollToCaret();
    }

    private AppConfig? ReadConfig()
    {
        try
        {
            var json = File.ReadAllText(ConfigFile);
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return JsonSerializer.Deserialize<AppConfig>(json, opts);
        }
        catch (Exception ex)
        {
            LogErr($"config.json: {ex.Message}");
            return null;
        }
    }

    private string ReadConfiguredProcessName()
    {
        try
        {
            var json = File.ReadAllText(ConfigFile);
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var cfg = JsonSerializer.Deserialize<AppConfig>(json, opts);
            return string.IsNullOrWhiteSpace(cfg?.Process)
                ? "EscapeFromTarkov"
                : cfg.Process;
        }
        catch
        {
            return "EscapeFromTarkov";
        }
    }

    private void RefreshGameState()
    {
        _detectedPid = FindTargetPid();

        if (!_running)
        {
            var detected = _detectedPid != 0;
            _actionBtn.Enabled   = detected;
            _actionBtn.BackColor = detected ? Accent : BgHighlight;
            _actionBtn.ForeColor = detected ? Color.Black : TextMuted;
            _statusLabel.Text    = detected
                ? $"Game detected — PID {_detectedPid}; ready to load"
                : $"Start {_targetProcessName} first";
            _statusLabel.ForeColor = detected ? Accent : TextMuted;
            return;
        }

        if (_procMem is null || _detectedPid != _procMem.Pid)
        {
            Log("Game process closed or restarted; stopping ESP.");
            DoStop();
            return;
        }

        var focused = IsTargetForeground(_procMem.Pid);
        _overlay?.SetVisible(focused);
        _statusLabel.Text = focused
            ? "ESP active — game focused"
            : "ESP hidden — game is not focused";
        _statusLabel.ForeColor = focused ? Accent : TextMuted;
    }

    private int FindTargetPid()
    {
        try
        {
            foreach (var process in Process.GetProcessesByName(_targetProcessName))
            {
                using (process)
                    return process.Id;
            }
        }
        catch
        {
            // The next timer tick will retry detection.
        }

        return 0;
    }

    private static bool IsTargetForeground(int pid)
    {
        var hwnd = Native.GetForegroundWindow();
        if (hwnd == 0) return false;

        Native.GetWindowThreadProcessId(hwnd, out var foregroundPid);
        return foregroundPid == (uint)pid;
    }

    private static string FindRepoRoot()
    {
        var candidates = new[]
        {
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory(),
        };

        foreach (var candidate in candidates)
        {
            var directory = new DirectoryInfo(Path.GetFullPath(candidate));
            while (directory is not null)
            {
                var dataDir = Path.Combine(directory.FullName, "data");
                if (File.Exists(Path.Combine(dataDir, "config.json")) &&
                    File.Exists(Path.Combine(dataDir, "offsets.json")))
                    return directory.FullName;

                directory = directory.Parent;
            }
        }

        // The Release package copies data beside the executable, so this is a
        // useful fallback even when the files are being created for the first time.
        return AppContext.BaseDirectory;
    }

    private Button MakeTabButton(string text, int index)
    {
        const int h = 38;
        var btn = new Button
        {
            Text      = text,
            ForeColor = TextMuted,
            BackColor = BgPanel,
            FlatStyle = FlatStyle.Flat,
            AutoSize  = false,
            Bounds    = new Rectangle(0, index * h, SidebarW, h),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding   = new Padding(10, 0, 0, 0),
            Font      = new Font("Segoe UI", 8f, FontStyle.Regular, GraphicsUnit.Point),
        };
        btn.FlatAppearance.BorderSize  = 0;
        btn.FlatAppearance.BorderColor = BorderColor;
        return btn;
    }

    private static Button MakeButton(string text, int x, int y, int w, int h)
    {
        var btn = new Button
        {
            Text      = text,
            ForeColor = TextPrimary,
            BackColor = BgPanel,
            FlatStyle = FlatStyle.Flat,
            AutoSize  = false,
            Bounds    = new Rectangle(x, y, w, h),
            TextAlign = ContentAlignment.MiddleCenter,
        };
        btn.FlatAppearance.BorderColor = BorderColor;
        btn.FlatAppearance.BorderSize  = 1;
        return btn;
    }

    private static T? FindControl<T>(Control parent, string name) where T : Control
    {
        foreach (Control child in parent.Controls)
        {
            if (child.Name == name && child is T match)
                return match;

            var nested = FindControl<T>(child, name);
            if (nested is not null)
                return nested;
        }

        return null;
    }
}
