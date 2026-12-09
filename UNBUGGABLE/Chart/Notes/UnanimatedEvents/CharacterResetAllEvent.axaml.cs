using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

public partial class CharacterResetAllEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    
    private readonly long _startTime;
    
    public CharacterResetAllEventDialog(long startTime, long endTime)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        EndTimeBox.Text = endTime.ToString();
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

public class CharacterResetAllEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.CHARACTER_RESET_ALL;
    
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CharacterResetAllEventDialog(Time, EndTime);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEndTime != EndTime || isNew))
        {
            return new CharacterResetAllEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        return EndTime > Time ?
            $"Character,{Time + Chart.Metadata.ChartOffset}," +
            $"{EndTime + Chart.Metadata.ChartOffset},Reset" :
            $"Character,{Time + Chart.Metadata.ChartOffset},Reset";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "hra",
            $"{Time - startTime}",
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
        if (eventParams is not ["Reset"])
        {
            return null;
        }
        
        return new CharacterResetAllEvent
        {
            Time = startTime,
            EndTime = endTime
        };
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 2 && chunks.Length != 3)
        {
            return null;
        }

        try
        {
            var e = new CharacterResetAllEvent
            {
                Time = long.Parse(chunks[1]),
            };
            if (chunks.Length == 3)
            {
                e.EndTime = long.Parse(chunks[2]);
            }
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}