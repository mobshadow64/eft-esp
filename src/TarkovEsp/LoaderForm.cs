using System.Diagnostics;
using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;

namespace TarkovEsp;

/// <summary>
/// Small bootstrap window. It does not create the overlay or attach to EFT;
/// it only waits for the configured game process and starts the feature window.
/// </summary>
public sealed class LoaderForm : Form
{
    private static readonly Color BgDeep      = Color.FromArgb(10, 10, 10);
    private static readonly Color BgPanel     = Color.FromArgb(18, 18, 18);
    private static readonly Color BgHighlight = Color.FromArgb(30, 30, 30);
    private static readonly Color Accent      = Color.FromArgb(0, 200, 100);
    private static readonly Color TextPrimary = Color.FromArgb(240, 240, 240);
    private static readonly Color TextMuted   = Color.FromArgb(120, 120, 120);
    private static readonly Color BorderColor = Color.FromArgb(45, 45, 45);

    private const int FormW = 420;
    private const int FormH = 520;

    private readonly Button _closeButton;
    private readonly Button _startButton;
    private readonly Label  _statusLabel;
    private readonly Label  _processStatus;
    private readonly Label  _softwareStatus;
    private readonly System.Windows.Forms.Timer _gameTimer;

    private readonly string _targetProcessName;
    private int _gamePid;
    private Point _dragStart;
    private bool _dragging;
    private LauncherForm? _featureForm;

    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string ConfigFile = Path.Combine(RepoRoot, "data", "config.json");

    public LoaderForm()
    {
        _targetProcessName = ReadConfiguredProcessName();

        Text            = "TarkovEsp Loader";
        Size            = new Size(FormW, FormH);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition   = FormStartPosition.CenterScreen;
        BackColor       = BgDeep;
        ForeColor       = TextPrimary;
        Font            = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);

        var titleBar = new Panel
        {
            Bounds    = new Rectangle(0, 0, FormW, 42),
            BackColor = BgPanel,
        };

        var title = new Label
        {
            Text      = "TARKOV ESP",
            ForeColor = Accent,
            Font      = new Font("Segoe UI", 11f, FontStyle.Bold, GraphicsUnit.Point),
            Bounds    = new Rectangle(18, 0, 250, 42),
            AutoSize  = false,
            TextAlign = ContentAlignment.MiddleLeft,
        };

        _closeButton = MakeButton("×", FormW - 42, 0, 42, 42);
        _closeButton.Font = new Font("Segoe UI", 14f, FontStyle.Regular, GraphicsUnit.Point);
        _closeButton.ForeColor = TextMuted;
        _closeButton.Click += (_, _) => CloseApp();
        titleBar.Controls.AddRange(new Control[] { title, _closeButton });

        titleBar.MouseDown += BeginDrag;
        titleBar.MouseMove += ContinueDrag;
        titleBar.MouseUp += EndDrag;
        title.MouseDown += BeginDrag;
        title.MouseMove += ContinueDrag;
        title.MouseUp += EndDrag;

        var brand = new Label
        {
            Text      = "TARKOV ESP",
            ForeColor = TextPrimary,
            Font      = new Font("Segoe UI", 22f, FontStyle.Bold, GraphicsUnit.Point),
            Bounds    = new Rectangle(0, 82, FormW, 42),
            AutoSize  = false,
            TextAlign = ContentAlignment.MiddleCenter,
        };

        var subtitle = new Label
        {
            Text      = "External · ESP",
            ForeColor = TextMuted,
            Bounds    = new Rectangle(0, 125, FormW, 24),
            AutoSize  = false,
            TextAlign = ContentAlignment.MiddleCenter,
        };

        var separator = new Panel
        {
            Bounds    = new Rectangle(34, 164, FormW - 68, 1),
            BackColor = BorderColor,
        };

        _statusLabel = new Label
        {
            Text      = $"Start {_targetProcessName} first",
            ForeColor = Color.FromArgb(235, 110, 110),
            Bounds    = new Rectangle(25, 194, FormW - 50, 34),
            AutoSize  = false,
            TextAlign = ContentAlignment.MiddleCenter,
        };

