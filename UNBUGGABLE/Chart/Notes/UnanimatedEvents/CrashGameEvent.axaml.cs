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

public partial class CrashGameEventDialog : UnanimatedEventBaseDialog
{
    public bool NewCrashSetting { get; private set; }
    
    public CrashGameEventDialog(bool crashSetting)
    {
        InitializeComponent();
        NewCrashSetting = crashSetting;
        ButtonText.Text = NewCrashSetting ? "crash" : "freeze";
    }

    private void CrashToggleClick(object? sender, RoutedEventArgs e)
    {
        NewCrashSetting = !NewCrashSetting;
        ButtonText.Text = NewCrashSetting ? "crash" : "freeze";
    }
}

public class CrashGameEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.CRASH_GAME;
    
    public bool Crash { get; set; }
        
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CrashGameEventDialog(Crash);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewCrashSetting != Crash || isNew))
        {
            return new CrashGameEvent
            {
                Time = Time,
                Crash = editDialog.NewCrashSetting
            };
        }

        return null;
    }

    public override string ToEventString()
    {
        return $"Game,{Time + Chart.Metadata.ChartOffset},{(Crash ? "Crash" : "Freeze")}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "gcf",
            $"{Time - startTime}",
            Crash ? "1" : "0"
        ];
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["Game", _, _])
        {
            return null;
        }
        
        var eventParams = chunks[2].Split(':');
        if (eventParams.Length == 1 && bool.TryParse(eventParams[0], out var setting))
        {
            return new CrashGameEvent
            {
                Time = startTime,
                Crash = setting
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
            var e = new CrashGameEvent
            {
                Time = long.Parse(chunks[1]),
                Crash = chunks[2] == "1",
            };
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}