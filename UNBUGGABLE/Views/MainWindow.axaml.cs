using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using DialogHostAvalonia;
using UNBUGGABLE.Dialogs;
using UNBUGGABLE.Input;

namespace UNBUGGABLE.Views;

public partial class MainWindow : Window
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    
    public MainWindow()
    {
        InitializeComponent();
        
        KeyDownEvent.AddClassHandler<TopLevel>(OnKeyDown);
        KeyUpEvent.AddClassHandler<TopLevel>(OnKeyUp);
        PointerWheelChangedEvent.AddClassHandler<TopLevel>(OnPointerWheelChanged);
    }

    private async void OnKeyDown(TopLevel sender, KeyEventArgs e)
    {
        await InputManager.OnKeyDown(e);
    }
    
    private async void OnKeyUp(TopLevel sender, KeyEventArgs e)
    {
        await InputManager.OnKeyUp(e);
    }
    
    private async void OnPointerWheelChanged(TopLevel sender, PointerWheelEventArgs e)
    {
        if (e.Delta.X == 0)
        {
            await InputManager.OnScroll(e);
        }
    }

    private void OnNoteViewerPointerMove(object? sender, PointerEventArgs e)
    {
        ChartBuilder.ChartBuilder.MousePosition = e.GetPosition((NoteViewer)sender);
    }

    private async void OnNoteViewerPointerPress(object? sender, PointerPressedEventArgs e)
    {
        Logger.Debug(e.Properties.IsRightButtonPressed ? "right" : e.Properties.IsMiddleButtonPressed ? "middle" : "left");
        await InputManager.OnMousePress(e);
    }

    private async void OnNoteViewerPointerRelease(object? sender, PointerReleasedEventArgs e)
    {
        await InputManager.OnMouseRelease(e);
    }

    private void OnWindowLoseFocus(object? sender, RoutedEventArgs e)
    {
        InputManager.ResetInputStates();
    }
}