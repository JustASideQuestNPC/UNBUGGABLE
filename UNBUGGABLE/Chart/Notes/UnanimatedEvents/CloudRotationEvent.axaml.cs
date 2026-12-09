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

public partial class CloudRotationEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    public double NewAngle => (double)(AngleInput.Value ?? 0);
    
    private readonly long _startTime;
    
    public CloudRotationEventDialog(long startTime, long endTime, double angle)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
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

public class CloudRotationEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.CLOUD_ROTATION;
    
    public double Angle { get; set; } = 0;
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CloudRotationEventDialog(Time, EndTime, Angle);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEndTime != EndTime || editDialog.NewAngle != Angle || isNew))
        {
            return new CloudRotationEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime,
                Angle = editDialog.NewAngle
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        return EndTime > Time ?
            $"Visuals,{Time + Chart.Metadata.ChartOffset},{EndTime + Chart.Metadata.ChartOffset}," +
                $"CloudRotation:{Angle}" :
            $"Visuals,{Time + Chart.Metadata.ChartOffset},CloudRotation:{Angle}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "clr",
            $"{Time - startTime}",
            $"{Angle}"
        ];
        if (EndTime > Time)
        {
            chunks.Add($"{EndTime - startTime}");
        }
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if ((chunks.Length != 3 && chunks.Length != 4) || chunks[0] != "Visuals")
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
        if (eventParams is not ["CloudRotation", _] ||
            !double.TryParse(eventParams[1], out var angle))
        {
            return null;
        }

        return new CloudRotationEvent
        {
            Time = endTime,
            EndTime = endTime,
            Angle = angle
        };
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 3 && chunks.Length != 4)
        {
            return null;
        }

        try
        {
            var e = new CloudRotationEvent
            {
                Time = long.Parse(chunks[1]),
                Angle = double.Parse(chunks[2])
            };
            if (chunks.Length == 4)
            {
                e.EndTime = long.Parse(chunks[3]);
            }
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}