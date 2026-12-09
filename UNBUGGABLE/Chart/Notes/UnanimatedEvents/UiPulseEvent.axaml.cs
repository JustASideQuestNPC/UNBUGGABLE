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

public partial class UiPulseEventDialog : UnanimatedEventBaseDialog
{
    public bool NewEven => EvenToggle.IsChecked ?? false;
    public bool NewOdd => OddToggle.IsChecked ?? false;
    
    public UiPulseEventDialog(bool even, bool odd)
    {
        InitializeComponent();
        EvenToggle.IsChecked = even;
        OddToggle.IsChecked = odd;
    }
}

public class UiPulseEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.UI_PULSE;
    
    public bool Even { get; set; }
    public bool Odd { get; set; }
        
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new UiPulseEventDialog(Even, Odd);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEven != Even || editDialog.NewOdd != Odd || isNew))
        {
            return new UiPulseEvent
            {
                Time = Time,
                Even = editDialog.NewEven,
                Odd = editDialog.NewOdd
            };
        }

        return null;
    }

    public override string ToEventString()
    {
        var eventString = $"UI,{Time + Chart.Metadata.ChartOffset},Pulse:";
        if (Even && Odd)
        {
            eventString += "Both";
        }
        else if (Even)
        {
            eventString += "Even";
        }
        else if (Odd)
        {
            eventString += "Odd";
        }
        else
        {
            return "";
        }

        return eventString;
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "uil",
            $"{Time - startTime}",
            $"{(Even ? 1 : 0) + (Odd ? 2 : 0)}"
        ];
        
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["UI", _, _])
        {
            return null;
        }
        
        var eventParams = chunks[2].Split(':');
        if (eventParams is not ["Pulse", _])
        {
            return null;
        }

        var e = new UiPulseEvent
        {
            Time = startTime
        };

        if (eventParams[1] == "Both")
        {
            e.Even = true;
            e.Odd = true;
        }
        else if (eventParams[1] == "Even")
        {
            e.Even = true;
        }
        else if (eventParams[1] == "Odd")
        {
            e.Odd = true;
        }
        else
        {
            return null;
        }

        return e;
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 3)
        {
            return null;
        }

        try
        {
            var e = new UiPulseEvent
            {
                Time = long.Parse(chunks[1]),
            };
            
            var toggleNumber = int.Parse(chunks[2]);
            e.Even = toggleNumber is 1 or 3;
            e.Odd = toggleNumber is 2 or 3;
            
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}