using BongoCatAutoClaim.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace BongoCatAutoClaim;

public sealed partial class MainWindow
{
    private bool _applyingGameAutomation;
    private bool _gameAutomationApplyFailed;

    private GameAutomationOptions SelectedGameAutomation =>
        (PawPassToggle.IsOn ? GameAutomationOptions.PawPass : GameAutomationOptions.None) |
        (DuplicateExchangeToggle.IsOn ? GameAutomationOptions.DuplicateExchange : GameAutomationOptions.None);

    private void TranslateGameAutomation()
    {
        GameAutomationHeading.Text = T("Oyun otomasyonu", "Game automation");
        PawPassCard.Header = T("Paw Pass ödüllerini al", "Claim Paw Pass rewards");
        PawPassCard.Description = T("Pass açıldığında kazanılmış ödülleri alır.", "Claims earned rewards when you open the pass.");
        DuplicateExchangeCard.Header = T("Kopyaları otomatik takas et", "Auto-slot and exchange duplicates");
        DuplicateExchangeCard.Description = T("Takas ekranını açmadan arka planda tam kopya gruplarını otomatik takas eder.",
            "Automatically trades full duplicate batches in the background without opening Exchange.");
        ToolTipService.SetToolTip(DuplicateExchangeToggle, T(
            "Oyunda favorileri dahil etme seçeneğini kapat ve etkinlik eşyalarını hariç tut. Takas ekranı kapalı ve slotlar boşken arka planda çalışır.",
            "In the game, turn off favorite inclusion and exclude event items. Runs in the background while Exchange is closed and slots are empty."));
        AutomationProperties.SetName(PawPassToggle, (string)PawPassCard.Header);
        AutomationProperties.SetName(DuplicateExchangeToggle, (string)DuplicateExchangeCard.Header);
        ApplyGameAutomationButton.Content = T("Uygula", "Apply");
    }

    private void UpdateGameAutomationControls()
    {
        bool supported = _service.AutomationSupported;
        bool ready = supported && !_applyingGameAutomation && _service.State is PatchState.Patched or PatchState.Unpatched;
        bool changes = SelectedGameAutomation != _settings.GameAutomation;
        bool pending = _service.State == PatchState.Patched && SelectedGameAutomation != _service.InstalledAutomation;
        PawPassToggle.IsEnabled = ready;
        DuplicateExchangeToggle.IsEnabled = ready;
        ApplyGameAutomationButton.IsEnabled = ready && (changes || pending);

        GameAutomationStatus.Text = _applyingGameAutomation
            ? T("Uygulanıyor…", "Applying…")
            : _service.State switch
            {
                PatchState.Checking => T("Oyun sürümü kontrol ediliyor…", "Checking the game version…"),
                PatchState.GameNotFound => T("Ana ekrandan oyun klasörünü seç.", "Select the game folder on Home."),
                PatchState.Error => T("Ana ekrandan oyun dosyalarını kontrol et.", "Check the game files on Home."),
                _ when !supported => T("Bu oyun sürümü henüz desteklenmiyor.", "This game build isn't supported yet."),
                _ when _gameAutomationApplyFailed => T("Ayarlar uygulanamadı. Yeniden dene.", "Couldn't apply the settings. Try again."),
                PatchState.Unpatched => T("Otomatik toplamayı açtığında devreye girer.", "Takes effect when you turn on auto-claim."),
                _ when changes || pending => T("Uygulama açık oyunu yeniden başlatır.", "Applying restarts the game if it is open."),
                _ => T("Ayarlar uygulandı.", "Settings applied.")
            };
    }

    private void OnGameAutomationToggled(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents || ApplyGameAutomationButton is null) return;
        _gameAutomationApplyFailed = false;
        UpdateGameAutomationControls();
    }

    private async void OnApplyGameAutomationClick(object sender, RoutedEventArgs e)
    {
        if (_applyingGameAutomation || !_service.AutomationSupported || _service.IsBusy) return;
        await SaveGameAutomationAsync(SelectedGameAutomation);
    }

    private async Task SaveGameAutomationAsync(GameAutomationOptions options)
    {
        _applyingGameAutomation = true;
        _gameAutomationApplyFailed = false;
        _service.RequestedAutomation = options;
        UpdateGameAutomationControls();
        try
        {
            if (_service.State == PatchState.Patched && _service.InstalledAutomation != options)
            {
                await _service.ApplyAsync(manual: true);
                if (_service.InstalledAutomation != options)
                {
                    _service.RequestedAutomation = _settings.GameAutomation;
                    _gameAutomationApplyFailed = true;
                    return;
                }
            }
            _settings.GameAutomation = options;
            _settings.Save();
        }
        finally
        {
            _applyingGameAutomation = false;
            UpdateGameAutomationControls();
        }
    }
}
