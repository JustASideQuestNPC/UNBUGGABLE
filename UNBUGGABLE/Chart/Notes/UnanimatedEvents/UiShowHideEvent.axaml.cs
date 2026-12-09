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

internal class ShowHideStateAttribute : Attribute
{
    public string Name { get; }
    
    internal ShowHideStateAttribute(string name)
    {
        Name = name;
    }
}

public static class ShowHideStates
{
    public static string Name(this ShowHideState s)
    {
        return GetAttr(s)?.Name ?? Enum.GetName(s) ?? "";
    }
    
    private static ShowHideStateAttribute? GetAttr(ShowHideState s)
    {
        var a = Attribute.GetCustomAttribute(ForValue(s),
                                             typeof(ShowHideStateAttribute));
        return (ShowHideStateAttribute?)a;
    }

    private static FieldInfo? ForValue(ShowHideState s)
    {
        return typeof(ShowHideState).GetField(Enum.GetName(typeof(ShowHideState), s));
    }
}

public enum ShowHideState
{
    [ShowHideState("none")] NONE,
    [ShowHideState("show")] SHOW,
    [ShowHideState("hide")] HIDE,
}

public partial class UiShowHideEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    public Dictionary<string, ShowHideState> NewShowHideStates { get; set; } = new();
    
    private long _startTime;
    
    public UiShowHideEventDialog(long startTime, long endTime,
        Dictionary<string, ShowHideState> showHideStates)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        NewShowHideStates = showHideStates;
        
        EndTimeBox.Text = endTime.ToString();
        
        AccuracyToggleText.Text = showHideStates.TryGetValue("Accuracy", out var value) ?
            value.Name() : "none";
        BgBarsToggleText.Text = showHideStates.TryGetValue("BlackBGBars", out value) ?
            value.Name() : "none";
        FourByThreeBarsToggleText.Text = showHideStates.TryGetValue("FourByThreeBars", out value) ?
            value.Name() : "none";
        VignetteToggleText.Text = showHideStates.TryGetValue("VignetteBars", out value) ?
            value.Name() : "none";
        LeftJudgementToggleText.Text = showHideStates.TryGetValue("LeftJudgementLine", out value) ?
            value.Name() : "none";
        RightJudgementToggleText.Text =
            showHideStates.TryGetValue("RightJudgementLine", out value) ? value.Name() : "none";
        HealthToggleText.Text = showHideStates.TryGetValue("Health", out value) ?
            value.Name() : "none";
        MaxComboToggleText.Text = showHideStates.TryGetValue("MaxCombo", out value) ?
            value.Name() : "none";
        ReticleToggleText.Text = showHideStates.TryGetValue("Reticle", out value) ?
            value.Name() : "none";
        ScoreToggleText.Text = showHideStates.TryGetValue("Score", out value) ?
            value.Name() : "none";
        SpeedLinesToggleText.Text = showHideStates.TryGetValue("SpeedLines", out value) ?
            value.Name() : "none";
        UpNextToggleText.Text = showHideStates.TryGetValue("UpNextIndicators", out value) ?
            value.Name() : "none";
        MeasureBarsToggleText.Text = showHideStates.TryGetValue("MeasureBars", out value) ?
            value.Name() : "none";
        JudgementsToggleText.Text = showHideStates.TryGetValue("Judgements", out value) ?
            value.Name() : "none";
        HitEffectsToggleText.Text = showHideStates.TryGetValue("HitEffects", out value) ?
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
        if (e.Source is not Button button)
        {
            return;
        }

        var dictKey = button.Name switch
        {
            "AccuracyToggle" => "Accuracy",
            "BgBarsToggle" => "BlackBGBars",
            "FourByThreeBarsToggle" => "FourByThreeBars",
            "VignetteToggle" => "VignetteBars",
            "MeasureBarsToggle" => "MeasureBars",
            "LeftJudgementToggle" => "LeftJudgementLine",
            "RightJudgementToggle" => "RightJudgementLine",
            "HealthToggle" => "Health",
            "MaxComboToggle" => "MaxCombo",
            "ReticleToggle" => "Reticle",
            "ScoreToggle" => "Score",
            "SpeedLinesToggle" => "SpeedLines",
            "UpNextToggle" => "UpNextIndicators",
            "NotesToggle" => "Notes",
            "JudgementsToggle" => "Judgements",
            "HitEffectsToggle" => "HitEffects",
            _ => throw new Exception("Invalid toggle button")
        };

        if (NewShowHideStates.TryGetValue(dictKey, out var value))
        {
            NewShowHideStates[dictKey] = (ShowHideState)(((int)value + 1) % 3);
            ((TextBlock)button.Content).Text = NewShowHideStates[dictKey].Name();
        }
    }
}

