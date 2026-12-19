using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.UI.Theming;

namespace GogoGaga.App;

public partial class CustomBannerWindow : Window
{
    private readonly DispatcherTimer _autoHideTimer;
    public event EventHandler? BannerClicked;

    public CustomBannerWindow()
    {
        InitializeComponent();
        _autoHideTimer = new DispatcherTimer();
        _autoHideTimer.Tick += (_, _) =>
        {
            _autoHideTimer.Stop();
            Hide();
        };
    }

    public void ShowBanner(CustomBannerItem item)
    {
        BannerTitleText.Text = string.IsNullOrWhiteSpace(item.Title) ? "GogoGaga" : item.Title;
        BannerTitleText.Visibility = string.IsNullOrWhiteSpace(item.Title) ? Visibility.Collapsed : Visibility.Visible;
        BannerMessageText.Text = string.IsNullOrWhiteSpace(item.Message) ? "Notice" : item.Message;

        var accent = ThemeManager.ParseColor(item.AccentColorHex, System.Windows.Media.Color.FromRgb(0x85, 0x85, 0xFF));
        var accentBrush = new SolidColorBrush(accent);
        accentBrush.Freeze();
        BannerAccentDot.Fill = accentBrush;

        if (item.Style == MessageBannerStyle.Minimal)
        {
            BannerCard.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x29, 0x34, 0x47));
            BannerCard.Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 2, Opacity = 0.35, Color = Colors.Black };
        }
        else if (item.Style == MessageBannerStyle.SubtleGlow)
        {
            BannerCard.BorderBrush = accentBrush;
            BannerCard.Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 0, Opacity = 0.65, Color = accent };
        }
        else
        {
            BannerCard.BorderBrush = accentBrush;
            BannerCard.Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 2, Opacity = 0.4, Color = Colors.Black };
        }

        UpdateLayout();
        PositionBanner(item.Position);
        Show();

        _autoHideTimer.Stop();
        if (!item.IsPinned)
        {
            _autoHideTimer.Interval = TimeSpan.FromSeconds(Math.Clamp(item.DurationSeconds, 1, 60));
            _autoHideTimer.Start();
        }
    }

    private void PositionBanner(MessageBannerPosition pos)
    {
        var wa = SystemParameters.WorkArea;
        double w = ActualWidth > 0 ? ActualWidth : 340;
        double h = ActualHeight > 0 ? ActualHeight : 84;

        switch (pos)
        {
            case MessageBannerPosition.TopCenter:
                Left = wa.Left + (wa.Width - w) * 0.5;
                Top = wa.Top + 12;
                break;
            case MessageBannerPosition.TopRight:
                Left = wa.Right - w - 14;
                Top = wa.Top + 14;
                break;
            case MessageBannerPosition.BottomRight:
                Left = wa.Right - w - 14;
                Top = wa.Bottom - h - 14;
                break;
            default: // BelowNotch
                Left = wa.Left + (wa.Width - w) * 0.5;
                Top = wa.Top + 74;
                break;
        }
    }

    private void OnBannerClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        BannerClicked?.Invoke(this, EventArgs.Empty);
        _autoHideTimer.Stop();
        Hide();
    }
}
