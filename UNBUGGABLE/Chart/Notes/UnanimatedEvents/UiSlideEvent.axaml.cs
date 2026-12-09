using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Media;
using AvaloniaDialogs.Views;
using UNBUGGABLE.ConfigParser;
using UNBUGGABLE.Views;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

internal class SlideStateAttribute : Attribute
{
    public string Name { get; }
    
    internal SlideStateAttribute(string name)
    {
        Name = name;
    }
}

public static class SlideStates
{
    public static string Name(this SlideState s)
    {
        return GetAttr(s)?.Name ?? Enum.GetName(s) ?? "";
    }
    
    private static SlideStateAttribute? GetAttr(SlideState s)
    {
        var a = Attribute.GetCustomAttribute(ForValue(s),
                                             typeof(SlideStateAttribute));
        return (SlideStateAttribute?)a;
    }

    private static FieldInfo? ForValue(SlideState s)
    {
        return typeof(SlideState).GetField(Enum.GetName(typeof(SlideState), s));
    }
}

public enum SlideState
{
    [SlideState("none")] NONE,
    [SlideState("in")] IN,
    [SlideState("out")] OUT,
}

public partial class UiSlideEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    public Dictionary<string, SlideState> NewSlideStates { get; set; } = new();
    
    private long _startTime;
    
    public UiSlideEventDialog(long startTime, long endTime,
        Dictionary<string, SlideState> slideStates)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        NewSlideStates = slideStates;
        
        EndTimeBox.Text = endTime.ToString();

        OverlayToggleText.Text = slideStates.TryGetValue("AllOverlayUI", out var value) ?
            value.Name() : "none";
        GradientToggleText.Text = slideStates.TryGetValue("BackgroundGradient", out value) ?
            value.Name() : "none";
        BgBarsToggleText.Text = slideStates.TryGetValue("BlackBGBars", out value) ?
            value.Name() : "none";
        FourByThreeBarsToggleText.Text = slideStates.TryGetValue("FourByThreeBars", out value) ?
            value.Name() : "none";
        LeftJudgementToggleText.Text = slideStates.TryGetValue("LeftJudgementLine", out value) ?
            value.Name() : "none";
        RightJudgementToggleText.Text = slideStates.TryGetValue("RightJudgementLine", out value) ?
            value.Name() : "none";
        HealthBarToggleText.Text = slideStates.TryGetValue("HealthBar", out value) ?
            value.Name() : "none";
        SpeedLinesToggleText.Text = slideStates.TryGetValue("SpeedLines", out value) ?
            value.Name() : "none";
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

    private void ToggleButtonClick(object? sender, RoutedEventArgs e)
    {
        var button = (Button)e.Source;
        var dictKey = button.Name switch
        {
            "OverlayToggle" => "AllOverlayUI",
            "GradientToggle" => "BackgroundGradient",
            "BgBarsToggle" => "BlackBGBars",
            "FourByThreeBarsToggle" => "FourByThreeBars",
            "LeftJudgementToggle" => "LeftJudgementLine",
            "RightJudgementToggle" => "RightJudgementLine",
            "HealthBarToggle" => "HealthBar",
            "SpeedLinesToggle" => "SpeedLines",
            _ => throw new Exception("Invalid toggle button")
        };

        if (NewSlideStates.TryGetValue(dictKey, out var value))
        {
            NewSlideStates[dictKey] = (SlideState)(((int)value + 1) % 3);
            ((TextBlock)button.Content).Text = NewSlideStates[dictKey].Name();
        }
    }
}

public class UiSlideEvent : UnanimatedEventBase
{
    public static readonly List<string> UiElementNames = [
        "AllOverlayUI",
        "BackgroundGradient",
        "BlackBGBars",
        "FourByThreeBars",
        "LeftJudgementLine",
        "RightJudgementLine",
        "HealthBar",
        "SpeedLines"
    ];
    
    public override EventType EventType => EventType.UI_SLIDE;

