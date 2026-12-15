using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

internal class CountdownTypeAttribute : Attribute
{
    public string DisplayName { get; }
    
    internal CountdownTypeAttribute(string displayName)
    {
        DisplayName = displayName;
    }
}

public static class CountdownTypes
{
    public static string DisplayName(this CountdownType s)
    {
        return GetAttr(s)?.DisplayName ?? Enum.GetName(s) ?? "";
    }
    
    private static CountdownTypeAttribute? GetAttr(CountdownType s)
    {
        var a = Attribute.GetCustomAttribute(ForValue(s),
                                             typeof(CountdownTypeAttribute));
        return (CountdownTypeAttribute?)a;
    }

    private static FieldInfo? ForValue(CountdownType s)
    {
        return typeof(CountdownType).GetField(Enum.GetName(typeof(CountdownType), s));
    }
}

public enum CountdownType
{
    [CountdownType("Count")] COUNT,
    [CountdownType("Tick")] TICK,
    [CountdownType("Display")] DISPLAY,
    [CountdownType("Text")] TEXT
}

public class CountdownTypeSelectorBoxItem(CountdownType type)
{
    public readonly CountdownType Type = type;
    public string Name => Type.DisplayName();
}

public partial class CountdownEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    public CountdownType NewType { get; private set; }
    public int NewCountNumber => (int)(CountNumberBox.Value ?? 0);
    public string NewCustomText => CustomTextBox.Text ?? "";
    
    private readonly long _startTime;
    
    private readonly ObservableCollection<CountdownTypeSelectorBoxItem> _typeSelectors = [];
    
    public CountdownEventDialog(long startTime, long endTime, CountdownType currentType,
        int countNumber, string customText)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;

        foreach (var type in Enum.GetValues<CountdownType>())
        {
            _typeSelectors.Add(new CountdownTypeSelectorBoxItem(type));
        }
        
        TypeSelectorBox.ItemsSource = _typeSelectors;
        TypeSelectorBox.SelectedIndex = (int)currentType;
        CountNumberBox.Value = countNumber;
        CustomTextBox.Text = customText;
        EndTimeBox.Text = endTime.ToString();
        
        CountNumberContainer.IsVisible =
            currentType is CountdownType.COUNT or CountdownType.DISPLAY;
        CountNumberContainer.IsEnabled = 
            currentType is CountdownType.COUNT or CountdownType.DISPLAY;
        CustomTextContainer.IsVisible = currentType == CountdownType.TEXT;
        CustomTextContainer.IsEnabled = currentType == CountdownType.TEXT;
    }
    
    private void TypeSelectionChanged(object? sender, SelectionChangedEventArgs? e)
    {
        if (e == null || e.AddedItems.Count == 0)
        {
            return;
        }

        NewType = ((CountdownTypeSelectorBoxItem)TypeSelectorBox.SelectionBoxItem).Type;
        
        CountNumberContainer.IsVisible = NewType is CountdownType.COUNT or CountdownType.DISPLAY;
        CountNumberContainer.IsEnabled = NewType is CountdownType.COUNT or CountdownType.DISPLAY;
        CustomTextContainer.IsVisible = NewType == CountdownType.TEXT;
        CustomTextContainer.IsEnabled = NewType == CountdownType.TEXT;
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

public class CountdownEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.COUNTDOWN;
    
    public CountdownType Type { get; set; } = CountdownType.COUNT;
    public int CountNumber { get; set; } = -1;
    public string CustomText { get; set; } = "";
    
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CountdownEventDialog(Time, EndTime, Type, CountNumber, CustomText);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEndTime != EndTime || editDialog.NewType != Type ||
             editDialog.NewCountNumber != CountNumber || editDialog.NewCustomText != CustomText ||
             isNew))
        {
            return new CountdownEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime,
                Type = editDialog.NewType,
                CountNumber = editDialog.NewCountNumber,
                CustomText = editDialog.NewCustomText
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        var eventString = EndTime > Time ?
            $"Countdown,{Time + Chart.Metadata.ChartOffset}," +
                $"{EndTime + Chart.Metadata.ChartOffset}," :
            $"Countdown,{Time + Chart.Metadata.ChartOffset},";

        eventString += Type switch
        {
            CountdownType.COUNT => $"Count:{CountNumber}",
            CountdownType.TICK => "Tick",
            CountdownType.DISPLAY => $"Display:{CountNumber}",
            CountdownType.TEXT => $"Text:{CustomText}",
            _ => throw new ArgumentOutOfRangeException()
        };
        
        return eventString;
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "ccd",
            $"{Time - startTime}",
            $"{(int)Type}"
        ];

        if (Type is CountdownType.COUNT or CountdownType.DISPLAY)
        {
            chunks.Add($"{CountNumber}");
        }
        else if (Type is CountdownType.TEXT)
        {
            chunks.Add($"/{CustomText}/");
        }
        
        if (EndTime > Time)
        {
            chunks.Add($"{EndTime - startTime}");
        }
        
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if ((chunks.Length != 3 && chunks.Length != 4) || chunks[0] != "Countdown")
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
        switch (eventParams[0])
        {
            case "Count":
            case "Display":
                if (eventParams.Length != 2 || !int.TryParse(eventParams[1], out var count))
                {
                    return null;
                }

                return new CountdownEvent
                {
                    Time = startTime,
                    EndTime = endTime,
                    Type = eventParams[0] == "Count" ? CountdownType.COUNT : CountdownType.DISPLAY,
                    CountNumber = count
                };
            case "Tick":
                return new CountdownEvent
                {
                    Time = startTime,
                    EndTime = endTime,
                    Type = CountdownType.TICK
                };
            case "Text":
                return new CountdownEvent
                {
                    Time = startTime,
                    EndTime = endTime,
                    Type = CountdownType.TEXT,
                    CustomText = eventParams.Length == 2 ? eventParams[1] : ""
                };
            default:
                return null;
        }
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 4 && chunks.Length != 5)
        {
            return null;
        }

        try
        {
            var e = new CountdownEvent
            {
                Time = long.Parse(chunks[1]),
                Type = (CountdownType)int.Parse(chunks[2]),
            };

            if (e.Type is CountdownType.COUNT or CountdownType.DISPLAY)
            {
                e.CountNumber = int.Parse(chunks[3]);
            }
            else if (e.Type is CountdownType.TEXT)
            {
                e.CustomText = chunks[3][1..^1]; // strip single quotes
            }
            
            if (chunks.Length == 5)
            {
                e.EndTime = long.Parse(chunks[4]);
            }
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}