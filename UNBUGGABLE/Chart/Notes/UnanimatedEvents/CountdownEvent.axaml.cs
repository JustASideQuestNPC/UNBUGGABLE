using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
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

public class CountdownTypeSelectorBoxItem(CountdownType mode)
{
    public readonly CountdownType Mode = mode;
    public string Name => mode.DisplayName();
}

public partial class CountdownEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    
    private readonly long _startTime;
    
    private readonly ObservableCollection<CountdownTypeSelectorBoxItem> _typeSelectors = [];
    
    public CountdownEventDialog(long startTime, long endTime)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;

        foreach (var type in Enum.GetValues<CountdownType>())
        {
            _typeSelectors.Add(new CountdownTypeSelectorBoxItem(type));
        }
    }
    
    private void TypeSelectionChanged(object? sender, SelectionChangedEventArgs? e)
    {
        if (e == null || e.AddedItems.Count == 0)
        {
            return;
        }

        // NewMode = ((CountdownModeSelectorBoxItem)ModeSelectorBox.SelectionBoxItem).Mode;
        // BeatNumbersContainer.IsVisible = NewMode == CountdownMode.CUSTOM;
        // BeatNumbersContainer.IsEnabled = NewMode == CountdownMode.CUSTOM;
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
    public override EventType EventType => EventType.CAMERA_ZOOM;
    
    public CountdownType Type { get; set; } = CountdownType.COUNT;
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CountdownEventDialog(Time, EndTime);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEndTime != EndTime || isNew))
        {
            return new CountdownEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        return "";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "cdn",
            $"{Time - startTime}"
        ];
        if (EndTime > Time)
        {
            chunks.Add($"{EndTime - startTime}");
        }
        return string.Join(',', chunks);
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 5 && chunks.Length != 6)
        {
            return null;
        }

        try
        {
            var e = new CameraZoomEvent
            {
                Time = long.Parse(chunks[1]),
                Offset = chunks[2] == "1",
                Reverse = chunks[3] == "1",
                Zoom = double.Parse(chunks[4])
            };
            if (chunks.Length == 6)
            {
                e.EndTime = long.Parse(chunks[5]);
            }
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}