using BongoCatAutoClaim.Core;
using Microsoft.UI.Xaml;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace BongoCatAutoClaim;

public partial class App : Application
{
    private readonly bool _startMinimized;
    private readonly EventWaitHandle _showEvent;
    private MainWindow? _window;
    private readonly string? _updateToken;
    private readonly bool _updateFailed;

    public App(bool startMinimized, EventWaitHandle showEvent, string? updateToken, bool updateFailed)
    {
        _startMinimized = startMinimized;
        _showEvent = showEvent;
        _updateToken = updateToken;
        _updateFailed = updateFailed;
        UnhandledException += (_, e) =>
        {
            Log.Write($"Unhandled XAML exception: {e.Message} | {e.Exception}");
        };
        InitializeComponent();
    }

    private void ApplyAccent(string? accent)
    {
        if (accent is null || new AccessibilitySettings().HighContrast) return;

        var color = Color.FromArgb(255, Convert.ToByte(accent[1..3], 16),
            Convert.ToByte(accent[3..5], 16), Convert.ToByte(accent[5..7], 16));
        Resources["SystemAccentColor"] = color;
        for (int shade = 1; shade <= 3; shade++)
        {
            double fraction = shade * 0.21;
            Resources[$"SystemAccentColorLight{shade}"] = Tint(color, 255, fraction);
            Resources[$"SystemAccentColorDark{shade}"] = Tint(color, 0, fraction);
        }
    }

    private static Color Tint(Color color, byte target, double fraction) => Color.FromArgb(255,
        (byte)Math.Round(color.R + (target - color.R) * fraction),
        (byte)Math.Round(color.G + (target - color.G) * fraction),
        (byte)Math.Round(color.B + (target - color.B) * fraction));

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        ApplyAccent(Settings.Load().AccentColor);
        _window = new MainWindow(_updateFailed);
        if (!_startMinimized)
        {
            _window.ShowAndActivate();
        }

        // A second launch signals this event; bring the window back
        var thread = new Thread(() =>
        {
            while (true)
            {
                try
                {
                    _showEvent.WaitOne();
                    _window.DispatcherQueue.TryEnqueue(() => _window.ShowAndActivate());
                }
                catch
                {
                    break;
                }
            }
        })
        {
            IsBackground = true
        };
        thread.Start();
        if (_updateToken is not null) AppUpdates.Finish(_updateToken, _updateFailed);
        _ = Task.Run(AppUpdates.PrunePreviousBuilds);
    }
}
