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

public partial class BgDimmingEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    public int NewIntensity => (int)(IntensityInput.Value ?? 0);
    
    private readonly long _startTime;
    
    public BgDimmingEventDialog(long startTime, long endTime, int intensity)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        EndTimeBox.Text = endTime.ToString();
        IntensityInput.Value = intensity;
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

public class BgDimmingEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.BG_DIMMING;
    
    public int Intensity { get; set; } = 0;
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new BgDimmingEventDialog(Time, EndTime, Intensity);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEndTime != EndTime || editDialog.NewIntensity != Intensity || isNew))
        {
            return new BgDimmingEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime,
                Intensity = editDialog.NewIntensity
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        return EndTime > Time ?
            $"UI,{Time + Chart.Metadata.ChartOffset},{EndTime + Chart.Metadata.ChartOffset}," +
                $"BGDimming:{Intensity}" :
            $"UI,{Time + Chart.Metadata.ChartOffset},BGDimming:{Intensity}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "bgd",
            $"{Time - startTime}",
            $"{Intensity}"
        ];
        if (EndTime > Time)
        {
            chunks.Add($"{EndTime - startTime}");
        }
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if ((chunks.Length != 3 && chunks.Length != 4) || chunks[0] != "UI")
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
        if (eventParams is not ["BGDimming", _] ||
            !int.TryParse(eventParams[1], out var intensity))
        {
            return null;
        }

        return new BgDimmingEvent
        {
            Time = startTime,
            EndTime = endTime,
            Intensity = intensity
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
            var e = new BgDimmingEvent
            {
                Time = long.Parse(chunks[1]),
                Intensity = int.Parse(chunks[2])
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