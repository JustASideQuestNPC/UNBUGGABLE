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

internal class AspectRatioAttribute : Attribute
{
    public string Name { get; }
    public string InternalName { get; }
    
    internal AspectRatioAttribute(string name, string internalName)
    {
        InternalName = internalName;
        Name = name;
    }
}

public static class AspectRatios
{
    public static string Name(this AspectRatio p)
    {
        return GetAttr(p)?.Name ?? Enum.GetName(p) ?? "";
    }
    
    public static string InternalName(this AspectRatio p)
    {
        return GetAttr(p)?.InternalName ?? Enum.GetName(p) ?? "";
    }   
    
    private static AspectRatioAttribute? GetAttr(AspectRatio p)
    {
        var a = Attribute.GetCustomAttribute(ForValue(p),
                                             typeof(AspectRatioAttribute));
        return (AspectRatioAttribute?)a;
    }

    private static FieldInfo? ForValue(AspectRatio p)
    {
        return typeof(AspectRatio).GetField(Enum.GetName(typeof(AspectRatio), p));
    }
}

public enum AspectRatio
{
    [AspectRatio("No Scaling", "NoScaling")] NO_SCALING,
    [AspectRatio("Fit Vertically", "FitVertically")] FIT_VERTICAL,
    [AspectRatio("Fit Horizontally", "FitHorizontally")] FIT_HORIZONTAL,
    [AspectRatio("Fit Inside", "FitInside")] FIT_INSIDE,
    [AspectRatio("Fit Outside", "FitOutside")] FIT_OUTSIDE,
    [AspectRatio("Stretch", "Stretch")] STRETCH
}

public class AspectRatioSelectorBoxItem(AspectRatio ratio)
{
    public readonly AspectRatio Ratio = ratio;
    public string Name => Ratio.Name();
}

public partial class BgVideoAspectRatioEventDialog : UnanimatedEventBaseDialog
{
    public AspectRatio NewAspectRatio { get; private set; }
    private readonly ObservableCollection<AspectRatioSelectorBoxItem> _AspectRatioSelectors = [];
    
    public BgVideoAspectRatioEventDialog(AspectRatio AspectRatio)
    {
        InitializeComponent();
        NewAspectRatio = AspectRatio;

        foreach (var p in Enum.GetValues<AspectRatio>())
        {
            _AspectRatioSelectors.Add(new AspectRatioSelectorBoxItem(p));
        }

        AspectRatioSelectorBox.ItemsSource = _AspectRatioSelectors;
        AspectRatioSelectorBox.SelectedIndex = (int)AspectRatio;
    }
    
    private void AspectRatioSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (AspectRatioSelectorBox.SelectionBoxItem == null || e.AddedItems.Count == 0)
        {
            return;
        }

        NewAspectRatio =
            ((AspectRatioSelectorBoxItem)AspectRatioSelectorBox.SelectionBoxItem).Ratio;
    }
}

public class BgVideoAspectRatioEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.BG_VIDEO_ASPECT_RATIO;
    public AspectRatio AspectRatio { get; set; } = AspectRatio.NO_SCALING;
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new BgVideoAspectRatioEventDialog(AspectRatio);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewAspectRatio != AspectRatio || isNew))
        {
            return new BgVideoAspectRatioEvent
            {
                Time = Time,
                AspectRatio = editDialog.NewAspectRatio
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        return $"BackgroundVideo,{Time + Chart.Metadata.ChartOffset}," +
               $"AspectRatioMode:{AspectRatio.InternalName()}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "bar",
            $"{Time - startTime}",
            $"{(int)AspectRatio}"
        ];
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["BackgroundVideo", _, _])
        {
            return null;
        }
        
        var eventParams = chunks[2].Split(':');
        if (eventParams is not ["AspectRatioMode", _])
        {
            return null;
        }
        
        AspectRatio? ratio = null;
        foreach (var r in Enum.GetValues<AspectRatio>())
        {
            if (r.InternalName() == eventParams[1])
            {
                ratio = r;
                break;
            }
        }

        if (ratio != null)
        {
            return new BgVideoAspectRatioEvent
            {
                Time = startTime,
                AspectRatio = ratio.Value
            };
        }

        return null;
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 3)
        {
            return null;
        }

        try
        {
            return new BgVideoAspectRatioEvent
            {
                Time = long.Parse(chunks[1]),
                AspectRatio = (AspectRatio)int.Parse(chunks[2])
            };
        }
        catch (FormatException)
        {
            return null;
        }
    }
}