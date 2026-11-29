using BongoCatAutoClaim.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace BongoCatAutoClaim;

public sealed partial class MainWindow
{
    private enum UpdateState
    {
        Idle,
        Checking,
        Current,
        Available,
        Downloading,
        CheckFailed,
        InstallFailed,
        Unsupported
    }

    private readonly CancellationTokenSource _updateLifetime = new();
    private AppUpdates.Update? _availableUpdate;
    private UpdateState _updateState;
    private DateTimeOffset _nextUpdateCheck;
    private FrameworkElement? _openProjectPanel;
    private Control? _homeLink;

    private void TranslateProjectViews()
    {
        TranslateBackButton();
        OpenStatsLabel.Text = T("İstatistikler", "Statistics");
        OpenAboutLabel.Text = T("Hakkında", "About");
        AutomationProperties.SetName(OpenStatsLink, OpenStatsLabel.Text);
        AutomationProperties.SetName(OpenAboutLink, OpenAboutLabel.Text);
        OpenChangelogLink.Content = T("Sürüm notları", "Release notes");

        StatsHeading.Text = T("Açılan sandıklar", "Chest openings");
        StatsDescription.Text = T("Otomatik toplama açıkken gözlenen toplam.",
            "Total observed while auto-claim is active.");
        StatsCosmeticLabel.Text = T("Kozmetik sandık", "Cosmetic chest");
        StatsEmoteLabel.Text = T("Emote sandığı", "Emote chest");
        StatsRecentHeading.Text = T("Son açılışlar", "Recent openings");
        string previousPage = T("Önceki sayfa", "Previous page");
        string nextPage = T("Sonraki sayfa", "Next page");
        AutomationProperties.SetName(PreviousHistoryPage, previousPage);
        AutomationProperties.SetName(NextHistoryPage, nextPage);
        ToolTipService.SetToolTip(PreviousHistoryPage, previousPage);
        ToolTipService.SetToolTip(NextHistoryPage, nextPage);
        StatsEmpty.Text = T("Henüz bir açılış gözlenmedi. Bongo Cat ve AutoClaim çalışırken geçmiş burada birikir.",
            "No openings observed yet. Your history will appear here while Bongo Cat and AutoClaim are running.");
        StatsNote.Text = T(
            "Bu cihazda saklanır. Sayaç yenilenmesine dayandığı için elle açılan veya hediye sandıklar da sayılabilir.",
            "Stored on this device. Cooldown resets can also include manual openings or gifts.");
        StatsStorageWarning.Text = T("Yerel geçmişe erişilemedi. Yeni gözlemler bu oturumda görünür.",
            "The local history file is unavailable. New observations are visible for this session.");
        RewardsCard.Header = T("Sandık ödülleri", "Chest rewards");
        RewardsCard.Description = T("Eşya adlarına Steam üzerinden bak.", "See item names in Steam.");
        RewardsLink.Content = T("Steam geçmişini aç", "Open Steam history");

        AboutDescription.Text = T("Bongo Cat sandıklarını otomatik toplayan, açık kaynaklı Windows yardımcı uygulaması.",
            "An open-source Windows companion that automatically claims Bongo Cat chests.");
        VersionLabel.Text = T("Sürüm", "Version") + " " + AppUpdates.CurrentVersion.ToString(3);
        UpdatesHeading.Text = T("Uygulama güncellemeleri", "App updates");
        ProjectLinksHeading.Text = T("Proje bağlantıları", "Project links");
        SourceCard.Header = T("Kaynak kodu", "Source code");
        LicenseCard.Header = T("Lisans", "License");
        LicenseLink.Content = T("MIT lisansı", "MIT license");
        HomeUpdateCard.Header = T("Yeni AutoClaim sürümü", "New AutoClaim version");
        ViewUpdateButton.Content = T("Görüntüle", "View update");

        DonateCard.Header = T("Projeyi destekle", "Support the project");
        DonateLink.Content = T("Bir kahve ısmarla", "Buy me a coffee");

        TranslatePreferences();
        TranslateChangelog();
        RefreshChestHistory();
        RefreshUpdateControls();
    }

    private void RefreshUpdateControls()
    {
        string version = _availableUpdate?.Version.ToString(3) ?? "";
        UpdateMessage.Text = _updateState switch
        {
            UpdateState.Checking => T("GitHub’da yeni sürüm aranıyor…", "Checking GitHub for a new release…"),
            UpdateState.Current => T("En güncel sürümü kullanıyorsun.", "You’re using the latest version."),
            UpdateState.Available => T($"Sürüm {version} hazır. Kurulumdan sonra AutoClaim yeniden açılır.",
                $"Version {version} is available. AutoClaim will reopen after installation."),
            UpdateState.Downloading => T($"Sürüm {version} indiriliyor ve doğrulanıyor…", $"Downloading and verifying version {version}…"),
            UpdateState.CheckFailed => T("Güncelleme kontrolü tamamlanamadı. Tekrar deneyebilirsin.",
                "The update check couldn’t finish. You can try again."),
            UpdateState.InstallFailed => T("Güncelleme kurulamadı. Mevcut sürümle devam edebilir ve tekrar deneyebilirsin.",
                "The update couldn’t be installed. You can keep using this version and try again."),
            UpdateState.Unsupported => T("Uygulama içi güncelleme Windows x64 sürümünde kullanılabilir.",
                "In-app updates are available for the Windows x64 build."),
            _ => T("Yeni kararlı sürümler GitHub’dan otomatik kontrol edilir.",
                "GitHub is checked automatically for new stable releases.")
        };

        bool busy = _updateState is UpdateState.Checking or UpdateState.Downloading;
        UpdateProgress.IsActive = busy;
        UpdateProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        UpdateIcon.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
        UpdateAction.IsEnabled = !busy && _updateState != UpdateState.Unsupported;
        UpdateAction.Content = _availableUpdate is null
            ? T("Güncellemeleri denetle", "Check for updates")
            : T("İndir ve kur", "Download and install");
        HomeUpdateCard.Visibility = _availableUpdate is null ? Visibility.Collapsed : Visibility.Visible;
        HomeUpdateCard.Description = version.Length == 0 ? "" : "v" + version;
    }