public class UiShowHideEvent : UnanimatedEventBase
{
    public static readonly List<string> UiElementNames = [
        "Accuracy",
        "BlackBGBars",
        "FourByThreeBars",
        "VignetteBars",
        "MeasureBars",
        "LeftJudgementLine",
        "RightJudgementLine",
        "Health",
        "MaxCombo",
        "Notes",
        "Reticle",
        "Score",
        "SpeedLines",
        "UpNextIndicators",
        "Judgements",
        "HitEffects"
    ];
    
    public override EventType EventType => EventType.UI_SHOW_HIDE;
    
    public Dictionary<string, ShowHideState> ShowHideStates { get; set; } = new()
    {
        ["Accuracy"] = ShowHideState.NONE,
        ["BlackBGBars"] = ShowHideState.NONE,
        ["FourByThreeBars"] = ShowHideState.NONE,
        ["VignetteBars"] = ShowHideState.NONE,
        ["MeasureBars"] = ShowHideState.NONE,
        ["LeftJudgementLine"] = ShowHideState.NONE,
        ["RightJudgementLine"] = ShowHideState.NONE,
        ["Health"] = ShowHideState.NONE,
        ["MaxCombo"] = ShowHideState.NONE,
        ["Notes"] = ShowHideState.NONE,
        ["Reticle"] = ShowHideState.NONE,
        ["Score"] = ShowHideState.NONE,
        ["SpeedLines"] = ShowHideState.NONE,
        ["UpNextIndicators"] = ShowHideState.NONE,
        ["Judgements"] = ShowHideState.NONE,
        ["HitEffects"] = ShowHideState.NONE
    };
    
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new UiShowHideEventDialog(Time, EndTime, ShowHideStates);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true })
        {
            var edited = editDialog.NewEndTime != EndTime || isNew;
            if (!edited)
            {
                foreach (var (key, value) in editDialog.NewShowHideStates)
                {
                    if (ShowHideStates.TryGetValue(key, out var oldValue))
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
                return new UiShowHideEvent
                {
                    Time = Time,
                    EndTime = editDialog.NewEndTime,
                    ShowHideStates = editDialog.NewShowHideStates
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
        
        var showElements = UiElementNames.FindAll(e => ShowHideStates[e] == ShowHideState.SHOW);
        var hideElements = UiElementNames.FindAll(e => ShowHideStates[e] == ShowHideState.HIDE);

        List<string> lines = [];
        if (showElements.Count > 0)
        {
            lines.Add(lineStart + "Show:" + string.Join('|', showElements));
        }
        if (hideElements.Count > 0)
        {
            lines.Add(lineStart + "Hide:" + string.Join('|', hideElements));
        }

        return lines.Count == 0 ? "" : string.Join("\r\n", lines);
    }

    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "ush",
            $"{Time - startTime}",
        ];

        List<int> elementStates = [];
        foreach (var name in UiElementNames)
        {
            elementStates.Add((int)ShowHideStates[name]);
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
        if (eventParams.Length != 2 || (eventParams[0] != "Show" && eventParams[0] != "Hide"))
        {
            return null;
        }
        
        var affectedElements = eventParams[1].Split('|');
        if (affectedElements.Any(e => !UiElementNames.Contains(e)))
        {
            return null;
        }

        Dictionary<string, ShowHideState> showHideStates = new();
        foreach (var e in UiElementNames)
        {
            if (affectedElements.Contains(e))
            {
                showHideStates[e] = eventParams[0] == "Show" ? ShowHideState.SHOW :
                    ShowHideState.HIDE;
            }
            else
            {
                showHideStates[e] = ShowHideState.NONE;
            }
        }

        return new UiShowHideEvent
        {
            Time = startTime,
            EndTime = endTime,
            ShowHideStates = showHideStates
        };
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 18 && chunks.Length != 19)
        {
            return null;
        }

        try
        {
            var e = new UiShowHideEvent
            {
                Time = long.Parse(chunks[1]),
            };
            if (chunks.Length == 19)
            {
                e.EndTime = long.Parse(chunks[18]);
            }
            for (var i = 0; i < UiElementNames.Count; i++)
            {
                e.ShowHideStates[UiElementNames[i]] = (ShowHideState)int.Parse(chunks[i + 2]);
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
        var other = (UiShowHideEvent)other_;
        foreach (var (key, value) in other.ShowHideStates)
        {
            if (ShowHideStates[key] == ShowHideState.NONE)
            {
                ShowHideStates[key] = value;
            }
        }
        return true;
    }
}