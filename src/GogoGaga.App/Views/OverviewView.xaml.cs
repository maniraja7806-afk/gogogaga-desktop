using System.Windows;
using System.Windows.Controls;
using GogoGaga.Core.Interfaces;

namespace GogoGaga.App.Views;

public partial class OverviewView : System.Windows.Controls.UserControl
{
    private readonly INotificationService _notifications;
    private readonly IStorageRepository _repository;

    public OverviewView(INotificationService notifications, IStorageRepository repository)
    {
        InitializeComponent();
        _notifications = notifications;
        _repository = repository;
        Loaded += async (_, _) => await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        await _notifications.MarkAllReadAsync();
        NotificationsList.ItemsSource = await _notifications.GetHistoryAsync(40);
        ActivitiesList.ItemsSource = await _repository.GetRecentActivitiesAsync(40);
    }

    private void OnLaunchTab(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string tab)
            ((App)System.Windows.Application.Current).OpenDashboardTab(tab);
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async void OnClearNotificationsClick(object sender, RoutedEventArgs e)
    {
        await _notifications.ClearAsync();
        await RefreshAsync();
    }
}
