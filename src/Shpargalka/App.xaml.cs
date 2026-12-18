using System.IO;
using System.Windows;
using Shpargalka.Core.Keys;
using Shpargalka.Core.Model;
using Shpargalka.Images;
using Shpargalka.Core.Stats;
using Shpargalka.Core.Storage;
using Shpargalka.Native;
using Shpargalka.Overlay;
using Shpargalka.Settings;
using Shpargalka.Tray;

namespace Shpargalka;

public partial class App : Application
{
    private SingleInstance? _single;
    private KeyboardHookThread? _hook;
    private TrayIcon? _tray;
    private ConfigStore _store = null!;
    private AppConfig _config = new();
    private HotkeyEngine _engine = null!;
    private OverlayManager _overlay = null!;
    private StatsStore _stats = null!;
    private ImageService _images = null!;
    private string _dataDir = "";
    private bool _testMode;
    private AppServices _services = null!;
    private SettingsWindow? _settings;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        var dataIdx = Array.IndexOf(args, "--data");
        _testMode = dataIdx >= 0 && dataIdx + 1 < args.Length;
        _dataDir = _testMode
            ? Path.GetFullPath(args[dataIdx + 1])
            : DataPaths.Resolve(AppContext.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
        Directory.CreateDirectory(Path.Combine(_dataDir, "images"));
        Trace.Start(_dataDir);
        Trace.Write("startup");

        _single = SingleInstance.TryStart(_dataDir, () => Dispatcher.BeginInvoke(OpenSettings));
        if (_single is null) { Shutdown(); return; }

        DispatcherUnhandledException += (_, ex) =>
        {
            Log(ex.Exception);
            _tray?.ShowError("Something went wrong: " + ex.Exception.Message);
            ex.Handled = true;
        };

        _store = new ConfigStore(_dataDir);
        var loaded = _store.Load();
        _config = loaded.Config;
        _stats = new StatsStore(_dataDir);
        _images = new ImageService(Path.Combine(_dataDir, "images"));

        _tray = new TrayIcon();
        _tray.SettingsRequested += OpenSettings;
        _tray.HelpRequested += OpenHelp;
        _tray.ExitRequested += () => Shutdown();
        _tray.PauseChanged += p => { _engine.Paused = p; if (p) { _engine.ResetVisible(); _overlay.Apply([new EngineAction(ActionKind.HideAll, Guid.Empty)]); } };

        _engine = new HotkeyEngine(ForegroundReader.Read, vk => (Win32.GetAsyncKeyState(vk) & 0x8000) != 0);
        _overlay = new OverlayManager(_images.Load, msg => _tray.ShowError(msg),
            save: () => _services.SaveQuietly(),
            countView: id => { try { _stats.Record(id, DateOnly.FromDateTime(DateTime.Now)); } catch (Exception ex) { Log(ex); } });
        _services = new AppServices
        {
            Config = _config, Store = _store, Engine = _engine, Overlay = _overlay, Images = _images, Stats = _stats,
            ShowError = msg => _tray.ShowError(msg), TestMode = _testMode,
        };
        _services.ApplyNow();

        _hook = new KeyboardHookThread(_engine, actions => _overlay.Apply(actions));
        _hook.Start();
        Trace.Write("hook started");

        if (!_testMode && Environment.ProcessPath is { } exe) TryAutostart(exe);
        if (loaded.BrokenBackupPath is not null)
            _tray.ShowError($"The settings file was damaged; a copy was saved: {Path.GetFileName(loaded.BrokenBackupPath)}");
        if (!args.Contains("--tray") || _config.Sheets.Count == 0) OpenSettings();
    }

    private void TryAutostart(string exe)
    {
        try { Autostart.Apply(_config.Autostart, exe); }
        catch (Exception ex) { Log(ex); }
    }

    private void OpenSettings()
    {
        if (_settings is { } open)
        {
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }
        _settings = new SettingsWindow(_services);
        _settings.Closed += (_, _) => _settings = null;
        _settings.Show();
        _settings.Activate();
    }

    private void OpenHelp() => new HelpWindow().Show();

    private void Log(Exception ex)
    {
        try { File.AppendAllText(Path.Combine(_dataDir, "error.log"), $"{DateTime.Now:s} {ex}\n\n"); } catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hook?.Dispose();
        _tray?.Dispose();
        _single?.Dispose();
        base.OnExit(e);
    }
}
