using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using AvaloniaDialogs.Views;
using UNBUGGABLE;

namespace UNBUGGABLE.Dialogs;

public partial class MessageDialog : BaseDialog
{
    public MessageDialog(string message)
    {
        InitializeComponent();
        Message.Text = message;
    }
    
    public async Task ShowAsync()
    {
        ++App.NumDialogsOpen;
        await base.ShowAsync();
        --App.NumDialogsOpen;
    }
    
    private void ConfirmButtonClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}