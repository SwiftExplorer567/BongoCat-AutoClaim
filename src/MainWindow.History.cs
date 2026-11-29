using System.Globalization;
using BongoCatAutoClaim.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace BongoCatAutoClaim;

internal sealed record ActivityRow(string Title, string ObservedAt, double DividerOpacity);

public sealed partial class MainWindow
{
    private readonly ChestActivity _chestActivity = new();
    private IReadOnlyList<ChestOpening> _recentOpenings = [];
    private int _historyPageSize = 1;
    private int _historyAnchor;
    private bool _historyLayoutQueued;

    private void RefreshChestHistory()
    {
        var history = _chestActivity.History;
        var culture = CultureInfo.GetCultureInfo(Tr ? "tr-TR" : "en-US");
        StatsTotal.Text = history.Total.ToString("N0", culture);
        ToolTipService.SetToolTip(StatsTotal, StatsTotal.Text);
        StatsCosmetic.Text = history.Cosmetic.ToString("N0", culture);
        StatsEmote.Text = history.Emote.ToString("N0", culture);
        StatsStorageWarning.Visibility = _chestActivity.StorageError ? Visibility.Visible : Visibility.Collapsed;

        if (!ReferenceEquals(_recentOpenings, history.Recent) && _historyAnchor > 0 &&
            _historyAnchor < _recentOpenings.Count)
        {
            // Follow the same opening while browsing older records. The first page follows the latest entries.
            var anchor = _recentOpenings[_historyAnchor];
            for (int i = 0; i < history.Recent.Count; i++)
            {
                if (history.Recent[i] != anchor) continue;
                _historyAnchor = i;
                break;
            }
        }

        _recentOpenings = history.Recent;
        _historyAnchor = Math.Clamp(_historyAnchor, 0, Math.Max(0, _recentOpenings.Count - 1));
        ShowHistoryPage();
    }

    private void OnHistoryLayoutUpdated(object? sender, object e)
    {
        if (_historyLayoutQueued || !ReferenceEquals(_openProjectPanel, StatsView) ||
            RecentOpenings.Items.Count == 0 || RecentOpenings.ActualHeight <= 0 || ProjectContent.ActualWidth <= 0)
        {
            return;
        }

        // Use the width-limited scale, so a temporary tall list cannot shrink itself into reporting more room.
        double scale = Math.Min(1, Root.ActualWidth / ProjectContent.ActualWidth);
        if (scale <= 0) return;
        double available = (Root.ActualHeight - AppTitleBar.ActualHeight) / scale;
        double fixedContent = ProjectContent.ActualHeight - RecentOpenings.ActualHeight;
        double rowHeight = RecentOpenings.ActualHeight / RecentOpenings.Items.Count;
        int size = Math.Clamp((int)Math.Floor((available - fixedContent + 0.25) / rowHeight),
            1, _recentOpenings.Count);
        if (size == _historyPageSize) return;

        var openings = _recentOpenings;
        _historyLayoutQueued = DispatcherQueue.TryEnqueue(() =>
        {
            _historyLayoutQueued = false;
            if (!ReferenceEquals(_openProjectPanel, StatsView) || !ReferenceEquals(openings, _recentOpenings)) return;
            _historyPageSize = size;
            ShowHistoryPage();
        });
    }

    private void ShowHistoryPage()
    {
        int count = _recentOpenings.Count;
        int first = (_historyAnchor / _historyPageSize) * _historyPageSize;
        int end = Math.Min(first + _historyPageSize, count);
        bool paged = count > _historyPageSize;
        bool hasPrevious = first > 0;
        bool hasNext = end < count;
        var focused = Root.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) : null;
        var culture = CultureInfo.GetCultureInfo(Tr ? "tr-TR" : "en-US");

        StatsEmpty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        RecentOpenings.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        HistoryPager.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        PreviousHistoryPage.Visibility = NextHistoryPage.Visibility = paged ? Visibility.Visible : Visibility.Collapsed;
        PreviousHistoryPage.IsEnabled = hasPrevious;
        NextHistoryPage.IsEnabled = hasNext;
        HistoryPageNumber.Text = paged
            ? $"{first + 1}–{end} / {count}"
            : T($"{count} kayıt", count == 1 ? "1 record" : $"{count} records");
        AutomationProperties.SetName(HistoryPageNumber, paged
            ? T($"{count} kayıttan {first + 1} ile {end} arası", $"Records {first + 1} through {end} of {count}")
            : HistoryPageNumber.Text);

        RecentOpenings.ItemsSource = _recentOpenings.Skip(first).Take(_historyPageSize)
            .Select((item, index) => new ActivityRow(
                item.Kind == ChestKind.Cosmetic ? T("Kozmetik sandık", "Cosmetic chest") : T("Emote sandığı", "Emote chest"),
                item.ObservedAt.ToLocalTime().ToString("g", culture),
                index == 0 ? 0 : 1)).ToArray();

        if (ReferenceEquals(focused, PreviousHistoryPage) && !hasPrevious)
            (hasNext ? NextHistoryPage : BackButton).Focus(FocusState.Programmatic);
        else if (ReferenceEquals(focused, NextHistoryPage) && !hasNext)
            (hasPrevious ? PreviousHistoryPage : BackButton).Focus(FocusState.Programmatic);
    }

    private bool MoveHistoryPage(int direction)
    {
        int first = (_historyAnchor / _historyPageSize) * _historyPageSize + direction * _historyPageSize;
        if (first < 0 || first >= _recentOpenings.Count) return false;
        _historyAnchor = first;
        ShowHistoryPage();
        return true;
    }

    private void OnPreviousHistoryPage(object sender, RoutedEventArgs e) => MoveHistoryPage(-1);

    private void OnNextHistoryPage(object sender, RoutedEventArgs e) => MoveHistoryPage(1);

    private void OnHistoryPageKey(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ReferenceEquals(_openProjectPanel, StatsView))
            args.Handled = MoveHistoryPage(sender.Key == VirtualKey.PageUp ? -1 : 1);
    }
}
