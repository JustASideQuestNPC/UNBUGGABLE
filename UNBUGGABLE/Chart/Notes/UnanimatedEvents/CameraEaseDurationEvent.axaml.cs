using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

public partial class CameraEaseDurationEventDialog : UnanimatedEventBaseDialog
{
    public long NewDuration { get; private set; }
    
    public CameraEaseDurationEventDialog(long duration)
    {
        InitializeComponent();
        NewDuration = duration;
        DurationBox.Text = duration.ToString();
    }
    
    private void DurationBoxLostFocus(object? sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(DurationBox.Text) &&
            long.TryParse(DurationBox.Text, out var duration))
        {
            if (duration > 0)
            {
                NewDuration = duration;
                DurationBox.Text = duration.ToString();
            }
        }
        else
        {
            NewDuration = 0;
            DurationBox.Text = "0";
        }
    }
}

public class CameraEaseDurationEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.CAMERA_EASE_TIME;
    
    public long Duration { get; set; } = 0;
    
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CameraEaseDurationEventDialog(EndTime);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewDuration != Duration || isNew))
        {
            return new CameraEaseDurationEvent
            {
                Time = Time,
                Duration = editDialog.NewDuration
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        return $"Camera,{Time + Chart.Metadata.ChartOffset},EaseTime:{Duration}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "ced",
            $"{Time - startTime}",
            $"{Duration}"
        ];
        return string.Join(',', chunks);
    }
    
    public override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["Camera", _, _])
        {
            return null;
        }
        
        var eventParams = chunks[2].Split(':');
        if (eventParams is not ["EaseTime", _])
        {
            return null;
        }
        
        if (long.TryParse(eventParams[1], out var duration))
        {
            return new CameraEaseDurationEvent
            {
                Time = startTime,
                Duration = duration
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
            return new CameraEaseDurationEvent
            {
                Time = long.Parse(chunks[1]),
                Duration = long.Parse(chunks[2])
            };
        }
        catch (FormatException)
        {
            return null;
        }
    }
}