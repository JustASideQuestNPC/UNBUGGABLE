using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

public partial class CameraZoomEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    public double NewZoom => (double)(ZoomInput.Value ?? 0);
    public bool NewOffset => OffsetToggle.IsChecked ?? false;
    public bool NewReverse => ReverseToggle.IsChecked ?? false;
    
    private readonly long _startTime;
    
    public CameraZoomEventDialog(long startTime, long endTime, double zoom, bool offset,
        bool reverse)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        OffsetToggle.IsChecked = offset;
        ReverseToggle.IsChecked = reverse;
        EndTimeBox.Text = endTime.ToString();
        ZoomInput.Value = (decimal)zoom;
    }
    
    private void EndTimeBoxLostFocus(object? sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(EndTimeBox.Text) &&
            long.TryParse(EndTimeBox.Text, out var endTime))
        {
            if (endTime > _startTime)
            {
                NewEndTime = endTime;
                EndTimeBox.Text = endTime.ToString();
            }
            else if (endTime == 0)
            {
                NewEndTime = _startTime;
                EndTimeBox.Text = _startTime.ToString();
            }
        }
        else
        {
            NewEndTime = _startTime;
            EndTimeBox.Text = _startTime.ToString();
        }
    }
}

public class CameraZoomEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.CAMERA_ZOOM;
    
    public double Zoom { get; set; } = 1;
    public bool Offset { get; set; } = false;
    public bool Reverse { get; set; } = false;
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CameraZoomEventDialog(Time, EndTime, Zoom, Offset, Reverse);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEndTime != EndTime || editDialog.NewZoom != Zoom ||
             editDialog.NewOffset != Offset || editDialog.NewReverse != Reverse || isNew))
        {
            return new CameraZoomEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime,
                Zoom = editDialog.NewZoom,
                Offset = editDialog.NewOffset,
                Reverse = editDialog.NewReverse
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        var eventString = EndTime > Time ?
            $"Camera,{Time + Chart.Metadata.ChartOffset},{EndTime + Chart.Metadata.ChartOffset}," :
            $"Camera,{Time + Chart.Metadata.ChartOffset},";
        eventString += Offset ? "ZoomOffset:" : "ZoomTarget:";
        eventString += $"{Math.Abs(Zoom)}";
        if (Reverse)
        {
            eventString += ":Reverse";
        }
        return eventString;
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "czm",
            $"{Time - startTime}",
            Offset ? "1" : "0",
            Reverse ? "1" : "0",
            $"{Zoom}"
        ];
        if (EndTime > Time)
        {
            chunks.Add($"{EndTime - startTime}");
        }
        return string.Join(',', chunks);
    }
    
    public override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if ((chunks.Length != 3 && chunks.Length != 4) || chunks[0] != "Camera")
        {
            return null;
        }
        
        long endTime;
        if (long.TryParse(chunks[2], out var time))
        {
            endTime = time;
        }
        else
        {
            endTime = startTime;
        }
        
        var eventParams = chunks[^1].Split(':');
        if (eventParams.Length < 2 || eventParams.Length > 3 ||
            !double.TryParse(eventParams[1], out var amount) ||
            (eventParams[0] != "ZoomTarget" && eventParams[0] != "ZoomOffset"))
        {
            return null;
        }

        return new CameraZoomEvent
        {
            Time = startTime,
            EndTime = endTime,
            Zoom = amount,
            Offset = eventParams[0] == "ZoomOffset",
            Reverse = eventParams.Contains("Reverse")
        };
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 5 && chunks.Length != 6)
        {
            return null;
        }

        try
        {
            var e = new CameraZoomEvent
            {
                Time = long.Parse(chunks[1]),
                Offset = chunks[2] == "1",
                Reverse = chunks[3] == "1",
                Zoom = double.Parse(chunks[4])
            };
            if (chunks.Length == 6)
            {
                e.EndTime = long.Parse(chunks[5]);
            }
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}