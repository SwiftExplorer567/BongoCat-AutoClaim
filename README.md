<p align="center">
  <img src="assets/banner.png" alt="BongoCat AutoClaim: Bongo Cat chests open themselves" width="100%">
</p>

<p align="center">
  <a href="https://github.com/SwiftExplorer567/BongoCat-AutoClaim/releases/latest"><img src="https://img.shields.io/github/v/release/SwiftExplorer567/BongoCat-AutoClaim?style=flat-square&label=release&color=1E2A5A" alt="Latest release"></a>
  <a href="https://github.com/SwiftExplorer567/BongoCat-AutoClaim/releases"><img src="https://img.shields.io/github/downloads/SwiftExplorer567/BongoCat-AutoClaim/total?style=flat-square&color=1E2A5A" alt="Downloads"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-1E2A5A?style=flat-square" alt="Windows 10 and 11">
  <img src="https://img.shields.io/badge/.NET-10-1E2A5A?style=flat-square" alt=".NET 10">
  <a href="LICENSE"><img src="https://img.shields.io/github/license/SwiftExplorer567/BongoCat-AutoClaim?style=flat-square&color=1E2A5A" alt="MIT License"></a>
</p>

<p align="center">
  <a href="https://github.com/SwiftExplorer567/BongoCat-AutoClaim/releases/latest/download/BongoCatAutoClaim.exe"><img src="https://img.shields.io/badge/Download-BongoCatAutoClaim.exe-F4B942?style=for-the-badge" alt="Download BongoCatAutoClaim.exe"></a>
</p>

<p align="center">
  <a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3843814481">Steam guide</a>
  &nbsp;·&nbsp;
  <a href="#quick-start">Quick start</a>
  &nbsp;·&nbsp;
  <a href="#game-automation">Game automation</a>
  &nbsp;·&nbsp;
  <a href="#faq">FAQ</a>
  &nbsp;·&nbsp;
  <a href="#türkçe">Türkçe</a>
</p>

<br>

Bongo Cat gives you a Cosmetic and an Emote chest every 30 minutes, but only if you click the popup. **AutoClaim makes the game claim them by itself the second the timer hits `00:00`.** No auto-clicker, no macro, your mouse stays free — plus optional background duplicate exchange, Paw Pass claiming, local chest statistics and in-app updates.

<p align="center">
  <img src="assets/screenshot.png" width="48%" alt="BongoCat AutoClaim home screen in English">
  &nbsp;
  <img src="assets/screenshot-tr.png" width="48%" alt="BongoCat AutoClaim home screen in Turkish">
</p>

## Features

<table>
  <tr>
    <td width="33%" valign="top"><b>Hands-off claiming</b><br>Nothing moves your mouse or presses keys. Keep gaming or working while chests open on time.</td>
    <td width="33%" valign="top"><b>Fair</b><br>You still need 1,000 taps. No extra chests or drops — only the ones you earned.</td>
    <td width="33%" valign="top"><b>Survives updates</b><br>When Steam updates Bongo Cat, the patch is automatically restored from the system tray.</td>
  </tr>
  <tr>
    <td valign="top"><b>Optional automation</b><br>Auto-slot and exchange full duplicate batches in the background, or auto-claim earned Paw Pass rewards.</td>
    <td valign="top"><b>Live timers &amp; stats</b><br>Track Cosmetic and Emote chest countdowns (including tray hover), local totals and recent openings.</td>
    <td valign="top"><b>Native Windows 11 UI</b><br>Fluent design with custom accent color, global shortcuts, in-app updates, one-click restore, English &amp; Turkish.</td>
  </tr>
</table>

<p align="center">
  <img src="assets/screenshot-stats.png" width="32%" alt="Chest statistics and opening history">
  &nbsp;
  <img src="assets/screenshot-preferences.png" width="32%" alt="App preferences and optional game automation">
  &nbsp;
  <img src="assets/screenshot-about.png" width="32%" alt="About, in-app updates and diagnostics">
</p>

## Quick start

