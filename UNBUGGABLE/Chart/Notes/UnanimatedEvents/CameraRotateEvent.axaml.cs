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

public partial class CameraRotateEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    public double NewAngle => (double)(AngleInput.Value ?? 0);
    public bool NewOffset => OffsetToggle.IsChecked ?? false;
    public bool NewReverse => ReverseToggle.IsChecked ?? false;
    
    private readonly long _startTime;
    
    public CameraRotateEventDialog(long startTime, long endTime, double angle, bool offset,
        bool reverse)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        OffsetToggle.IsChecked = offset;
        ReverseToggle.IsChecked = reverse;
        EndTimeBox.Text = endTime.ToString();
        AngleInput.Value = (decimal)angle;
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

public class CameraRotateEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.CAMERA_ROTATE;
    
    public double Angle { get; set; } = 0;
    public bool Offset { get; set; } = false;
    public bool Reverse { get; set; } = false;
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CameraRotateEventDialog(Time, EndTime, Angle, Offset, Reverse);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEndTime != EndTime || editDialog.NewAngle != Angle ||
             editDialog.NewOffset != Offset || editDialog.NewReverse != Reverse || isNew))
        {
            return new CameraRotateEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime,
                Angle = editDialog.NewAngle,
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
        eventString += Offset ? "RotOffset:" : "RotTarget:";
        eventString += $"{Angle}";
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
            "crt",
            $"{Time - startTime}",
            Offset ? "1" : "0",
            Reverse ? "1" : "0",
            $"{Angle}"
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
            (eventParams[0] != "RotTarget" && eventParams[0] != "RotOffset"))
        {
            return null;
        }

        return new CameraRotateEvent
        {
            Time = startTime,
            EndTime = endTime,
            Angle = amount,
            Offset = eventParams[0] == "RotOffset",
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
            var e = new CameraRotateEvent
            {
                Time = long.Parse(chunks[1]),
                Offset = chunks[2] == "1",
                Reverse = chunks[3] == "1",
                Angle = double.Parse(chunks[4])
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