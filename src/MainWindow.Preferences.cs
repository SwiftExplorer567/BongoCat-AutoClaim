using System.Runtime.InteropServices;
using BongoCatAutoClaim.Core;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using Windows.System;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace BongoCatAutoClaim;

public sealed partial class MainWindow
{
    private WindowHotkeys? _hotkeys;
    private RectInt32 _windowWorkArea;
    private uint _windowDpi;

    private void InitializePreferences()
    {
        _hotkeys = new WindowHotkeys(Hwnd,
            showWindow => DispatcherQueue.TryEnqueue(() => ActivateShortcut(showWindow)),
            () => DispatcherQueue.TryEnqueue(() => FitWindowToDisplay(force: true)));

        bool showRegistered = _hotkeys.Set(true, _settings.ShowShortcut);
        bool toggleRegistered = _hotkeys.Set(false, _settings.ToggleShortcut);
        if (!showRegistered || !toggleRegistered)
        {
            SetPreferencesMessage(T("Bir kısayol kullanılamıyor. Başka bir tuş seçebilirsin.",
                "A shortcut is unavailable. Choose a different key."));
        }

        Log.Write($"Session {Log.SessionId} started. AutoClaim {AppUpdates.CurrentVersion.ToString(3)}.");
    }

    private async Task InitializePatchAsync(bool startPaused)
    {
        await _service.CheckAsync(_service.AutoPatchEnabled);
        if (startPaused && _service.State == PatchState.Patched)
        {
            await _service.RestoreAsync(pauseAtStartup: true);
        }
    }

