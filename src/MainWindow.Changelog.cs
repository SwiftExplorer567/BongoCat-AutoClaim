using BongoCatAutoClaim.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace BongoCatAutoClaim;

public sealed partial class MainWindow
{
    private IReadOnlyList<ReleaseNotes> _releaseNotes = [];
    private bool _loadingReleaseNotes;

    private void TranslateChangelog()
    {
        string? selected = ChangelogVersionBox.SelectedItem as string;
        ChangelogHeading.Text = T("Sürüm notları", "Release notes");
        AutomationProperties.SetName(ChangelogVersionBox, T("Sürüm", "Version"));
        _releaseNotes = ReleaseNotes.ForLanguage(Tr);
        string[] versions = _releaseNotes.Select(note => note.Version).ToArray();

        _loadingReleaseNotes = true;
        ChangelogVersionBox.ItemsSource = versions;
        int selectedIndex = Array.IndexOf(versions, selected ?? AppUpdates.CurrentVersion.ToString(3));
        ChangelogVersionBox.SelectedIndex = selectedIndex >= 0 ? selectedIndex : versions.Length > 0 ? 0 : -1;
        _loadingReleaseNotes = false;
        ShowReleaseNotes();
    }

    private void OnOpenChangelogClick(object sender, RoutedEventArgs e) =>
        OpenProjectPanel(ChangelogView, _homeLink ?? OpenAboutLink);

    private void OnChangelogVersionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loadingReleaseNotes) ShowReleaseNotes();
    }

    private void ShowReleaseNotes()
    {
        int index = ChangelogVersionBox.SelectedIndex;
        ChangelogItems.ItemsSource = index >= 0 && index < _releaseNotes.Count
            ? _releaseNotes[index].Changes
            : new[] { T("Sürüm notu bulunamadı.", "No release notes available.") };
    }
}
