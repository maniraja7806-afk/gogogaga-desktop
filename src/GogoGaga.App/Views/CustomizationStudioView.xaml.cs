using System.IO;
using System.Windows;
using System.Windows.Controls;
using GogoGaga.Domain.Models;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class CustomizationStudioView : System.Windows.Controls.UserControl
{
    private readonly CustomizationStudioViewModel _vm;
    private readonly MascotStudioViewModel? _mascotVm;
    private readonly Dictionary<string, double> _categoryScrollOffsets = new(StringComparer.OrdinalIgnoreCase);
    private string _activeCategory = "Appearance";
    private bool _initializing;

    public CustomizationStudioView(CustomizationStudioViewModel vm)
        : this(vm, null)
    {
    }

    public CustomizationStudioView(CustomizationStudioViewModel vm, MascotStudioViewModel? mascotVm)
    {
        InitializeComponent();
        _vm = vm;
        _mascotVm = mascotVm;
        DataContext = vm;
        Loaded += async (_, _) =>
        {
            _initializing = true;
            try
            {
                await vm.LoadAsync();
                if (_mascotVm != null)
                {
                    await _mascotVm.LoadAsync();
                    QuickEyePresetCombo.ItemsSource = _mascotVm.EyePresets;
                    QuickEyePresetCombo.SelectedItem = _mascotVm.EyePresets.FirstOrDefault(x => x.Id == _mascotVm.ActiveEyePreset.Id)
                        ?? _mascotVm.ActiveEyePreset;
                    SettingsEyeAppearanceEditor.DataContext = _mascotVm.EyeAppearance;
                    SettingsEyeAppearanceEditor.Visibility = Visibility.Visible;
                    SettingsEyeAppearanceEditor.SyncPreview();
                }
                ShowCategory("Appearance");
            }
            finally
            {
                _initializing = false;
            }
        };
    }

    private void OnSelectCategory(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string category)
            ShowCategory(category);
    }

    private void ShowCategory(string category)
    {
        if (CategoryContentScrollViewer != null && !string.IsNullOrEmpty(_activeCategory))
        {
            _categoryScrollOffsets[_activeCategory] = CategoryContentScrollViewer.VerticalOffset;
        }
        _activeCategory = category;

        PanelAppearance.Visibility = category == "Appearance" ? Visibility.Visible : Visibility.Collapsed;
        PanelFloatingNotch.Visibility = category == "Floating Notch" ? Visibility.Visible : Visibility.Collapsed;
        PanelMascotAndEyes.Visibility = category == "Mascot & Eyes" ? Visibility.Visible : Visibility.Collapsed;
        PanelMusicAndMedia.Visibility = category == "Music & Media" ? Visibility.Visible : Visibility.Collapsed;
        PanelClipboard.Visibility = category == "Clipboard" ? Visibility.Visible : Visibility.Collapsed;
        PanelNotifications.Visibility = category == "Notifications" ? Visibility.Visible : Visibility.Collapsed;
        PanelSystemMonitor.Visibility = category == "System Monitor" ? Visibility.Visible : Visibility.Collapsed;
        PanelScreenTime.Visibility = category == "Screen Time" ? Visibility.Visible : Visibility.Collapsed;
        PanelModules.Visibility = category == "Modules" ? Visibility.Visible : Visibility.Collapsed;
        PanelAnimations.Visibility = category == "Animations" ? Visibility.Visible : Visibility.Collapsed;
        PanelEdgeLight.Visibility = category == "Edge Light" ? Visibility.Visible : Visibility.Collapsed;
        PanelPrivacy.Visibility = category == "Privacy" ? Visibility.Visible : Visibility.Collapsed;
        PanelAbout.Visibility = category == "About" ? Visibility.Visible : Visibility.Collapsed;

        foreach (var child in CategoryNavStack.Children.OfType<System.Windows.Controls.Button>())
        {
            bool active = string.Equals(child.Tag?.ToString(), category, StringComparison.OrdinalIgnoreCase);
            child.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            child.SetResourceReference(BorderBrushProperty, active ? "AccentBrush" : "GlassBorderBrush");
            child.SetResourceReference(BackgroundProperty, active ? "AccentSoftBrush" : "SurfaceAltBrush");
        }

        if (IsLoaded)
        {
            var visiblePanel = category switch
            {
                "Appearance" => PanelAppearance,
                "Floating Notch" => PanelFloatingNotch,
                "Mascot & Eyes" => PanelMascotAndEyes,
                "Music & Media" => PanelMusicAndMedia,
                "Clipboard" => PanelClipboard,
                "Notifications" => PanelNotifications,
                "System Monitor" => PanelSystemMonitor,
                "Screen Time" => PanelScreenTime,
                "Modules" => PanelModules,
                "Animations" => PanelAnimations,
                "Edge Light" => PanelEdgeLight,
                "Privacy" => PanelPrivacy,
                _ => PanelAbout
            };
            GogoGaga.Animations.AnimationHelpers.AnimatePageEntrance(visiblePanel, 165);
            if (CategoryContentScrollViewer != null)
            {
                double savedOffset = _categoryScrollOffsets.TryGetValue(category, out var off) ? off : 0.0;
                CategoryContentScrollViewer.ScrollToVerticalOffset(savedOffset);
            }
        }
    }

    private void OnFieldChanged(object sender, RoutedEventArgs e)
    {
        if (_initializing || !IsLoaded) return;
        _vm.MarkDirty();
    }

    private void OnTextFieldChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing || !IsLoaded) return;
        _vm.MarkDirty();
    }

    private void OnSliderFieldChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || !IsLoaded) return;
        _vm.MarkDirty();
    }

    private async void OnQuickEyePresetSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || !IsLoaded || _mascotVm == null) return;
        if (QuickEyePresetCombo.SelectedItem is EyePreset preset)
        {
            await _mascotVm.SelectEyePresetAsync(preset);
            _vm.EditableProfile.EyePresetId = preset.Id;
            _vm.MarkDirty();
            SettingsEyeAppearanceEditor.SyncPreview(null, _mascotVm.ActiveEyePreset, _mascotVm.ActiveMascotPreset);
        }
    }

    private void OnOpenSubStudio(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string tab)
            ((App)System.Windows.Application.Current).OpenDashboardTab(tab);
    }

    private void OnExportConfigClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "GogoGaga Config (*.json)|*.json", FileName = "gogogaga-profile.json" };
        if (dlg.ShowDialog() == true)
        {
            File.WriteAllText(dlg.FileName, _vm.ExportProfileJson());
            _vm.StatusMessage = "Exported configuration.";
        }
    }

    private async void OnImportConfigClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "GogoGaga Config (*.json)|*.json" };
        if (dlg.ShowDialog() == true)
            await _vm.ImportProfileJsonAsync(File.ReadAllText(dlg.FileName));
    }

    private async void OnBackupDbClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "SQLite Backup (*.db)|*.db", FileName = $"gogogaga_backup_{DateTime.Now:yyyyMMdd}.db" };
        if (dlg.ShowDialog() == true)
        {
            await _vm.BackupDbAsync(dlg.FileName);
            _vm.StatusMessage = "Database backed up.";
        }
    }

    private async void OnRestoreDbClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "SQLite Backup (*.db)|*.db" };
        if (dlg.ShowDialog() == true)
        {
            await _vm.RestoreDbAsync(dlg.FileName);
            _vm.StatusMessage = "Database restored. Reloading profile...";
            await _vm.LoadAsync();
        }
    }
}
