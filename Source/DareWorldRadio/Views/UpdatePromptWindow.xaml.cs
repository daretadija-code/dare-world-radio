using System.Windows;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class UpdatePromptWindow : Window
{
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private readonly UpdateReleaseInfo _release;

    public bool UserConfirmedUpdate { get; private set; }

    public UpdatePromptWindow(
        UpdateReleaseInfo release,
        string currentVersion,
        LocalizationService loc,
        AccessibilityService a11y)
    {
        InitializeComponent();
        _release = release;
        _loc = loc;
        _a11y = a11y;

        DataContext = loc;
        FlowDirection = loc.CurrentFlowDirection;
        Language = loc.CurrentXmlLanguage;

        PromptMessageText.Text = _loc["Update_StartupPromptMessage"];
        VersionDetailText.Text = _loc.Format("Update_VersionCompare", currentVersion, release.Version);
        YesButton.Content = _loc["Btn_Yes"];
        System.Windows.Automation.AutomationProperties.SetName(YesButton, _loc["Btn_Yes"]);
        NoButton.Content = _loc["Btn_No"];
        System.Windows.Automation.AutomationProperties.SetName(NoButton, _loc["Btn_No"]);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _a11y.PushModalLiveRegions(PromptLivePoliteText, PromptLiveAssertiveText);
        YesButton.Focus();
        _a11y.Announce($"{PromptMessageText.Text} {VersionDetailText.Text}", assertive: true);
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _a11y.PopModalLiveRegions(PromptLivePoliteText, PromptLiveAssertiveText);
    }

    private void YesButton_Click(object sender, RoutedEventArgs e)
    {
        UserConfirmedUpdate = true;
        DialogResult = true;
        Close();
    }

    private void NoButton_Click(object sender, RoutedEventArgs e)
    {
        UserConfirmedUpdate = false;
        DialogResult = false;
        Close();
    }
}
