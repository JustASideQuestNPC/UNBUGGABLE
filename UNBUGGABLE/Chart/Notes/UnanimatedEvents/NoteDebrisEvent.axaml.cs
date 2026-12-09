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

public partial class NoteDebrisEventDialog : UnanimatedEventBaseDialog
{
    public double NewFadeTime => (double)(TimeInput.Value ?? 0);
    public bool NewFade { get; private set; }
    
    public NoteDebrisEventDialog(bool fade, double time)
    {
        InitializeComponent();
        TimeInput.Value = (decimal)time;
        NewFade = fade;
        FadeToggleText.Text = fade ? "fade" : "disappear";
    }
    
    private void FadeToggleClick(object? sender, RoutedEventArgs e)
    {
        NewFade = !NewFade;
        FadeToggleText.Text = NewFade ? "fade" : "disappear";
    }
}

public class NoteDebrisEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.NOTE_DEBRIS;
    
    public bool Fade { get; set; }
    public double FadeTime { get; set; } = 0;
    
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new NoteDebrisEventDialog(Fade, FadeTime);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewFadeTime != FadeTime || editDialog.NewFade != Fade || isNew))
        {
            return new NoteDebrisEvent
            {
                Time = Time,
                Fade = editDialog.NewFade,
                FadeTime = editDialog.NewFadeTime
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        return $"Gameplay,{Time + Chart.Metadata.ChartOffset}," +
               $"NoteDebris:{Fade.ToString().ToLower()}:{FadeTime}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "ndb",
            $"{Time - startTime}",
            $"{(Fade ? 1 : 0)}",
            $"{FadeTime}"
        ];
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks.Length != 3 && chunks[0] != "Gameplay")
        {
            return null;
        }
        
        var eventParams = chunks[^1].Split(':');
        if (eventParams is not ["NoteDebris", _, _] ||
            !bool.TryParse(eventParams[1], out var fade) ||
            !double.TryParse(eventParams[2], out var fadeTime))
        {
            return null;
        }

        return new NoteDebrisEvent
        {
            Time = startTime,
            Fade = fade,
            FadeTime = fadeTime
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
            var e = new NoteDebrisEvent
            {
                Time = long.Parse(chunks[1]),
                Fade = chunks[2] == "1",
                FadeTime = double.Parse(chunks[3])
            };
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}