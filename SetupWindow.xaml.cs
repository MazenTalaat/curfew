using System;
using System.Windows;

namespace Curfew;

public partial class SetupWindow : Window
{
    private enum Step { Ask, Done }

    private readonly bool _uninstall;
    private Step _step = Step.Ask;

    public SetupWindow(bool uninstall)
    {
        InitializeComponent();
        _uninstall = uninstall;
        PathText.Text = @"%LOCALAPPDATA%\Programs\Curfew";
        PathText.ToolTip = Installer.Dir;

        if (uninstall)
        {
            Title = "Uninstall Curfew";
            Heading.Text = "Uninstall Curfew?";
            Body.Text = "This removes the app, its shortcuts and your saved settings. Any running timer is cancelled.";
            OptionsPanel.Visibility = Visibility.Collapsed;
            SecondaryBtn.Content = "Keep it";
            PrimaryBtn.Content = "Uninstall";
        }
        else
        {
            bool upgrade = Installer.IsInstalled;
            Heading.Text = upgrade ? "Update Curfew" : "Install Curfew";
            Body.Text = "Installs for your account only — no admin rights needed. " +
                        "You can remove it any time from Settings › Apps.";
            if (upgrade)
            {
                DesktopSwitch.IsChecked = Installer.DesktopLinkExists;
                AutostartSwitch.IsChecked = Installer.AutostartEnabled;
            }
            SecondaryBtn.Content = "Not now";
            PrimaryBtn.Content = upgrade ? "Update" : "Install";
        }
    }

    private void Primary_Click(object sender, RoutedEventArgs e)
    {
        if (_step == Step.Done)
        {
            Installer.LaunchInstalled();
            Close();
            return;
        }

        ErrorText.Visibility = Visibility.Collapsed;
        try
        {
            if (_uninstall)
            {
                Installer.Uninstall();
                Close();
                return;
            }

            Installer.Install(DesktopSwitch.IsChecked == true, AutostartSwitch.IsChecked == true);
            _step = Step.Done;
            Heading.Text = "You're all set";
            Body.Text = "Curfew is in your Start menu" +
                        (DesktopSwitch.IsChecked == true ? " and on your desktop." : ".");
            OptionsPanel.Visibility = Visibility.Collapsed;
            SecondaryBtn.Content = "Close";
            PrimaryBtn.Content = "Open Curfew";
        }
        catch (Exception ex)
        {
            ErrorText.Text = ex.Message;
            ErrorText.Visibility = Visibility.Visible;
        }
    }

    private void Secondary_Click(object sender, RoutedEventArgs e) => Close();
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