    private void ActivateShortcut(bool showWindow)
    {
        if (showWindow)
        {
            if (!AppWindow.IsVisible || AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized })
                ShowAndActivate();
            else
                AppWindow.Hide();
        }
        else if (!_service.IsBusy && _service.State is PatchState.Patched or PatchState.Unpatched)
        {
            SetAutoClaim(_service.State != PatchState.Patched);
        }
    }

    private void FitWindowToDisplay(bool force = false)
    {
        if (AppWindow.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Restored } presenter) return;

        var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        uint dpi = GetDpiForWindow(Hwnd);
        if (workArea.Width <= 0 || workArea.Height <= 0 || dpi == 0 ||
            (!force && workArea.Equals(_windowWorkArea) && dpi == _windowDpi))
        {
            return;
        }

        _windowWorkArea = workArea;
        _windowDpi = dpi;
        double scale = dpi / 96.0;
        presenter.PreferredMinimumWidth = Math.Min(workArea.Width, (int)(500 * scale));
        presenter.PreferredMinimumHeight = Math.Min(workArea.Height, (int)(600 * scale));

        var size = AppWindow.Size;
        int width = Math.Min(size.Width, workArea.Width);
        int height = Math.Min(size.Height, workArea.Height);
        if (width != size.Width || height != size.Height)
        {
            var old = AppWindow.Position;
            AppWindow.MoveAndResize(new RectInt32(
                Math.Clamp(old.X, workArea.X, workArea.X + workArea.Width - width),
                Math.Clamp(old.Y, workArea.Y, workArea.Y + workArea.Height - height), width, height));
        }
    }

    private void UpdateTrayTimers(bool running, int cosmetic, int emote)
    {
        string title = "Bongo Cat AutoClaim";
        string text = !running ? title + "\n" + T("Oyun çalışmıyor", "Game not running") :
            $"{title}\n{T("Kozmetik", "Cosmetic")}  {TrayTime(cosmetic)}  ·  {T("İfade", "Emote")}  {TrayTime(emote)}";
        if (_tray.ToolTipText != text) _tray.ToolTipText = text;
    }

    private static string TrayTime(int seconds) => seconds < 0 ? "--:--" :
        TimeSpan.FromSeconds(Math.Clamp(seconds, 0, ChestTimers.CycleSeconds)).ToString(@"mm\:ss");

    private void TranslatePreferences()
    {
        OpenPreferencesButton.Content = T("Uygulama tercihleri", "App preferences");
        PreferencesHeading.Text = T("Uygulama tercihleri", "App preferences");
        AccentCard.Header = T("Vurgu rengi", "Accent color");
        AccentButton.Content = T("Renk seç", "Choose color");
        ShowShortcutCard.Header = T("Pencereyi göster veya gizle", "Show or hide the window");
        AutomationProperties.SetName(ShowShortcutBox, (string)ShowShortcutCard.Header);
        ToggleShortcutCard.Header = T("Otomatik toplamayı aç veya kapat", "Turn auto-claim on or off");
        ToggleShortcutCard.Description = T("Oyun çalışıyorsa yeniden başlayabilir.", "The game may restart if it is running.");
        AutomationProperties.SetName(ToggleShortcutBox, (string)ToggleShortcutCard.Header);
        PauseAtStartCard.Header = T("Duraklatılmış başlat", "Start paused");
        PauseAtStartCard.Description = T("Açılışta etkin yamayı kaldırır. Oyun çalışıyorsa yeniden başlayabilir.",
            "Restores an active patch at launch. The game may restart if it is running.");
        AutomationProperties.SetName(PauseAtStartToggle, (string)PauseAtStartCard.Header);
        ResetPreferencesCard.Header = T("Varsayılan tercihler", "Default preferences");
        ResetPreferencesButton.Content = T("Sıfırla", "Reset");

        DiagnosticsHeading.Text = T("Tanılama", "Diagnostics");
        LogFolderCard.Header = T("Oturum günlükleri", "Session logs");
        LogFolderButton.Content = T("Klasörü aç", "Open folder");
        CopyDiagnosticsCard.Header = T("Tanılama özeti", "Diagnostic summary");
        CopyDiagnosticsCard.Description = T("Sürüm, sistem ve uygulama durumu.", "Version, system and app status.");
        CopyDiagnosticsButton.Content = T("Kopyala", "Copy");

        TranslateGameAutomation();
        SyncPreferenceControls();
    }

    private void SyncPreferenceControls()
    {
        bool previousSuppression = _suppressEvents;
        _suppressEvents = true;
        try
        {
            LoadShortcutChoices(ShowShortcutBox, _settings.ShowShortcut);
            LoadShortcutChoices(ToggleShortcutBox, _settings.ToggleShortcut);
            PauseAtStartToggle.IsOn = _settings.StartPaused;
            PawPassToggle.IsOn = _settings.GameAutomation.HasFlag(GameAutomationOptions.PawPass);
            DuplicateExchangeToggle.IsOn = _settings.GameAutomation.HasFlag(GameAutomationOptions.DuplicateExchange);
            AccentCard.Description = _settings.AccentColor ?? T("Windows vurgusu", "Windows accent");
        }
        finally
        {
            _suppressEvents = previousSuppression;
        }
        UpdateGameAutomationControls();
    }

    private void LoadShortcutChoices(ComboBox box, int selected)
    {
        box.Items.Clear();
        box.Items.Add(new ComboBoxItem { Content = T("Kapalı", "Off"), Tag = 0 });
        for (int key = 6; key <= 11; key++)
            box.Items.Add(new ComboBoxItem { Content = $"Ctrl+Shift+F{key}", Tag = key });

        box.SelectedIndex = selected == 0 ? 0 : selected - 5;
    }

    private void OnOpenPreferencesClick(object sender, RoutedEventArgs e) =>
        OpenProjectPanel(PreferencesView, OpenPreferencesButton);

    private void OnShortcutChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents || _hotkeys is null || sender is not ComboBox box ||
            box.SelectedItem is not ComboBoxItem { Tag: int key }) return;

        bool showWindow = ReferenceEquals(box, ShowShortcutBox);
        bool registered = _hotkeys.Set(showWindow, key);
        int actual = _hotkeys.Get(showWindow);
        if (showWindow) _settings.ShowShortcut = actual;
        else _settings.ToggleShortcut = actual;
        _settings.Save();

        if (!registered) SyncPreferenceControls();
        SetPreferencesMessage(registered ? "" :
            T("Kısayol kaydedilemedi. Başka bir tuş seçebilirsin.", "The shortcut could not be registered. You can choose a different key."));
    }

    private void OnStartPausedChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents) return;
        _settings.StartPaused = PauseAtStartToggle.IsOn;
        _settings.Save();
    }

    private async void OnAccentClick(object sender, RoutedEventArgs e)
    {
        Color current = new UISettings().GetColorValue(UIColorType.Accent);
        if (_settings.AccentColor is { } hex)
        {
            current = Color.FromArgb(255, Convert.ToByte(hex[1..3], 16), Convert.ToByte(hex[3..5], 16), Convert.ToByte(hex[5..7], 16));
        }

        var picker = new ColorPicker
        {
            Color = current,
            ColorSpectrumShape = ColorSpectrumShape.Ring,
            IsAlphaEnabled = false,
            IsColorChannelTextInputVisible = false,
            IsHexInputVisible = true
        };
        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            Title = T("Vurgu rengi", "Accent color"),
            Content = picker,
            PrimaryButtonText = T("Kaydet", "Save"),
            SecondaryButtonText = T("Windows rengi", "Windows accent"),
            CloseButtonText = T("Vazgeç", "Cancel"),
            DefaultButton = ContentDialogButton.Primary
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.None) return;
        var color = picker.Color;
        _settings.AccentColor = result == ContentDialogResult.Secondary ? null : $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        _settings.Save();
        SyncPreferenceControls();
        SetPreferencesMessage(T("Yeni renk bir sonraki açılışta uygulanır.", "The new accent takes effect next time you open the app."));
    }

    private async void OnResetPreferencesClick(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            Title = T("Uygulama tercihleri sıfırlansın mı?", "Reset app preferences?"),
            Content = T("Windows vurgu rengine dönülür. Kısayollar, duraklatılmış açılış ve oyun otomasyonu kapatılır.",
                "This restores the Windows accent and turns off shortcuts, paused startup and game automation."),
            PrimaryButtonText = T("Sıfırla", "Reset"),
            CloseButtonText = T("Vazgeç", "Cancel"),
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        _hotkeys?.Set(true, 0);
        _hotkeys?.Set(false, 0);
        _settings.ShowShortcut = _settings.ToggleShortcut = 0;
        _settings.StartPaused = false;
        _settings.AccentColor = null;
        _settings.Save();
        if (_settings.GameAutomation != GameAutomationOptions.None && !_applyingGameAutomation)
            await SaveGameAutomationAsync(GameAutomationOptions.None);
        SyncPreferenceControls();
        SetPreferencesMessage(T("Tercihler sıfırlandı. Windows rengi bir sonraki açılışta uygulanır.",
            "Preferences reset. The Windows accent takes effect next time you open the app."));
    }

    private void SetPreferencesMessage(string message)
    {
        PreferencesMessage.Text = message;
        PreferencesMessage.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnCopyDiagnosticsClick(object sender, RoutedEventArgs e)
    {
        string summary = string.Join(Environment.NewLine,
            $"Bongo Cat AutoClaim {AppUpdates.CurrentVersion.ToString(3)}",
            $"Session: {Log.SessionId}",
            $"Windows: {Environment.OSVersion.Version} ({RuntimeInformation.ProcessArchitecture})",
            $"Game found: {SteamLocator.IsValidBongoCatDirectory(_service.GameDir)}",
            $"Game running: {GameFiles.FindRunningGameProcessId().HasValue}",
            $"Patch: {_service.State} ({_service.LastHash})",
            $"App update: {_updateState}");

        try
        {
            var package = new DataPackage();
            package.SetText(summary);
            Clipboard.SetContent(package);
            Clipboard.Flush();
            DiagnosticsMessage.Text = T("Özet panoya kopyalandı.", "Summary copied to the clipboard.");
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
        {
            DiagnosticsMessage.Text = T("Pano kullanılamadı. Tekrar deneyebilirsin.", "The clipboard is unavailable. Try again.");
        }
        DiagnosticsMessage.Visibility = Visibility.Visible;
    }

    private async void OnOpenLogFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(Log.Folder);
            var folder = await StorageFolder.GetFolderFromPathAsync(Log.Folder);
            if (await Launcher.LaunchFolderAsync(folder)) return;
        }
        catch (Exception ex) when (ex is IOException or COMException or UnauthorizedAccessException) { }

        DiagnosticsMessage.Text = T("Günlük klasörü açılamadı.", "The log folder could not be opened.");
        DiagnosticsMessage.Visibility = Visibility.Visible;
    }
}
