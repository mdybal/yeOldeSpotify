using System;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Forms = System.Windows.Forms;

namespace SpotifyShell;

public partial class MainWindow : Window
{
    private const string HomeUrl = "https://open.spotify.com/";

    private readonly Settings _settings = Settings.Load();
    private Forms.NotifyIcon? _tray;
    private Forms.ToolStripMenuItem? _trayPlay;
    private bool _playing;
    private bool _exiting;

    public MainWindow()
    {
        InitializeComponent();

        BtnPrev.ImageSource = Icons.Prev;
        BtnPlay.ImageSource = Icons.Play;
        BtnNext.ImageSource = Icons.Next;

        RestoreBounds_();
        CreateTray();

        Loaded += async (_, _) => await InitWebViewAsync();
        StateChanged += OnStateChanged;
        Closing += OnClosing;
    }

    // ---------------------------------------------------------------- WebView

    private async Task InitWebViewAsync()
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(
                userDataFolder: Path.Combine(Settings.DataDir, "WebView2"));
            await Web.EnsureCoreWebView2Async(env);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                "Could not start the WebView2 runtime.\n\nInstall it from https://go.microsoft.com/fwlink/p/?LinkId=2124703\n\n" + ex.Message,
                "Spotify Web Shell", MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
            return;
        }

        var core = Web.CoreWebView2;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = true;

        await core.AddScriptToExecuteOnDocumentCreatedAsync(LoadBridgeScript());
        core.WebMessageReceived += OnWebMessage;
        core.NavigationStarting += (_, _) => SetReady(false);

        core.Navigate(HomeUrl);
    }

    private static string LoadBridgeScript()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("player-bridge.js")!;
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    private void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        PlayerState? st;
        try { st = JsonSerializer.Deserialize<PlayerState>(e.TryGetWebMessageAsString()); }
        catch { return; }
        if (st is null) return;

        SetReady(st.ready);
        SetPlaying(st.playing);

        string track = string.IsNullOrWhiteSpace(st.title)
            ? ""
            : string.IsNullOrWhiteSpace(st.artist) ? st.title : $"{st.artist} – {st.title}";

        Title = track.Length > 0 ? $"{track} · Spotify" : "Spotify";
        Taskbar.Description = track.Length > 0 ? track : "Spotify";
        if (_tray != null)
        {
            string tip = track.Length > 0 ? (st.playing ? "▶ " : "❚❚ ") + track : "Spotify";
            _tray.Text = tip.Length > 127 ? tip[..126] + "…" : tip;
        }
    }

    private sealed record PlayerState(bool ready, bool playing, string title, string artist);

    private async void SendCommand(string cmd)
    {
        if (Web.CoreWebView2 == null) return;
        try
        {
            await Web.CoreWebView2.ExecuteScriptAsync(
                $"window.__shell && (window.__shell.cmd('{cmd}'), setTimeout(window.__shell.report, 150))");
        }
        catch { /* page navigating */ }
    }

    private void SetPlaying(bool playing)
    {
        if (_playing == playing && BtnPlay.ImageSource != null) return;
        _playing = playing;
        BtnPlay.ImageSource = playing ? Icons.Pause : Icons.Play;
        BtnPlay.Description = playing ? "Pause" : "Play";
        if (_trayPlay != null) _trayPlay.Text = playing ? "Pause" : "Play";
    }

    private void SetReady(bool ready)
    {
        BtnPrev.IsEnabled = BtnPlay.IsEnabled = BtnNext.IsEnabled = ready;
    }

    // ----------------------------------------------------- Taskbar buttons

    private void Prev_Click(object? sender, EventArgs e) => SendCommand("prev");
    private void PlayPause_Click(object? sender, EventArgs e) => SendCommand("playpause");
    private void Next_Click(object? sender, EventArgs e) => SendCommand("next");

    // ----------------------------------------------------------- Tray icon

    private void CreateTray()
    {
        var menu = new Forms.ContextMenuStrip();
        _trayPlay = new Forms.ToolStripMenuItem("Play", null, (_, _) => SendCommand("playpause"));
        menu.Items.Add(_trayPlay);
        menu.Items.Add("Next", null, (_, _) => SendCommand("next"));
        menu.Items.Add("Previous", null, (_, _) => SendCommand("prev"));
        menu.Items.Add(new Forms.ToolStripSeparator());

        var minToTray = new Forms.ToolStripMenuItem("Minimize to tray") { Checked = _settings.MinimizeToTray, CheckOnClick = true };
        minToTray.CheckedChanged += (_, _) => { _settings.MinimizeToTray = minToTray.Checked; _settings.Save(); };
        var closeToTray = new Forms.ToolStripMenuItem("Close to tray") { Checked = _settings.CloseToTray, CheckOnClick = true };
        closeToTray.CheckedChanged += (_, _) => { _settings.CloseToTray = closeToTray.Checked; _settings.Save(); };
        menu.Items.Add(minToTray);
        menu.Items.Add(closeToTray);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Show window", null, (_, _) => BringToFront());
        menu.Items.Add("Reload", null, (_, _) => Web.CoreWebView2?.Reload());
        menu.Items.Add("Exit", null, (_, _) => ExitApp());

        System.Drawing.Icon icon;
        using (var s = Application.GetResourceStream(new Uri("pack://application:,,,/app.ico")).Stream)
            icon = new System.Drawing.Icon(s, Forms.SystemInformation.SmallIconSize);

        _tray = new Forms.NotifyIcon
        {
            Icon = icon,
            Text = "Spotify",
            ContextMenuStrip = menu,
            Visible = true
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) ToggleWindow();
            else if (e.Button == Forms.MouseButtons.Middle) SendCommand("playpause");
        };
    }

    private void ToggleWindow()
    {
        if (IsVisible && WindowState != WindowState.Minimized && IsActive) Minimize();
        else BringToFront();
    }

    private void Minimize()
    {
        if (_settings.MinimizeToTray) Hide();
        else WindowState = WindowState.Minimized;
    }

    public void BringToFront()
    {
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = _settings.Maximized ? WindowState.Maximized : WindowState.Normal;
        Activate();
        Topmost = true;   // reliably steal focus from another app
        Topmost = false;
        Focus();
    }

    private void ExitApp()
    {
        _exiting = true;
        Close();
    }

    // ------------------------------------------------ Window state / bounds

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && _settings.MinimizeToTray)
            Hide();
        else if (WindowState != WindowState.Minimized)
            _settings.Maximized = WindowState == WindowState.Maximized;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_settings.CloseToTray && !_exiting)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        var b = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        if (!b.IsEmpty)
        {
            _settings.Left = b.Left; _settings.Top = b.Top;
            _settings.Width = b.Width; _settings.Height = b.Height;
        }
        _settings.Maximized = WindowState == WindowState.Maximized
                              || (WindowState == WindowState.Minimized && _settings.Maximized);
        _settings.Save();

        if (_tray != null) { _tray.Visible = false; _tray.Dispose(); _tray = null; }
    }

    private void RestoreBounds_()
    {
        var s = _settings;
        if (s.Width is > 200 && s.Height is > 200 && s.Left is double l && s.Top is double t)
        {
            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                                  SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            var r = new Rect(l, t, s.Width.Value, s.Height.Value);
            if (screen.IntersectsWith(r))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = l; Top = t; Width = r.Width; Height = r.Height;
            }
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        if (s.Maximized) WindowState = WindowState.Maximized;
    }
}
