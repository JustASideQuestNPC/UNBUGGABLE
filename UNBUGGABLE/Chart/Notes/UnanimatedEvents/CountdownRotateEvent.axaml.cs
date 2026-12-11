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

public partial class CountdownRotateEventDialog : UnanimatedEventBaseDialog
{
    public double NewAngle => (double)(AngleInput.Value ?? 0);
    public bool NewOffset => OffsetToggle.IsChecked ?? false;
    
    public CountdownRotateEventDialog(double angle, bool offset)
    {
        InitializeComponent();
        OffsetToggle.IsChecked = offset;
        AngleInput.Value = (decimal)angle;
    }
}

public class CountdownRotateEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.COUNTDOWN_ROTATE;
    
    public double Angle { get; set; } = 0;
    public bool Offset { get; set; } = false;
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CountdownRotateEventDialog(Angle, Offset);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewAngle != Angle || editDialog.NewOffset != Offset || isNew))
        {
            return new CountdownRotateEvent
            {
                Time = Time,
                Angle = editDialog.NewAngle,
                Offset = editDialog.NewOffset
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        var eventString = $"Countdown,{Time + Chart.Metadata.ChartOffset},";
        eventString += Offset ? "RotationOffset:" : "RotationTarget:";
        eventString += $"{Angle}";
        return eventString;
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "cdr",
            $"{Time - startTime}",
            Offset ? "1" : "0",
            $"{Angle}"
        ];
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["Countdown", _, _])
        {
            return null;
        }
        
        var eventParams = chunks[^1].Split(':');
        if (eventParams.Length < 2 || eventParams.Length > 3 ||
            !double.TryParse(eventParams[1], out var amount) ||
            (eventParams[0] != "RotationTarget" && eventParams[0] != "RotationOffset"))
        {
            return null;
        }

        return new CountdownRotateEvent
        {
            Time = startTime,
            Angle = amount,
            Offset = eventParams[0] == "RotationOffset",
        };
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 4)
        {
            return null;
        }

        try
        {
            var e = new CountdownRotateEvent
            {
                Time = long.Parse(chunks[1]),
                Offset = chunks[2] == "1",
                Angle = double.Parse(chunks[3])
            };
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}