    public Dictionary<string, SlideState> SlideStates { get; set; } = new()
    {
        ["AllOverlayUI"] = SlideState.NONE,
        ["BackgroundGradient"] = SlideState.NONE,
        ["BlackBGBars"] = SlideState.NONE,
        ["FourByThreeBars"] = SlideState.NONE,
        ["LeftJudgementLine"] = SlideState.NONE,
        ["RightJudgementLine"] = SlideState.NONE,
        ["HealthBar"] = SlideState.NONE,
        ["SpeedLines"] = SlideState.NONE,
    };
    
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new UiSlideEventDialog(Time, EndTime, SlideStates);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true })
        {
            var edited = editDialog.NewEndTime != EndTime || isNew;
            if (!edited)
            {
                foreach (var (key, value) in editDialog.NewSlideStates)
                {
                    if (SlideStates.TryGetValue(key, out var oldValue))
                    {
                        if (value != oldValue)
                        {
                            edited = true;
                            break;
                        }
                    }
                }
            }
            
            if (edited)
            {
                return new UiSlideEvent
                {
                    Time = Time,
                    EndTime = editDialog.NewEndTime,
                    SlideStates = editDialog.NewSlideStates
                };
            }
        }

        return null;
    }

    public override string ToEventString()
    {
        var lineStart = EndTime > Time ?
            $"UI,{Time + Chart.Metadata.ChartOffset},{EndTime + Chart.Metadata.ChartOffset}," :
            $"UI,{Time + Chart.Metadata.ChartOffset},";

        var slideInElements = UiElementNames.FindAll(e => SlideStates[e] == SlideState.IN);
        var slideOutElements = UiElementNames.FindAll(e => SlideStates[e] == SlideState.OUT);

        List<string> lines = [];
        if (slideInElements.Count > 0)
        {
            lines.Add(lineStart + "SlideIn:" + string.Join('|', slideInElements));
        }
        if (slideOutElements.Count > 0)
        {
            lines.Add(lineStart + "SlideOut:" + string.Join('|', slideOutElements));
        }
        
        return lines.Count == 0 ? "" : string.Join("\r\n", lines);
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "usl",
            $"{Time - startTime}",
        ];

        List<int> elementStates = [];
        foreach (var name in UiElementNames)
        {
            elementStates.Add((int)SlideStates[name]);
        }
        chunks.Add(string.Join(',', elementStates));
        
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
        if (eventParams.Length != 2 ||
            (eventParams[0] != "SlideIn" && eventParams[0] != "SlideOut"))
        {
            return null;
        }
        
        var affectedElements = eventParams[1].Split('|');
        if (affectedElements.Any(e => !UiElementNames.Contains(e)))
        {
            return null;
        }

        Dictionary<string, SlideState> slideStates = new();
        foreach (var e in UiElementNames)
        {
            if (affectedElements.Contains(e))
            {
                slideStates[e] = eventParams[0] == "SlideIn" ? SlideState.IN :
                    SlideState.OUT;
            }
            else
            {
                slideStates[e] = SlideState.NONE;
            }
        }

        return new UiSlideEvent
        {
            Time = startTime,
            EndTime = endTime,
            SlideStates = slideStates
        };
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 10 && chunks.Length != 11)
        {
            return null;
        }

        try
        {
            var e = new UiSlideEvent
            {
                Time = long.Parse(chunks[1]),
            };
            if (chunks.Length == 11)
            {
                e.EndTime = long.Parse(chunks[10]);
            }
            for (var i = 0; i < UiElementNames.Count; i++)
            {
                e.SlideStates[UiElementNames[i]] = (SlideState)int.Parse(chunks[i + 2]);
            }
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    protected override bool MergeWith(UnanimatedEventBase other_)
    {
        var other = (UiSlideEvent)other_;
        foreach (var (key, value) in other.SlideStates)
        {
            if (SlideStates[key] == SlideState.NONE)
            {
                SlideStates[key] = value;
            }
        }

        return true;
    }
}