1. **Download** [`BongoCatAutoClaim.exe`](https://github.com/SwiftExplorer567/BongoCat-AutoClaim/releases/latest/download/BongoCatAutoClaim.exe). Nothing to install.
2. **Run it.** It finds your Bongo Cat folder, saves a backup and turns auto-claim on.
3. **Restart the game** if it was open. There's a button for it.

When the top card says **Auto-claim is on**, you're done. Close the window and it keeps watching from the system tray.

> [!NOTE]
> The exe isn't code-signed, so Windows SmartScreen may show "unknown publisher". The full source is here, and you can [build it yourself](#build-from-source).

## Game automation

In **Settings → App preferences → Game automation**, turn on each optional feature and click **Apply**. Both options start **off** and take effect while the auto-claim patch is active on a supported Bongo Cat build:

- **Claim Paw Pass rewards** — triggers the game's **Claim All** action when you open or select a pass, collecting earned and claimable rewards.
- **Auto-slot and exchange duplicates** — runs automatically in the background while **Exchange** is closed and slots are empty. Every few seconds it checks both **Cosmetic** and **Emote** duplicates and submits full batches using the game's own exchange routine (never collides with chest openings or Paw Pass claims). Keep **Allow autoslot favourites** off and **Exclude event items** on in Bongo Cat so favourites and event items stay protected.

## Statistics, preferences and updates

- **Statistics** — displays total, separate Cosmetic and Emote counts, a paginated history of recent openings stored locally on your device, and an **Open Steam history** shortcut to view exact dropped item names.
- **App preferences** — pick a Windows or custom accent color (applies on next launch), bind optional global shortcuts (`Ctrl+Shift+F6`–`F11`), start paused, or reset preferences. Hover over the system tray icon to see live chest countdowns.
- **About & in-app updates** — checks GitHub for new stable `vMAJOR.MINOR.PATCH` releases, verifies and installs updates with automatic rollback on launch failure, shows embedded [English](CHANGELOG.md) / [Turkish](CHANGELOG.tr.md) release notes, opens local session logs, copies a diagnostic summary, and links to [Buy Me a Coffee](https://buymeacoffee.com/hasanjws).

## How it works

```mermaid
flowchart LR
    A([Chest timer hits 00:00]) --> B{1,000 taps?}
    B -- yes --> C([Chest claimed])
    B -- not yet --> D[Keeps checking] --> C
    E([Steam updates the game]) --> F[AutoClaim sees the new file] --> G([Patch put back])
```

<details>
<summary><b>Technical details</b></summary>

<br>

Bongo Cat is a Unity (Mono) game. Chest timers live in `BongoCat.Shop` inside `BongoCat_Data\Managed\Assembly-CSharp.dll`. When a chest comes off cooldown, `OnChestReady()` only shows the popup (`_shopVisuals.Show()`) and waits for a click (`OnClick()` → `_shopItem.Buy()`).

AutoClaim patches two methods in place for chest claiming:

1. **`BongoCat.Shop::OnChestReady()`**: after `SendChestReady(true)`, it runs
   ```csharp
   if (this.CanGetShownChest)
   {
       this._shopVisuals.Show();
       this._shopItem.Buy();
   }
   ```
   `CanGetShownChest` checks `ChestIsReady && CanAffordChest && ShowChestSetting.Value`, so a chest is only bought when it's off cooldown, affordable and enabled in the game's settings.

2. **`BongoCat.Shop+<TimerUpdate>d__42::MoveNext()`**: drops the `!this._shopVisuals.IsShown` check on the fallback branch, so `OnChestReady()` keeps firing while the popup is already on screen and you're still collecting taps.

Optional game automation (`GameAutomationPatch.cs`) uses `Mono.Cecil` only against a hash-verified `Assembly-CSharp.dll` backup:
- **Paw Pass**: hooks `BongoCat.PawPass.PawPassManager::ShowPass` to call `ClaimAll()` when no other inventory exchange is active.
- **Background duplicate exchange**: adds a lightweight 5-second interval check on `BongoCat.Pets::Update` that checks `ItemExchange::CanFillExchangeWithDuplicates` for Cosmetics and Emotes while Exchange is closed, slots duplicates via `SlotDuplicates()`, and starts the game's own `ItemExchange::ExchangeRoutine` on `Pets.Instance`.

The patched image is verified before writing to disk, and the unmodified original is preserved as `Assembly-CSharp.dll.bak`.

</details>

<details>
<summary><b>Signing GitHub releases (maintainers)</b></summary>

<br>

To enable publisher verification, create a GitHub Actions variable named `RELEASE_SIGNING_PUBLIC_KEY` with a base64 DER SubjectPublicKeyInfo RSA public key and a secret named `RELEASE_SIGNING_PRIVATE_KEY` with its matching base64 DER PKCS#8 private key (2048–8192 bits). Tagged builds embed only the public key and publish a detached `BongoCatAutoClaim.exe.sig`.

</details>

## FAQ

<details>
<summary><b>How do I go back to the original game?</b></summary>
<br>
Click <b>Restore original</b>. Verifying game files in Steam does the same.
</details>

<details>
<summary><b>Does it change anything else?</b></summary>
<br>
By default, it only changes what happens when a chest becomes ready — taps are spent the same way as a manual click. Optional Paw Pass claiming and background duplicate exchange start off and only activate if you enable them under <b>App preferences → Game automation</b>.
</details>

<details>
<summary><b>Why is the exe about 90 MB?</b></summary>
<br>
It bundles .NET 10 and the Windows App SDK, so you don't have to install anything else.
</details>

<details>
<summary><b>Is it safe for my account?</b></summary>
<br>
It modifies one local game file using the game's own actions. It's still a modification, so use it at your own risk.
</details>

<details>
<summary><b>Command-line options</b></summary>
<br>

| Flag | What it does |
| --- | --- |
| `--minimized` | Start hidden in the system tray (used by "Start with Windows") |
| `--once` | Check and patch once without a window, then exit |

</details>

## Build from source

Built with [WinUI 3](https://github.com/microsoft/WindowsAppSDK) on .NET 10, with [H.NotifyIcon](https://github.com/HavenDV/H.NotifyIcon) for the tray icon, [Windows Community Toolkit](https://github.com/CommunityToolkit/Windows) settings cards and [Mono.Cecil](https://github.com/jbevain/cecil). You need the [.NET 10 SDK](https://dotnet.microsoft.com/download):

```cmd
build.bat
```

The single-file exe lands in `dist\`. For ARM PCs, run `set RID=win-arm64` first.

Icons, the banner and the social preview are rendered from the SVGs in `assets/` by `tools/generate_assets.py` (`pip install resvg-py pillow`).

## Türkçe

<details>
<summary><b>Türkçe açıklama</b></summary>

<br>

Steam'deki Bongo Cat için otomatik sandık toplayıcı. Sayaç `00:00` olduğunda sandığa tıklamana gerek kalmadan oyun sandığı kendisi alır. Fareni ya da klavyeni kullanmaz.

**Kurulum**

1. [`BongoCatAutoClaim.exe`](https://github.com/SwiftExplorer567/BongoCat-AutoClaim/releases/latest/download/BongoCatAutoClaim.exe) dosyasını indir. Kurulum gerekmez.
2. Çalıştır. Bongo Cat klasörünü kendisi bulur, yedek alır ve otomatik toplamayı açar.
3. Oyun açıksa **Yeniden başlat** butonuna bas.

Üstteki kartta **Otomatik toplama açık** yazıyorsa her şey hazır. Pencereyi kapatsan da sistem tepsisinden çalışmaya devam eder.

- Yine 1.000 vuruş gerekir, fazladan sandık vermez.
- Steam oyunu güncellediğinde yama otomatik olarak geri yüklenir.
- **Orijinale dön** butonu oyun dosyasını tek tıkla eski haline getirir.
- Arayüz Türkçe ve İngilizce, Ayarlar'daki Dil seçeneğinden değiştirilebilir.
- **Ayarlar → Uygulama tercihleri → Oyun otomasyonu** altından isteğe bağlı olarak **Paw Pass ödüllerini alma** (pass açıldığında) ve **Kopyaları otomatik takas etme** (takas ekranı kapalıyken arka planda) özelliklerini açabilirsin. Otomatik takas için oyunda favorileri dahil etme kapalı, etkinlik eşyalarını hariç tutma açık olmalıdır.
- **İstatistikler** ekranında toplam, kozmetik ve emote sandık sayılarını ve son açılış geçmişini görebilirsin; eşya adları için **Steam geçmişini aç** bağlantısı bulunur.
- **Hakkında** ekranından yeni sürümleri indirip uygulama içinden güncelleyebilir, sürüm notlarına, yerel günlüklere ve [Buy Me a Coffee](https://buymeacoffee.com/hasanjws) destek bağlantısına ulaşabilirsin. [Türkçe değişiklik günlüğü](CHANGELOG.tr.md) tüm sürüm notlarını içerir.
- **Ayarlar → Uygulama tercihleri** ekranından vurgu rengini, kısayolları ve duraklatılmış açılışı ayarlayabilirsin. Sandık süreleri sistem tepsisi simgesinin üzerine gelince görünür.

</details>

---

<p align="center">
  <sub>MIT License · Not affiliated with Irox Games, the makers of Bongo Cat, or with Valve.</sub>
</p>
