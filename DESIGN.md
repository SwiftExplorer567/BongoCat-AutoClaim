---
version: alpha
name: "Bongo Cat AutoClaim"
description: "A Windows tray utility with Fluent cards and a compact chest journal."
omitted:
  - section: colors
    reason: "WinUI theme resources and the Windows accent own the light, dark, and high-contrast palettes."
  - section: rounded
    reason: "Content cards use a 14-DIP corner radius and native controls keep their WinUI shape."
typography:
  sans:
    fontFamily: "Segoe UI Variable, Segoe UI"
spacing:
  panel-gutter: "24px"
  card-padding: "20px"
  card-gap: "8px"
components:
  button: {}
  card: {}
  dialog: {}
  settings-card: {}
  navigation-link: {}
---

# Bongo Cat AutoClaim design

## Overview

### Creative North Star

Keep the familiar Windows tray utility appearance. Use a lightly tinted status surface to bring game actions together. The paired timers use a ring beside a large countdown, and the chest journal echoes their numeric typography. About uses the same restrained tint with the existing project icon.

### Product context and register

The app serves Bongo Cat players on Windows. Home owns game status and controls, Statistics owns local activity, About owns releases, diagnostics, project links and the donation link. Release Notes opens from About. App Preferences groups appearance, shortcuts and paused startup. Each view follows the saved English or Turkish setting. The WinUI application theme and shared card style in `src/App.xaml` own the runtime tokens.

## Colors

Use the Windows accent by default for primary actions and the total count. A locally saved accent uses the same WinUI resource roles and applies on next launch. Use WinUI text-fill, card-fill, and stroke resources for contrast across light, dark, and high-contrast themes. Reserve caution color for data availability problems.

## Typography

Use Fluent’s body and caption styles. Set status and About titles at 22 DIP, with Segoe UI Variable Display at 27 DIP for countdowns and category totals. Format numbers and dates in the active UI locale.

## Layout

Keep the 24-DIP content gutter, use 8-DIP spacing between cards, and group related settings within one surface. The title bar stays visible above a compact panel. Views fit within the visible work area and only scale down when space runs short. Use flexible columns for journal totals and timestamps. Fill the usable window height with history rows before paginating. The position label shows the visible record range when paging is needed.

## Elevation & Depth

Mica sits behind the app. Tinted cards with a thin theme stroke define the reading order and group actions.

## Shapes

Use 14-DIP content card corners and compact rounded status labels. Timer rings remain circular.

## Components

### Foundational visual states

Use built-in WinUI focus, pressed, and disabled states. Describe unavailable history and failed update checks with text.

### Buttons and actions

Use an accent button for installing the update and a hyperlink for leaving the app. The same update control displays the check or install action, and a progress ring indicates activity.

### Navigation and data display

Use icon-and-label buttons in the Home footer and a native Back button on secondary views. Restore focus to the link that opened the view. Page Up and Page Down move through Statistics, and focus moves to an available control at page boundaries. Release Notes returns to About. Journal entries pair the chest type with local time, ordered newest first. A SettingsCard beneath the Home status links to About when an update is available.

### Forms and overlays

Use WinUI controls for settings and ContentDialog for folder-selection errors. Keep update status with its action and use a polite accessibility announcement for status changes.

### Iconography

Reuse the project logo in the title bar and About. Use Windows glyphs for functional imagery and visible text for actions.

### Motion

Use native WinUI motion for loading feedback.

### Content and data visualization

State what the chest history measures and where the data is stored. A failed update offers a retry. The About card identifies Buy Me a Coffee as the donation destination.
