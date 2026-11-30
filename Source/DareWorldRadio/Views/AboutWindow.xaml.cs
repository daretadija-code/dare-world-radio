using System.Windows;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class AboutWindow : Window
{
    private readonly LocalizationService _loc;
    private readonly LogService? _log;

    public AboutWindow(LocalizationService loc, LogService? log = null)
    {
        InitializeComponent();
        _loc = loc;
        _log = log;
        DataContext = loc;
    }

    private void ViewLicenseButton_Click(object sender, RoutedEventArgs e)
    {
        var licenseWindow = new LicenseWindow(_loc, _log) { Owner = this };
        licenseWindow.ShowDialog();
    }

    private void EmailButton_Click(object sender, RoutedEventArgs e)
    {
        LicenseContentProvider.TryOpenExternalUri($"mailto:{LicenseContentProvider.AuthorEmail}", _log);
    }

    private void TelegramButton_Click(object sender, RoutedEventArgs e)
    {
        LicenseContentProvider.TryOpenExternalUri(LicenseContentProvider.AuthorTelegramUrl, _log);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
