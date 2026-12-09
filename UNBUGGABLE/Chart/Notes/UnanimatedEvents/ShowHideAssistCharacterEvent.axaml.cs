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

public partial class ShowHideAssistCharacterEventDialog : UnanimatedEventBaseDialog
{
    public bool NewShowAssist { get; private set; }
    
    public ShowHideAssistCharacterEventDialog(bool showAssist)
    {
        InitializeComponent();
        NewShowAssist = showAssist;
        ButtonText.Text = showAssist ? "show" : "hide";
    }
    
    private void ShowAssistToggleClick(object? sender, RoutedEventArgs e)
    {
        NewShowAssist = !NewShowAssist;
        ButtonText.Text = NewShowAssist ? "show" : "hide";
    }
}

public class ShowHideAssistCharacterEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.CHARACTER_SHOW_HIDE_ASSIST;
    
    public bool ShowAssist { get; set; }
        
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new ShowHideAssistCharacterEventDialog(ShowAssist);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewShowAssist != ShowAssist || isNew))
        {
            return new ShowHideAssistCharacterEvent
            {
                Time = Time,
                ShowAssist = editDialog.NewShowAssist
            };
        }

        return null;
    }

    public override string ToEventString()
    {
        return $"Character,{Time + Chart.Metadata.ChartOffset},ShowAssist:{ShowAssist}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "csh",
            $"{Time - startTime}",
            ShowAssist ? "1" : "0"
        ];
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["Character", _, _])
        {
            return null;
        }
        
        var eventParams = chunks[2].Split(':');
        if (eventParams is not ["ShowAssist", _])
        {
            return null;
        }

        if (bool.TryParse(eventParams[1], out var setting))
        {
            return new ShowHideAssistCharacterEvent
            {
                Time = startTime,
                ShowAssist = setting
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
            var e = new ShowHideAssistCharacterEvent
            {
                Time = long.Parse(chunks[1]),
                ShowAssist = chunks[2] == "1",
            };
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}