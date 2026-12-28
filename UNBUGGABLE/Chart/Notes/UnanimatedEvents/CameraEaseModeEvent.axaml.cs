using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

internal class EaseModeAttribute : Attribute
{
    public string Name { get; }
    public string InternalName { get; }
    
    internal EaseModeAttribute(string name, string internalName)
    {
        InternalName = internalName;
        Name = name;
    }
}

public static class EaseModes
{
    public static string Name(this EaseMode p)
    {
        return GetAttr(p)?.Name ?? Enum.GetName(p) ?? "";
    }
    
    public static string InternalName(this EaseMode p)
    {
        return GetAttr(p)?.InternalName ?? Enum.GetName(p) ?? "";
    }   
    
    private static EaseModeAttribute? GetAttr(EaseMode p)
    {
        var a = Attribute.GetCustomAttribute(ForValue(p),
                                             typeof(EaseModeAttribute));
        return (EaseModeAttribute?)a;
    }

    private static FieldInfo? ForValue(EaseMode p)
    {
        return typeof(EaseMode).GetField(Enum.GetName(typeof(EaseMode), p));
    }
}

public enum EaseMode
{
    [EaseMode("Base Game", "BaseGame")] BASE_GAME,
    [EaseMode("Linear", "Linear")] LINEAR,
    [EaseMode("Sine (In)", "InSine")] SINE_IN,
    [EaseMode("Sine (Out)", "OutSine")] SINE_OUT,
    [EaseMode("Sine (In/Out)", "InOutSine")] SINE_IN_OUT,
    [EaseMode("Quadratic (In)", "InQuad")] QUAD_IN,
    [EaseMode("Quadratic (Out)", "OutQuad")] QUAD_OUT,
    [EaseMode("Quadratic (In/Out)", "InOutQuad")] QUAD_IN_OUT,
    [EaseMode("Cubic (In)", "InCubic")] CUBIC_IN,
    [EaseMode("Cubic (Out)", "OutCubic")] CUBIC_OUT,
    [EaseMode("Cubic (In/Out)", "InOutCubic")] CUBIC_IN_OUT,
    [EaseMode("Quartic (In)", "InQuart")] QUART_IN,
    [EaseMode("Quartic (Out)", "OutQuart")] QUART_OUT,
    [EaseMode("Quartic (In/Out)", "InOutQuart")] QUART_IN_OUT,
    [EaseMode("Quintic (In)", "InQuint")] QUINT_IN,
    [EaseMode("Quintic (Out)", "OutQuint")] QUINT_OUT,
    [EaseMode("Quintic (In/Out)", "InOutQuint")] QUINT_IN_OUT,
    [EaseMode("Exponential (In)", "InExpo")] EXPO_IN,
    [EaseMode("Exponential (Out)", "OutExpo")] EXPO_OUT,
    [EaseMode("Exponential (In/Out)", "InOutExpo")] EXPO_IN_OUT,
    [EaseMode("Circular (In)", "InCirc")] CIRC_IN,
    [EaseMode("Circular (Out)", "OutCirc")] CIRC_OUT,
    [EaseMode("Circular (In/Out)", "InOutCirc")] CIRC_IN_OUT,
    [EaseMode("Elastic (In)", "InElastic")] ELASTIC_IN,
    [EaseMode("Elastic (Out)", "OutElastic")] ELASTIC_OUT,
    [EaseMode("Elastic (In/Out)", "InOutElastic")] ELASTIC_IN_OUT,
    [EaseMode("Back (In)", "InBack")] BACK_IN,
    [EaseMode("Back (Out)", "OutBack")] BACK_OUT,
    [EaseMode("Back (In/Out)", "InOutBack")] BACK_IN_OUT,
    [EaseMode("Bounce (In)", "InBounce")] BOUNCE_IN,
    [EaseMode("Bounce (Out)", "OutBounce")] BOUNCE_OUT,
    [EaseMode("Bounce (In/Out)", "InOutBounce")] BOUNCE_IN_OUT,
    [EaseMode("Flash", "Flash")] FLASH_NONE,
    [EaseMode("Flash (In)", "InFlash")] FLASH_IN,
    [EaseMode("Flash (Out)", "OutFlash")] FLASH_OUT,
    [EaseMode("Flash (In/Out)", "InOutFlash")] FLASH_IN_OUT,
    [EaseMode("Custom Bezier", "CubicBezier")] CUBIC_BEZIER
}

public class EaseModeSelectorBoxItem(EaseMode mode)
{
    public readonly EaseMode Mode = mode;
    public string Name => Mode.Name();
}

public partial class CameraEaseModeEventDialog : UnanimatedEventBaseDialog
{
    public EaseMode NewEaseMode { get; private set; }
    public Vector NewBezierStart => new((double)(StartXInput.Value ?? 0),
                                        (double)(StartYInput.Value ?? 0));
    public Vector NewBezierEnd => new((double)(EndXInput.Value ?? 0),
                                      (double)(EndYInput.Value ?? 0));
    
