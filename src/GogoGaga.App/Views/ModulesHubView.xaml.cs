using System.Windows;
using System.Windows.Controls;

namespace GogoGaga.App.Views;

public partial class ModulesHubView : System.Windows.Controls.UserControl
{
    public sealed record ModuleDirectoryItem(string Route, string Title, string Icon, string Category, string Description);

    private static readonly IReadOnlyList<ModuleDirectoryItem> AllModules =
    [
        new("Mascot Studio", "Mascot & Eyes Studio", "◉", "Companion", "14 animated eye styles including Lumi, cursor-following physics, and expressions."),
        new("Notch Studio", "Notch & Edge Light Studio", "▭", "Companion", "Vertical Mascot Notch, Slim Status Notch, shapes, free horizontal positioning, and Edge Light."),
        new("Mini Widgets", "Mini Widgets", "⊞", "Companion", "Configure lightweight clock, CPU, memory, and calendar tiles."),
        new("Profiles", "Personalization Profiles", "◫", "Companion", "Switch instant Study, Gaming, Work, Relax, Presentation, or custom profiles."),

        new("System Monitor", "System Monitor", "▤", "System", "Live 60-second CPU, RAM, Disk, Wi-Fi, Battery, Volume graphs & Top Processes."),
        new("Focus Radar", "Focus Radar", "◎", "Productivity", "Application usage tracker, Pomodoro timer, and daily productivity insights."),
        new("Clipboard", "Clipboard History", "❏", "Productivity", "Search, pin, categorize, and restore recent text, links, and images."),
        new("Notes", "Notes & Checklists", "✎", "Productivity", "Autosaving rich notes, checklists, colour tags, and quick capture."),
        new("Links & Search", "Links & Quick Search", "🌐", "Productivity", "Bookmarks manager and quick web search across custom engines."),
        new("Calendar", "Calendar & Reminders", "▦", "Productivity", "Schedule upcoming events, recurring reminders, and agenda view."),
        new("Command Palette", "Command Palette", "⌘", "Productivity", "Quick keyboard launcher and action runner (Ctrl+Space)."),

        new("File Shelf", "Smart File Drop 2.0", "▥", "Files", "Park files temporarily with previews, collections, and drag-out support."),
        new("GogoGaga Drop", "GogoGaga Drop (LAN Wi-Fi)", "⇅", "Files", "Transfer files locally between PC and phone via QR code over Wi-Fi."),
        new("Cross-Device Clipboard", "Cross-Device Clipboard", "📱", "Files", "Encrypted local QR device pairing and clipboard sharing."),
        new("Smart Desktop Search", "Smart Desktop Search", "🔎", "Files", "Fast local search across documents, images, notes, bookmarks, and apps."),
        new("Backup & Restore", "Backup & Restore", "💾", "Files", "Export/import JSON profiles and create local SQLite database backups."),

        new("Music Player", "Local Music Player", "♫", "Utilities", "Play local audio playlists with shuffle, repeat, and album artwork."),
        new("Weather & Converter", "Weather & Unit Converter", "☀", "Utilities", "Live local forecasts, unit conversions, and currency exchange rates."),
        new("Calculator & Timer", "Calculator & Timers", "⏱", "Utilities", "Scientific expression evaluator, countdowns, and stopwatches."),
        new("Notifications", "Smart Notification Center", "🔔", "System", "Grouped alert history, Do Not Disturb, and notification categories."),
        new("Battery Saver", "Battery & Performance Saver", "🔋", "System", "Adaptive frame rate, polling, and power-conscious optimization modes."),
        new("Desktop Integrations", "Desktop Integrations", "⚡", "System", "Configure Live Island triggers for music, timers, transfers, and capture."),
        new("Edge Gestures", "Desktop Edge Gestures", "✋", "System", "Customize top-edge reveal, hold quick actions, and scroll-to-volume."),
        new("Capture & System", "Capture & System Controls", "📷", "Utilities", "Screenshots, screen recording, and quick Windows settings links."),
        new("Developer Utilities", "Developer Utilities", "⌨", "Utilities", "JSON formatter, Base64/UUID/Hash tools, Regex tester, and color picker."),
        new("Files, Apps & Extras", "Files, Apps & Extras", "✦", "Utilities", "App shortcuts, world clock cities, batch rename, and extra utilities."),
        new("File Converter", "Image File Converter", "⇄", "Files", "Lossless & quality local conversion between PNG, JPG, WebP, and BMP."),
        new("Custom Banners", "Custom Message Banner", "⚑", "Companion", "Create non-intrusive floating desktop banners with position and accent styling."),
        new("Module Manager", "Advanced Module Manager", "◩", "Companion", "Enable/disable modules, reorder navigation shortcuts, and toggle notch items."),
        new("AI Coding Monitor", "AI Coding Activity Monitor", "⚡", "Developer", "Opt-in local IDE and CLI coding activity detection (VS Code, VS, Claude, Codex)."),
        new("Game Mode", "Game Mode HUD", "🎮", "System", "Lightweight click-through overlay monitoring CPU, RAM, GPU, Network & Thermal."),
        new("Analytics & Revenue", "Website Analytics & Revenue", "📈", "Business", "Track website traffic and revenue via configured JSON connectors or manual ledger.")
    ];

    public ModulesHubView()
    {
        InitializeComponent();
        ModulesItemsControl.ItemsSource = AllModules;
    }

    private void OnSearchModulesChanged(object sender, TextChangedEventArgs e)
    {
        string q = SearchModulesBox.Text?.Trim() ?? string.Empty;
        SearchModulesPlaceholder.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;

        ModulesItemsControl.ItemsSource = string.IsNullOrWhiteSpace(q)
            ? AllModules
            : AllModules.Where(m =>
                m.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.Category.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.Description.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void OnModuleCardClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string route)
            ((App)System.Windows.Application.Current).OpenDashboardTab(route);
    }
}
