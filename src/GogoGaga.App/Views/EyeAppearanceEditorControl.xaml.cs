using System.Windows;
using GogoGaga.Domain.Models;
using GogoGaga.Mascot.Engine;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class EyeAppearanceEditorControl : System.Windows.Controls.UserControl
{
    public EyeAppearanceEditorControl()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SyncPreview();
    }

    private void OnAnyColorChanged(object? sender, string e)
    {
        SyncPreview();
    }

    public void SyncPreview(MascotEngineController? controller = null, EyePreset? eyePreset = null, MascotPreset? mascotPreset = null)
    {
        if (controller != null)
            AppearancePreviewMascot.Controller = controller;
        if (eyePreset != null)
            AppearancePreviewMascot.EyePreset = eyePreset;
        if (mascotPreset != null)
            AppearancePreviewMascot.MascotPreset = mascotPreset;

        if (DataContext is MascotAppearanceViewModel vm)
        {
            AppearancePreviewMascot.Appearance = vm.LiveConfig;
            AppearancePreviewMascot.InvalidateAnimationFrame();
        }
    }
}