    private readonly ObservableCollection<EaseModeSelectorBoxItem> _easeModeSelectors = [];
    
    public CameraEaseModeEventDialog(EaseMode easeMode, Vector bezierStart, Vector bezierEnd)
    {
        InitializeComponent();
        NewEaseMode = easeMode;

        foreach (var p in Enum.GetValues<EaseMode>())
        {
            _easeModeSelectors.Add(new EaseModeSelectorBoxItem(p));
        }

        EaseModeSelectorBox.ItemsSource = _easeModeSelectors;
        EaseModeSelectorBox.SelectedIndex = (int)easeMode;
        
        BezierConfigContainer.IsVisible = NewEaseMode == EaseMode.CUBIC_BEZIER;
        BezierConfigContainer.IsEnabled = NewEaseMode == EaseMode.CUBIC_BEZIER;
        
        StartXInput.Value = (decimal)bezierStart.X;
        StartYInput.Value = (decimal)bezierStart.Y;
        EndXInput.Value = (decimal)bezierEnd.X;
        EndYInput.Value = (decimal)bezierEnd.Y;
    }
    
    private void EaseModeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (EaseModeSelectorBox.SelectionBoxItem == null || e.AddedItems.Count == 0)
        {
            return;
        }

        NewEaseMode = ((EaseModeSelectorBoxItem)EaseModeSelectorBox.SelectionBoxItem).Mode;
        
        BezierConfigContainer.IsVisible = NewEaseMode == EaseMode.CUBIC_BEZIER;
        BezierConfigContainer.IsEnabled = NewEaseMode == EaseMode.CUBIC_BEZIER;
    }

    private void OpenBezierCalculatorButtonClick(object? sender, RoutedEventArgs e)
    {
        // link to stefy's bezier calculator
        Process.Start(new ProcessStartInfo
        {
            FileName = "https://www.desmos.com/calculator/pqykqzqxp2",
            UseShellExecute = true,
        });
    }
}

public class CameraEaseModeEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.CAMERA_EASE_MODE;
    public EaseMode EaseMode { get; init; } = EaseMode.BASE_GAME;
    public Vector BezierStart { get; init; } = new(0, 0);
    public Vector BezierEnd { get; init; } = new(0, 0);
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CameraEaseModeEventDialog(EaseMode, BezierStart, BezierEnd);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEaseMode != EaseMode || editDialog.NewBezierStart != BezierStart ||
             editDialog.NewBezierEnd != BezierEnd || isNew))
        {
            return new CameraEaseModeEvent
            {
                Time = Time,
                EaseMode = editDialog.NewEaseMode,
                BezierStart = editDialog.NewBezierStart,
                BezierEnd = editDialog.NewBezierEnd
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        var eventString = $"Camera,{Time + Chart.Metadata.ChartOffset},EaseMode:{EaseMode.InternalName()}";
        if (EaseMode == EaseMode.CUBIC_BEZIER)
        {
            eventString += $":{BezierStart.X}:{BezierStart.Y}:{BezierEnd.X}:{BezierEnd.Y}";
        }

        return eventString;
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "cem",
            $"{Time - startTime}",
            $"{(int)EaseMode}",
            $"{BezierStart.X}",
            $"{BezierStart.Y}",
            $"{BezierEnd.X}",
            $"{BezierEnd.Y}"
        ];
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["Camera", _, _])
        {
            return null;
        }
        
        var eventParams = chunks[2].Split(':');
        if (eventParams is ["EaseMode", "CubicBezier", _, _, _, _])
        {
            if (!double.TryParse(eventParams[2], out var x1) ||
                !double.TryParse(eventParams[3], out var y1) ||
                !double.TryParse(eventParams[4], out var x2) ||
                !double.TryParse(eventParams[5], out var y2))
            {
                return null;
            }

            return new CameraEaseModeEvent
            {
                Time = startTime,
                EaseMode = EaseMode.CUBIC_BEZIER,
                BezierStart = new Vector(x1, y1),
                BezierEnd = new Vector(x2, y2)
            };
        }
        
        if (eventParams is not ["EaseMode", _])
        {
            return null;
        }
        
        EaseMode? easeMode = null;
        foreach (var e in Enum.GetValues<EaseMode>())
        {
            if (e.InternalName() == eventParams[1])
            {
                easeMode = e;
            }
        }

        if (easeMode == null)
        {
            return null;
        }

        return new CameraEaseModeEvent
        {
            Time = startTime,
            EaseMode = (EaseMode)easeMode
        };
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 7)
        {
            return null;
        }

        try
        {
            return new CameraEaseModeEvent
            {
                Time = long.Parse(chunks[1]),
                EaseMode = (EaseMode)int.Parse(chunks[2]),
                BezierStart = new Vector(double.Parse(chunks[3]), double.Parse(chunks[4])),
                BezierEnd = new Vector(double.Parse(chunks[5]), double.Parse(chunks[6]))
            };
        }
        catch (FormatException)
        {
            return null;
        }
    }
}