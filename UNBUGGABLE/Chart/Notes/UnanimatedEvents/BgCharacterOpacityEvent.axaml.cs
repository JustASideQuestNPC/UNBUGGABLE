using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

public partial class BgCharacterOpacityEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    public double NewOpacity => (double)(OpacityBox.Value ?? 1);
    
    private readonly long _startTime;
    
    public BgCharacterOpacityEventDialog(long startTime, long endTime, double opacity,
        Dictionary<string, bool> affectedCharacters)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        EndTimeBox.Text = endTime.ToString();
        
        OpacityBox.Value = (decimal)opacity;
        
        LeftToggle.IsChecked = affectedCharacters["Left"];
        LeftMiddleToggle.IsChecked = affectedCharacters["LeftMiddle"];
        RightToggle.IsChecked = affectedCharacters["Right"];
        RightMiddleToggle.IsChecked = affectedCharacters["RightMiddle"];
        MiddleToggle.IsChecked = affectedCharacters["Middle"];
    }

    public Dictionary<string, bool> GetAffectedCharacters()
    {
        return new()
        {
            ["Left"] = LeftToggle.IsChecked ?? false,
            ["Right"] = RightToggle.IsChecked ?? false,
            ["LeftMiddle"] = LeftMiddleToggle.IsChecked ?? false,
            ["RightMiddle"] = RightMiddleToggle.IsChecked ?? false,
            ["Middle"] = MiddleToggle.IsChecked ?? false
        };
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

public class BgCharacterOpacityEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.BG_CHARACTER_OPACITY;
    public double Opacity { get; set; } = 1;
    public Dictionary<string, bool> AffectedCharacters { get; set; } = new()
    {
        ["Left"] = false,
        ["Right"] = false,
        ["LeftMiddle"] = false,
        ["RightMiddle"] = false,
        ["Middle"] = false
    };
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new BgCharacterOpacityEventDialog(Time, EndTime, Opacity,
                                                           AffectedCharacters);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true })
        {
            var updated = editDialog.NewEndTime != EndTime || editDialog.NewOpacity != Opacity ||
                          isNew;
            
            var newAffectedCharacters = editDialog.GetAffectedCharacters();
            if (!updated)
            {
                foreach (var (key, value) in newAffectedCharacters)
                {
                    if (AffectedCharacters[key] != value)
                    {
                        updated = true;
                        break;
                    }
                }
            }

            if (updated)
            {
                return new BgCharacterOpacityEvent
                {
                    Time = Time,
                    EndTime = editDialog.NewEndTime,
                    Opacity = editDialog.NewOpacity,
                    AffectedCharacters = newAffectedCharacters
                };
            }
        }

        return null;
    }
    
    public override string ToEventString()
    {
        var eventString = EndTime > Time ?
            $"Character,{Time + Chart.Metadata.ChartOffset}," +
                $"{EndTime + Chart.Metadata.ChartOffset},SetBGOpacity:{Opacity}:" :
            $"Character,{Time + Chart.Metadata.ChartOffset},SetBGOpacity:{Opacity}:";

        List<string> affected = [];
        foreach (var (key, value) in AffectedCharacters)
        {
            if (value)
            {
                affected.Add(key);
            }
        }

        if (affected.Count == 0)
        {
            return "";
        }

        if (affected.Count == 5)
        {
            eventString += "All";
        }
        else
        {
            eventString += string.Join('|', affected);
        }
        
        return eventString;
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "bco",
            $"{Time - startTime}",
            $"{Opacity}",
            AffectedCharacters["Left"] ? "0" : "1",
            AffectedCharacters["LeftMiddle"] ? "0" : "1",
            AffectedCharacters["Right"] ? "0" : "1",
            AffectedCharacters["RightMiddle"] ? "0" : "1",
            AffectedCharacters["Middle"] ? "0" : "1"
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
        if (eventParams is not ["SetBGOpacity", _, _])
        {
            return null;
        }

        if (!double.TryParse(eventParams[1], out var opacity) || opacity < 0 || opacity > 1)
        {
            return null;
        }
        
        var e = new BgCharacterOpacityEvent
        {
            Time = startTime,
            EndTime = endTime,
            Opacity = opacity
        };

        if (eventParams[2] == "All")
        {
            foreach (var character in e.AffectedCharacters.Keys)
            {
                e.AffectedCharacters[character] = true;
            }

            return e;
        }

        foreach (var affectedCharacter in eventParams[2].Split('|'))
        {
            if (e.AffectedCharacters.ContainsKey(affectedCharacter))
            {
                e.AffectedCharacters[affectedCharacter] = true;
            }
            else
            {
                return null;
            }
        }

        return e;
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 8 && chunks.Length != 9)
        {
            return null;
        }

        try
        {
            var e = new BgCharacterOpacityEvent
            {
                Time = long.Parse(chunks[1]),
                Opacity = double.Parse(chunks[2]),
                AffectedCharacters = new()
                {
                    ["Left"] = chunks[3] == "0",
                    ["Right"] = chunks[4] == "0",
                    ["LeftMiddle"] = chunks[5] == "0",
                    ["RightMiddle"] = chunks[6] == "0",
                    ["Middle"] = chunks[7] == "0"
                }
            };
            if (chunks.Length == 9)
            {
                e.EndTime = long.Parse(chunks[8]);
            }
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}