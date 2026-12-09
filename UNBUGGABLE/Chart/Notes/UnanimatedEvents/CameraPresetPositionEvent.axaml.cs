using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

internal class PresetPositionAttribute : Attribute
{
    public string Name { get; }
    public string InternalName { get; }
    public Vector3D Position { get; }
    
    internal PresetPositionAttribute(string name, string internalName, double x, double y, double z)
    {
        InternalName = internalName;
        Name = name;
        Position = new Vector3D(x, y, z);
    }
}

public static class PresetPositions
{
    public static string Name(this PresetPosition p)
    {
        return GetAttr(p)?.Name ?? Enum.GetName(p) ?? "";
    }
    
    public static string InternalName(this PresetPosition p)
    {
        return GetAttr(p)?.InternalName ?? Enum.GetName(p) ?? "";
    }

    public static Vector3D Position(this PresetPosition p)
    {
        return GetAttr(p)?.Position ?? new Vector3D(0, 0, 0);
    }
    
    private static PresetPositionAttribute? GetAttr(PresetPosition p)
    {
        var a = Attribute.GetCustomAttribute(ForValue(p),
                                             typeof(PresetPositionAttribute));
        return (PresetPositionAttribute?)a;
    }

    private static FieldInfo? ForValue(PresetPosition p)
    {
        return typeof(PresetPosition).GetField(Enum.GetName(typeof(PresetPosition), p));
    }
}

public enum PresetPosition
{
    [PresetPosition("Left", "Left", -5.5, 2, -6)] LEFT,
    [PresetPosition("Right", "Right", 5.5, 2, -6)] RIGHT,
    [PresetPosition("Left Wide", "LeftWide", -1, 2, -7.5)] LEFT_WIDE,
    [PresetPosition("Right Wide", "RightWide", 1, 2, -7.5)] RIGHT_WIDE,
    [PresetPosition("Center Wide", "Wide", 0, 2, -8)] CENTER_WIDE,
    [PresetPosition("Reset to Default", "Reset", 0, 0, 0)] RESET
}

public class PositionSelectorBoxItem(PresetPosition position)
{
    public readonly PresetPosition Position = position;
    public string Name => Position.Name();
}

public partial class CameraPresetPositionEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    public PresetPosition NewPosition { get; private set; }
    
    private readonly long _startTime;
    private readonly ObservableCollection<PositionSelectorBoxItem> _positionSelectors = [];
    
    public CameraPresetPositionEventDialog(long startTime, long endTime, PresetPosition position)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        NewPosition = position;

        foreach (var p in Enum.GetValues<PresetPosition>())
        {
            _positionSelectors.Add(new PositionSelectorBoxItem(p));
        }

        PositionSelectorBox.ItemsSource = _positionSelectors;
        PositionSelectorBox.SelectedIndex = (int)position;
        
        EndTimeBox.Text = endTime.ToString();
    }
    
    private void PositionSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e == null || e.AddedItems.Count == 0)
        {
            return;
        }

        NewPosition = ((PositionSelectorBoxItem)PositionSelectorBox.SelectionBoxItem).Position;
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

public class CameraPresetPositionEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.CAMERA_PRESET_POSITION;
    public PresetPosition Position { get; set; } = PresetPosition.LEFT;
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CameraPresetPositionEventDialog(Time, EndTime, Position);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEndTime != EndTime || editDialog.NewPosition != Position || isNew))
        {
            return new CameraPresetPositionEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime,
                Position = editDialog.NewPosition
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        return EndTime > Time ?
            $"Camera,{Time + Chart.Metadata.ChartOffset},{EndTime + Chart.Metadata.ChartOffset}," +
                $"CameraTarget:{Position.InternalName()}" :
            $"Camera,{Time + Chart.Metadata.ChartOffset},CameraTarget:{Position.InternalName()}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "cpp",
            $"{Time - startTime}",
            $"{(int)Position}"
        ];
        if (EndTime > Time)
        {
            chunks.Add($"{EndTime - startTime}");
        }
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if ((chunks.Length != 3 && chunks.Length != 4) || chunks[0] != "Camera")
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
        if (eventParams is not ["CameraTarget", _])
        {
            return null;
        }
        
        PresetPosition? position = null;
        foreach (var p in Enum.GetValues<PresetPosition>())
        {
            if (p.InternalName() == eventParams[1])
            {
                position = p;
            }
        }

        if (position == null)
        {
            return null;
        }

        return new CameraPresetPositionEvent
        {
            Time = startTime,
            EndTime = endTime,
            Position = (PresetPosition)position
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
            var e = new CameraPresetPositionEvent
            {
                Time = long.Parse(chunks[1]),
                Position = (PresetPosition)int.Parse(chunks[2])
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