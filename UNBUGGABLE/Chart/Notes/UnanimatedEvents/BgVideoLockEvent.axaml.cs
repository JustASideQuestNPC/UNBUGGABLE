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

internal class LockModeAttribute : Attribute
{
    public string Name { get; }
    public string InternalName { get; }
    
    internal LockModeAttribute(string name, string internalName)
    {
        InternalName = internalName;
        Name = name;
    }
}

public static class LockModes
{
    public static string Name(this LockMode p)
    {
        return GetAttr(p)?.Name ?? Enum.GetName(p) ?? "";
    }
    
    public static string InternalName(this LockMode p)
    {
        return GetAttr(p)?.InternalName ?? Enum.GetName(p) ?? "";
    }   
    
    private static WeatherAttribute? GetAttr(LockMode p)
    {
        var a = Attribute.GetCustomAttribute(ForValue(p),
                                             typeof(WeatherAttribute));
        return (WeatherAttribute?)a;
    }

    private static FieldInfo? ForValue(LockMode p)
    {
        return typeof(LockMode).GetField(Enum.GetName(typeof(LockMode), p));
    }
}

public enum LockMode
{
    [LockMode("None", "None")] NONE,
    [LockMode("Camera", "ToCamera")] CAMERA,
    [LockMode("World", "ToWorld")] WORLD
}

public class LockModeSelectorBoxItem(LockMode position)
{
    public readonly LockMode Position = position;
    public string Name => Position.Name();
}

public partial class BgVideoLockEventDialog : UnanimatedEventBaseDialog
{
    public LockMode NewLockMode { get; private set; }
    private readonly ObservableCollection<LockModeSelectorBoxItem> _LockModeSelectors = [];
    
    public BgVideoLockEventDialog(LockMode weather)
    {
        InitializeComponent();
        NewLockMode = weather;

        foreach (var p in Enum.GetValues<LockMode>())
        {
            _LockModeSelectors.Add(new LockModeSelectorBoxItem(p));
        }

        LockModeSelectorBox.ItemsSource = _LockModeSelectors;
        LockModeSelectorBox.SelectedIndex = (int)weather;
    }
    
    private void LockModeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e == null || e.AddedItems.Count == 0)
        {
            return;
        }

        NewLockMode = ((LockModeSelectorBoxItem)LockModeSelectorBox.SelectionBoxItem).Position;
    }
}

public class BgVideoLockEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.BG_VIDEO_LOCK;
    public LockMode LockMode { get; set; } = LockMode.NONE;
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new BgVideoLockEventDialog(LockMode);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewLockMode != LockMode || isNew))
        {
            return new BgVideoLockEvent
            {
                Time = Time,
                LockMode = editDialog.NewLockMode
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        return $"BackgroundVideo,{Time + Chart.Metadata.ChartOffset}," +
               $"Lock:{LockMode.InternalName()}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "lbv",
            $"{Time - startTime}",
            $"{(int)LockMode}"
        ];
        if (EndTime > Time)
        {
            chunks.Add($"{EndTime - startTime}");
        }
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["BackgroundVideo", _, _])
        {
            return null;
        }
        
        var eventParams = chunks[^1].Split(':');
        
        if (eventParams[0] == "Lock")
        {
            if (eventParams.Length != 2)
            {
                return null;
            }
            
            LockMode? lockMode = null;
            foreach (var l in Enum.GetValues<LockMode>())
            {
                if (l.InternalName() == eventParams[1])
                {
                    lockMode = l;
                }
            }

            if (lockMode == null)
            {
                return null;
            }

            return new BgVideoLockEvent
            {
                Time = startTime,
                LockMode = lockMode.Value
            };
        }

        return null;
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 3 && chunks.Length != 4)
        {
            return null;
        }

        try
        {
            var e = new BgVideoLockEvent
            {
                Time = long.Parse(chunks[1]),
                LockMode = (LockMode)int.Parse(chunks[2])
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