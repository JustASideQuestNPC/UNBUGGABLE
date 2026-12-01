using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Media;
using AvaloniaDialogs.Views;
using UNBUGGABLE.ConfigParser;
using UNBUGGABLE.Views;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

public partial class UiLockEventDialog : UnanimatedEventBaseDialog
{
    public bool NewLockUi { get; private set; }
    
    public UiLockEventDialog(bool lockUi)
    {
        InitializeComponent();
        NewLockUi = lockUi;
        ButtonText.Text = NewLockUi ? "lock" : "unlock";
    }

    private void LockUiToggleClick(object? sender, RoutedEventArgs e)
    {
        NewLockUi = !NewLockUi;
        ButtonText.Text = NewLockUi ? "lock" : "unlock";
    }
}

public class UiLockEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.UI_LOCK;
    
    public bool LockUi { get; set; }
        
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new UiLockEventDialog(LockUi);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } && (editDialog.NewLockUi != LockUi || isNew))
        {
            return new UiLockEvent
            {
                Time = Time,
                LockUi = editDialog.NewLockUi
            };
        }

        return null;
    }

    public override string ToEventString()
    {
        return $"UI,{Time + Chart.Metadata.ChartOffset},ForceLockedUI:{LockUi}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "uil",
            $"{Time - startTime}",
            LockUi ? "1" : "0"
        ];
        return string.Join(',', chunks);
    }
    
    public override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["UI", _, _])
        {
            return null;
        }
        
        var eventParams = chunks[2].Split(':');
        if (eventParams is not ["ForceLockedUI", _])
        {
            return null;
        }
        
        if (bool.TryParse(eventParams[1], out var setting))
        {
            return new UiLockEvent
            {
                Time = startTime,
                LockUi = setting
            };
        }

        return null;
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 3)
        {
            return null;
        }

        try
        {
            var e = new UiLockEvent
            {
                Time = long.Parse(chunks[1]),
                LockUi = chunks[2] == "1",
            };
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}