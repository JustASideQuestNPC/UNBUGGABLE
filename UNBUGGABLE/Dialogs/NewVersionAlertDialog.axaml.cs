using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using AvaloniaDialogs.Views;
using UNBUGGABLE;

namespace UNBUGGABLE.Dialogs;

public partial class NewVersionAlertDialog : BaseDialog
{
    private readonly GithubReleaseInfo _releaseInfo;
    
    public NewVersionAlertDialog(GithubReleaseInfo releaseInfo)
    {
        InitializeComponent();
        _releaseInfo = releaseInfo;
        Message.Text = $"A new version of UNBUGGABLE ({releaseInfo.TagName}) is available!";
    }
    
    public async Task ShowAsync()
    {
        ++App.NumDialogsOpen;
        await base.ShowAsync();
        --App.NumDialogsOpen;
    }

    private void OpenReleaseButtonClick(object? sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = _releaseInfo.HtmlUrl,
            UseShellExecute = true,
        });
        UserData.MaxIgnoredNewReleaseTag = "";
        Close();
    }
    
    private void IgnoreOnceButtonClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
    
    private void IgnorePermanentlyButtonClick(object? sender, RoutedEventArgs e)
    {
        UserData.MaxIgnoredNewReleaseTag = _releaseInfo.TagName;
        Close();
    }
}