    private void ShowUpdateFailure()
    {
        _updateState = UpdateState.InstallFailed;
        _nextUpdateCheck = DateTimeOffset.UtcNow.AddHours(6);
        OpenProjectPanel(AboutView, OpenAboutLink);
    }

    private void OnOpenStatsClick(object sender, RoutedEventArgs e) => OpenProjectPanel(StatsView, OpenStatsLink);

    private void OnOpenAboutClick(object sender, RoutedEventArgs e) => OpenProjectPanel(AboutView, OpenAboutLink);

    private void OnViewUpdateClick(object sender, RoutedEventArgs e) => OpenProjectPanel(AboutView, ViewUpdateButton);

    private void OpenProjectPanel(FrameworkElement panel, Control homeLink)
    {
        if (_openProjectPanel is not null) _openProjectPanel.Visibility = Visibility.Collapsed;
        _openProjectPanel = panel;
        TranslateBackButton();
        _homeLink = homeLink;
        panel.Visibility = Visibility.Visible;
        HomeView.Visibility = Visibility.Collapsed;
        ProjectView.Visibility = Visibility.Visible;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (ReferenceEquals(_openProjectPanel, panel)) BackButton.Focus(FocusState.Programmatic);
        });
    }

    private void TranslateBackButton()
    {
        bool backToAbout = ReferenceEquals(_openProjectPanel, ChangelogView);
        BackLabel.Text = backToAbout ? T("Hakkında", "About") : T("Ana ekran", "Home");
        AutomationProperties.SetName(BackButton,
            backToAbout ? T("Hakkında ekranına dön", "Back to About") : T("Ana ekrana dön", "Back to home"));
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => ReturnHome();

    private void OnBackAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (_openProjectPanel is null) return;
        ReturnHome();
        args.Handled = true;
    }

    private void ReturnHome()
    {
        if (_openProjectPanel is null) return;
        if (ReferenceEquals(_openProjectPanel, ChangelogView))
        {
            OpenProjectPanel(AboutView, _homeLink ?? OpenAboutLink);
            DispatcherQueue.TryEnqueue(() =>
            {
                if (ReferenceEquals(_openProjectPanel, AboutView)) OpenChangelogLink.Focus(FocusState.Programmatic);
            });
            return;
        }

        ProjectView.Visibility = Visibility.Collapsed;
        _openProjectPanel.Visibility = Visibility.Collapsed;
        _openProjectPanel = null;
        HomeView.Visibility = Visibility.Visible;
        Control? homeLink = ReferenceEquals(_homeLink, ViewUpdateButton) && HomeUpdateCard.Visibility == Visibility.Collapsed
            ? OpenAboutLink
            : _homeLink;
        _homeLink = null;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_openProjectPanel is null) homeLink?.Focus(FocusState.Programmatic);
        });
    }

    private async void OnUpdateActionClick(object sender, RoutedEventArgs e)
    {
        if (_availableUpdate is not { } update)
        {
            await CheckForAppUpdateAsync();
            return;
        }

        _updateState = UpdateState.Downloading;
        RefreshUpdateControls();
        try
        {
            await AppUpdates.PrepareInstallAsync(update, _updateLifetime.Token);
        }
        catch (Exception ex)
        {
            if (_updateLifetime.IsCancellationRequested) return;
            Log.Write("App update download or handoff failed: " + ex.Message);
            _updateState = UpdateState.InstallFailed;
            RefreshUpdateControls();
            return;
        }
        Exit();
    }

    private async Task CheckForAppUpdateAsync()
    {
        if (_updateState is UpdateState.Checking or UpdateState.Downloading or UpdateState.Unsupported) return;
        _nextUpdateCheck = DateTimeOffset.UtcNow.AddHours(6);
        _updateState = UpdateState.Checking;
        RefreshUpdateControls();
        try
        {
            _availableUpdate = await AppUpdates.CheckAsync(_updateLifetime.Token);
            if (_updateLifetime.IsCancellationRequested) return;
            _updateState = _availableUpdate is null ? UpdateState.Current : UpdateState.Available;
        }
        catch (PlatformNotSupportedException)
        {
            if (_updateLifetime.IsCancellationRequested) return;
            _updateState = UpdateState.Unsupported;
        }
        catch (Exception ex)
        {
            if (_updateLifetime.IsCancellationRequested) return;
            Log.Write("App update check failed: " + ex.Message);
            _updateState = UpdateState.CheckFailed;
        }
        RefreshUpdateControls();
    }
}
