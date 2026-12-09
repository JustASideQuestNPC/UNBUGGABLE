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

public partial class BgVideoShowHideEventDialog : UnanimatedEventBaseDialog
{
    public bool NewShowVideo { get; private set; }
    
    public BgVideoShowHideEventDialog(bool showVideo)
    {
        InitializeComponent();
        NewShowVideo = showVideo;
        ButtonText.Text = showVideo ? "show" : "hide";
    }
    
    private void ShowVideoToggleClick(object? sender, RoutedEventArgs e)
    {
        NewShowVideo = !NewShowVideo;
        ButtonText.Text = NewShowVideo ? "show" : "hide";
    }
}

public class BgVideoShowHideEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.BG_VIDEO_SHOW_HIDE;
    
    public bool ShowVideo { get; set; }
        
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new BgVideoShowHideEventDialog(ShowVideo);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewShowVideo != ShowVideo || isNew))
        {
            return new BgVideoShowHideEvent
            {
                Time = Time,
                ShowVideo = editDialog.NewShowVideo
            };
        }

        return null;
    }

    public override string ToEventString()
    {
        return $"BackgroundVideo,{Time + Chart.Metadata.ChartOffset}," +
               $"{(ShowVideo ? "Show" : "Hide")}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "bsh",
            $"{Time - startTime}",
            ShowVideo ? "1" : "0"
        ];
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["BackgroundVideo", _, _] ||
            (chunks[2] != "Show" && chunks[2] != "Hide"))
        {
            return null;
        }
        
        return new BgVideoShowHideEvent
        {
            Time = startTime,
            ShowVideo = chunks[2] == "Show"
        };
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 3)
        {
            return null;
        }

        try
        {
            var e = new BgVideoShowHideEvent
            {
                Time = long.Parse(chunks[1]),
                ShowVideo = chunks[2] == "1",
            };
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}