        var statusPanel = new Panel
        {
            Bounds    = new Rectangle(34, 258, FormW - 68, 82),
            BackColor = BgPanel,
        };
        statusPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, statusPanel.Width - 1, statusPanel.Height - 1);
            e.Graphics.DrawLine(pen, statusPanel.Width / 2, 16, statusPanel.Width / 2, statusPanel.Height - 16);
        };

        var processCaption = MakeCaption("Process status", 18, 12);
        _processStatus = MakeValue("Waiting", 18, 36);
        var softwareCaption = MakeCaption("Software status", statusPanel.Width / 2 + 18, 12);
        _softwareStatus = MakeValue("Ready", statusPanel.Width / 2 + 18, 36);
        statusPanel.Controls.AddRange(new Control[]
        {
            processCaption, _processStatus, softwareCaption, _softwareStatus,
        });

        _startButton = MakeButton("START OVERLAY", 34, 382, FormW - 68, 44);
        _startButton.BackColor = BgHighlight;
        _startButton.ForeColor = TextMuted;
        _startButton.Enabled = false;
        _startButton.Click += (_, _) => StartOverlay();

        var footer = new Label
        {
            Text      = "TarkovEsp  •  x64",
            ForeColor = TextMuted,
            Bounds    = new Rectangle(0, FormH - 40, FormW, 24),
            AutoSize  = false,
            TextAlign = ContentAlignment.MiddleCenter,
        };

        Controls.AddRange(new Control[]
        {
            titleBar, brand, subtitle, separator, _statusLabel,
            statusPanel, _startButton, footer,
        });

        Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, FormW - 1, FormH - 1);
        };

        _gameTimer = new System.Windows.Forms.Timer { Interval = 500 };
        _gameTimer.Tick += (_, _) => RefreshGameState();
        _gameTimer.Start();
        RefreshGameState();
    }

    private void StartOverlay()
    {
        if (_gamePid == 0 || _featureForm is not null) return;

        _startButton.Enabled = false;
        _softwareStatus.Text = "Loading";
        _softwareStatus.ForeColor = Accent;
        _statusLabel.Text = "Loading overlay...";
        _statusLabel.ForeColor = TextMuted;

        _featureForm = new LauncherForm();
        _featureForm.LoadCompleted += FeatureLoadCompleted;
        _featureForm.LoadFailed += FeatureLoadFailed;
        _featureForm.RuntimeStopped += FeatureRuntimeStopped;
        // Create the native window handle before BeginInvoke. CreateControl()
        // alone is not guaranteed to create a Form handle while it is hidden.
        _featureForm.Show();
        _featureForm.Hide();
        _featureForm.BeginInvoke(_featureForm.StartFromLoader);
    }

    private void FeatureLoadCompleted(object? sender, EventArgs e)
    {
        Hide();
    }

    private void FeatureLoadFailed(string error)
    {
        if (_featureForm is not null)
        {
            _featureForm.Close();
            _featureForm = null;
        }

        Show();
        Activate();
        _softwareStatus.Text = "Load failed";
        _softwareStatus.ForeColor = Color.FromArgb(235, 110, 110);
        var detail = error.Length > 54 ? error[..54] + "..." : error;
        _statusLabel.Text = $"Load failed: {detail}";
        _startButton.Enabled = _gamePid != 0;
    }

    private void FeatureRuntimeStopped(object? sender, EventArgs e)
    {
        if (_featureForm is not null)
        {
            _featureForm.Close();
            _featureForm = null;
        }

        Show();
        Activate();
        _softwareStatus.Text = "Ready";
        _softwareStatus.ForeColor = TextMuted;
        RefreshGameState();
    }

    private void RefreshGameState()
    {
        _gamePid = FindTargetPid();
        if (_featureForm is not null) return;

        var detected = _gamePid != 0;
        _startButton.Enabled = detected;
        _startButton.BackColor = detected ? Accent : BgHighlight;
        _startButton.ForeColor = detected ? Color.Black : TextMuted;
        _processStatus.Text = detected ? $"Detected ({_gamePid})" : "Waiting";
        _processStatus.ForeColor = detected ? Accent : TextMuted;
        _statusLabel.Text = detected
            ? "Game detected — ready to start"
            : $"Start {_targetProcessName} first";
        _statusLabel.ForeColor = detected ? Accent : Color.FromArgb(235, 110, 110);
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
            // Retry on the next timer tick.
        }

        return 0;
    }

    private string ReadConfiguredProcessName()
    {
        try
        {
            var json = File.ReadAllText(ConfigFile);
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var cfg = JsonSerializer.Deserialize<AppConfig>(json, opts);
            return string.IsNullOrWhiteSpace(cfg?.Process) ? "EscapeFromTarkov" : cfg.Process;
        }
        catch
        {
            return "EscapeFromTarkov";
        }
    }

    private void CloseApp()
    {
        _gameTimer.Stop();
        _featureForm?.Close();
        _featureForm = null;
        Application.Exit();
    }

    private void BeginDrag(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        _dragging = true;
        _dragStart = e.Location;
    }

    private void ContinueDrag(object? sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        var screen = ((Control)sender!).PointToScreen(e.Location);
        Location = new Point(screen.X - _dragStart.X, screen.Y - _dragStart.Y);
    }

    private void EndDrag(object? sender, MouseEventArgs e) => _dragging = false;

    private static Label MakeCaption(string text, int x, int y)
        => new()
        {
            Text = text,
            ForeColor = TextMuted,
            Bounds = new Rectangle(x, y, 140, 20),
            AutoSize = false,
        };

    private static Label MakeValue(string text, int x, int y)
        => new()
        {
            Text = text,
            ForeColor = Accent,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold, GraphicsUnit.Point),
            Bounds = new Rectangle(x, y, 160, 24),
            AutoSize = false,
        };

    private static Button MakeButton(string text, int x, int y, int w, int h)
    {
        var button = new Button
        {
            Text = text,
            ForeColor = TextPrimary,
            BackColor = BgPanel,
            FlatStyle = FlatStyle.Flat,
            AutoSize = false,
            Bounds = new Rectangle(x, y, w, h),
            TextAlign = ContentAlignment.MiddleCenter,
        };
        button.FlatAppearance.BorderColor = BorderColor;
        button.FlatAppearance.BorderSize = 1;
        return button;
    }

    private static string FindRepoRoot()
    {
        var candidates = new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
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

        return AppContext.BaseDirectory;
    }
}
