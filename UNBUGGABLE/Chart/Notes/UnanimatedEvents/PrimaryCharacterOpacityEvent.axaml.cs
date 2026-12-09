using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

public partial class PrimaryCharacterOpacityEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    public double NewOpacity => (double)(OpacityInput.Value ?? 0);
    
    private readonly long _startTime;
    
    public PrimaryCharacterOpacityEventDialog(long startTime, long endTime, double opacity)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        EndTimeBox.Text = endTime.ToString();
        OpacityInput.Value = (decimal)opacity;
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

public class PrimaryCharacterOpacityEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.PRIMARY_CHARACTER_OPACITY;
    
    public double Opacity { get; set; } = 1;
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new PrimaryCharacterOpacityEventDialog(Time, EndTime, Opacity);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEndTime != EndTime || editDialog.NewOpacity != Opacity || isNew))
        {
            return new PrimaryCharacterOpacityEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime,
                Opacity = editDialog.NewOpacity
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        var eventString = EndTime > Time ?
            $"Character,{Time + Chart.Metadata.ChartOffset}," +
            $"{EndTime + Chart.Metadata.ChartOffset}," :
            $"Character,{Time + Chart.Metadata.ChartOffset},";
        eventString += $"SetOpacity:{Opacity}";
        return eventString;
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "cso",
            $"{Time - startTime}",
            $"{Opacity}"
        ];
        if (EndTime > Time)
        {
            chunks.Add($"{EndTime - startTime}");
        }
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if ((chunks.Length != 3 && chunks.Length != 4) || chunks[0] != "Character")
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
        if (eventParams is not ["SetOpacity", _])
        {
            return null;
        }
        
        if (!double.TryParse(eventParams[1], out var opacity) || opacity < 0 || opacity > 1)
        {
            return null;
        }

        return new PrimaryCharacterOpacityEvent
        {
            Time = startTime,
            EndTime = endTime,
            Opacity = opacity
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
            var e = new PrimaryCharacterOpacityEvent
            {
                Time = long.Parse(chunks[1]),
                Opacity = double.Parse(chunks[2])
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