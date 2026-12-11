using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Converters;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using AvaloniaColorPicker;
using CommandLine;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

internal class ColorPresetAttribute : Attribute
{
    public string DisplayName { get; }
    public string ColorCode { get; }
    
    internal ColorPresetAttribute(string displayName, string colorCode)
    {
        ColorCode = colorCode;
        DisplayName = displayName;
    }
}

public static class ColorPresets
{
    public static string DisplayName(this ColorPreset c)
    {
        return GetAttr(c)?.DisplayName ?? Enum.GetName(c) ?? "";
    }

    public static string ColorCode(this ColorPreset c)
    {
        return GetAttr(c)?.ColorCode ?? Enum.GetName(c) ?? "";
    }
    
    private static ColorPresetAttribute? GetAttr(ColorPreset c)
    {
        var a = Attribute.GetCustomAttribute(ForValue(c), typeof(ColorPresetAttribute));
        return (ColorPresetAttribute?)a;
    }

    private static FieldInfo? ForValue(ColorPreset c)
    {
        return typeof(ColorPreset).GetField(Enum.GetName(typeof(ColorPreset), c));
    }
}

public enum ColorPreset
{
    [ColorPreset("Custom", "")] CUSTOM, // custom is special and doesn't use a code
    [ColorPreset("Reset", "Reset")] RESET, // "Reset" can be added to the event like a color code
    [ColorPreset("White", "#FFFFFFFF")] WHITE,
    [ColorPreset("Pink", "#FF4972FF")] PINK,
    [ColorPreset("Purple", "#E100FFFF")] PURPLE,
    [ColorPreset("Blue", "#00B4FFFF")] BLUE,
    [ColorPreset("Green", "#99FF00FF")] GREEN,
    [ColorPreset("Orange", "#FF9F00FF")] ORANGE,
    [ColorPreset("Yellow", "#FFE600FF")] YELLOW,
    [ColorPreset("Gold", "#FFD700FF")] GOLD,
    [ColorPreset("Red", "#FF0000FF")] RED,
    [ColorPreset("Crimson", "#DC143CFF")] CRIMSON,
    [ColorPreset("Magenta", "#FF00B4FF")] MAGENTA,
    [ColorPreset("Indigo", "#4B0082FF")] INDIGO,
    [ColorPreset("Lavender", "#B57EDCFF")] LAVENDER,
    [ColorPreset("Sky", "#87CEEBFF")] SKY,
    [ColorPreset("Turquoise", "#40E0D0FF")] TURQUOISE,
    [ColorPreset("Cyan", "#00FFE6FF")] CYAN,
    [ColorPreset("Teal", "#00C8B4FF")] TEAL,
    [ColorPreset("Mint", "#AAFFC3")] MINT,
    [ColorPreset("Lime", "#00FF80FF")] LIME,
    [ColorPreset("Brown", "#8B4513FF")] BROWN,
    [ColorPreset("Gray", "#808080FF")] GRAY,
}

public class NoteColorPresetSelectorBoxItem(ColorPreset color)
{
    public readonly ColorPreset Color = color;
    public string DisplayName => Color.DisplayName();
}

public partial class NoteColorEventDialog : UnanimatedEventBaseDialog
{
    public Color NewCustomColor => _colorPicker.Color;
    public ColorPreset NewPreset { get; private set; }
    public long NewEndTime { get; private set; }
    private readonly long _startTime;
    
    private readonly CustomColorPicker _colorPicker;
    
    private readonly ObservableCollection<NoteColorPresetSelectorBoxItem>
        _colorPresetSelectors = [];
    
    public NoteColorEventDialog(long startTime, long endTime, Color customColor, ColorPreset preset,
        Dictionary<string, bool> noteTypes, Dictionary<string, bool> lanes)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        EndTimeBox.Text = endTime.ToString();

        _colorPicker = new CustomColorPicker(ColorCanvas, ColorCodeBox, ColorPreview)
        {
            Color = customColor
        };
        
        NormalNoteToggle.IsChecked = noteTypes["Normal"];
        DoubleNoteToggle.IsChecked = noteTypes["Double"];
        SpikeToggle.IsChecked = noteTypes["Spike"];
        CenterNoteToggle.IsChecked = noteTypes["Pink"];
        
        TopLeftToggle.IsChecked = lanes["TopLeft"];
        TopRightToggle.IsChecked = lanes["TopRight"];
        BottomLeftToggle.IsChecked = lanes["LowLeft"];
        BottomRightToggle.IsChecked = lanes["LowRight"];
        CenterLeftToggle.IsChecked = lanes["CenterLeft"];
        CenterRightToggle.IsChecked = lanes["CenterRight"];

        foreach (var noteType in Enum.GetValues<ColorPreset>())
        {
            _colorPresetSelectors.Add(new NoteColorPresetSelectorBoxItem(noteType));
        }
        
        PresetSelectorBox.ItemsSource = _colorPresetSelectors;
        PresetSelectorBox.SelectedIndex = (int)preset;
        NewPreset = preset;
        
        if (NewPreset != ColorPreset.CUSTOM)
        {
            ColorCanvas.IsEnabled = false;
            ColorCanvas.Opacity = 0.5;
            ColorCodeBox.IsEnabled = false;
            ColorCodeBox.Opacity = 0.5;
            ColorPreview.IsEnabled = false;

            if (NewPreset != ColorPreset.RESET)
            {
                ColorPreview.CurrentColor =
                    ColorToHexConverter.ParseHexString(NewPreset.ColorCode(),
                                                       AlphaComponentPosition.Trailing) ??
                    Colors.Transparent;
            }
        }
        else
        {
            ColorCanvas.IsEnabled = true;
            ColorCanvas.Opacity = 1;
            ColorCodeBox.IsEnabled = true;
            ColorCodeBox.Opacity = 1;
            ColorPreview.IsEnabled = true;
        }
    }

    public Dictionary<string, bool> GetNoteTypes() => new()
    {
        ["Normal"] = NormalNoteToggle.IsChecked ?? false,
        ["Double"] = DoubleNoteToggle.IsChecked ?? false,
        ["Spike"] = SpikeToggle.IsChecked ?? false,
        ["Pink"] = CenterNoteToggle.IsChecked ?? false
    };

    public Dictionary<string, bool> GetLanes() => new()
    {
        ["TopLeft"] = TopLeftToggle.IsChecked ?? false,
        ["TopRight"] = TopRightToggle.IsChecked ?? false,
        ["LowLeft"] = BottomLeftToggle.IsChecked ?? false,
        ["LowRight"] = BottomRightToggle.IsChecked ?? false,
        ["CenterLeft"] = CenterLeftToggle.IsChecked ?? false,
        ["CenterRight"] = CenterRightToggle.IsChecked ?? false
    };
    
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

    private void PresetSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count == 0)
        {
            return;
        }
        
        NewPreset = ((NoteColorPresetSelectorBoxItem)PresetSelectorBox.SelectionBoxItem).Color;
        if (NewPreset != ColorPreset.CUSTOM)
        {
            ColorCanvas.IsEnabled = false;
            ColorCanvas.Opacity = 0.5;
            ColorCodeBox.IsEnabled = false;
            ColorCodeBox.Opacity = 0.5;
            ColorPreview.IsEnabled = false;

            if (NewPreset != ColorPreset.RESET)
            {
                ColorPreview.CurrentColor =
                    ColorToHexConverter.ParseHexString(NewPreset.ColorCode(),
                                                       AlphaComponentPosition.Trailing) ??
                    Colors.Transparent;
            }
        }
        else
        {
            ColorCanvas.IsEnabled = true;
            ColorCanvas.Opacity = 1;
            ColorCodeBox.IsEnabled = true;
            ColorCodeBox.Opacity = 1;
            ColorPreview.IsEnabled = true;
        }
    }
}

public class NoteColorEvent : UnanimatedEventBase
{
    private static readonly List<string> NoteTypeNames = [
        "Normal",
        "Double",
        "Spike",
        "Pink"
    ];
    
    private static readonly List<string> LaneNames = [
        "TopLeft",
        "TopRight",
        "LowLeft",
        "LowRight",
        "CenterLeft",
        "CenterRight"
    ];
    
    public override EventType EventType => EventType.NOTE_COLOR;
    public Color CustomColor { get; set; } = Colors.White;
    public ColorPreset Preset { get; set; } = ColorPreset.CUSTOM;

    public Dictionary<string, bool> NoteTypes { get; private init; } = new()
    {
        ["Normal"] = false,
        ["Double"] = false,
        ["Spike"] = false,
        ["Pink"] = false // freestyles and mashes
    };

    public Dictionary<string, bool> Lanes { get; private init; } = new()
    {
        ["TopLeft"] = false,
        ["TopRight"] = false,
        ["LowLeft"] = false,
        ["LowRight"] = false,
        ["CenterLeft"] = false,
        ["CenterRight"] = false
    };
    
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new NoteColorEventDialog(Time, EndTime, CustomColor, Preset, NoteTypes,
                                                  Lanes);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true })
        {
            var updated = editDialog.NewEndTime != EndTime ||
                          editDialog.NewCustomColor != CustomColor ||
                          editDialog.NewPreset != Preset || isNew;
            var newNoteTypes = editDialog.GetNoteTypes();
            var newLanes = editDialog.GetLanes();
            
            if (!updated)
            {
                foreach (var (key, value) in newNoteTypes)
                {
                    if (NoteTypes[key] != value)
                    {
                        updated = true;
                        break;
                    }
                }
            }

            if (!updated)
            {
                foreach (var (key, value) in newLanes)
                {
                    if (Lanes[key] != value)
                    {
                        updated = true;
                        break;
                    }
                }
            }

            if (updated)
            {
                return new NoteColorEvent
                {
                    Time = Time,
                    EndTime = editDialog.NewEndTime,
                    Preset = editDialog.NewPreset,
                    CustomColor = editDialog.NewCustomColor,
                    NoteTypes = newNoteTypes,
                    Lanes = newLanes
                };
            }
        }

        return null;
    }
    
    public override string ToEventString()
    {
        var lineStart = EndTime > Time ?
            $"Gameplay,{Time + Chart.Metadata.ChartOffset}," +
                $"{EndTime + Chart.Metadata.ChartOffset}," :
            $"Gameplay,{Time + Chart.Metadata.ChartOffset},";

        List<string> affectedNoteTypes = [];
        foreach (var (key, value) in NoteTypes)
        {
            if (value)
            {
                affectedNoteTypes.Add(key);
            }
        }
        
        List<string> affectedLanes = [];
        foreach (var (key, value) in Lanes)
        {
            if (value)
            {
                affectedLanes.Add(key);
            }
        }

        List<string> eventParams = [
            "NoteColours", // wtf stefy, i'm too patriotic for canadian spelling
            string.Join('|', affectedNoteTypes),
            string.Join('|', affectedLanes),
        ];

        if (Preset == ColorPreset.CUSTOM)
        {
            eventParams.Add(ColorToHexConverter.ToHexString(CustomColor,
                                                            AlphaComponentPosition.Trailing, true,
                                                            true));
        }
        else
        {
            eventParams.Add(Preset.ColorCode());
        }
        
        return lineStart + string.Join(':', eventParams);
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "ncl",
            $"{Time - startTime}"
        ];

        var noteTypeStates = "";
        foreach (var typeName in NoteTypeNames)
        {
            noteTypeStates += NoteTypes[typeName] ? "1" : "0";
        }
        chunks.Add(noteTypeStates);
        
        var laneStates = "";
        foreach (var laneName in LaneNames)
        {
            laneStates += Lanes[laneName] ? "1" : "0";
        }
        chunks.Add(laneStates);
        
        chunks.Add($"{(int)Preset}");
        
        chunks.Add(
            ColorToHexConverter.ToHexString(CustomColor, AlphaComponentPosition.Trailing, true,
                                            true));
        
        if (EndTime > Time)
        {
            chunks.Add($"{EndTime - startTime}");
        }
        
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if ((chunks.Length != 3 && chunks.Length != 4) || chunks[0] != "Gameplay")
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
        if (eventParams is not ["NoteColours", _, _, _])
        {
            return null;
        }
        
        var e = new NoteColorEvent
        {
            Time = startTime,
            EndTime = endTime
        };

        var noteTypeStrings = eventParams[1].Split(new[] { '|', ';' });
        foreach (var noteTypeString in noteTypeStrings)
        {
            if (e.NoteTypes.ContainsKey(noteTypeString))
            {
                e.NoteTypes[noteTypeString] = true;
            }
        }
        
        var laneStrings = eventParams[2].Split(new[] { '|', ';' });
        foreach (var laneString in laneStrings)
        {
            if (e.Lanes.ContainsKey(laneString))
            {
                e.Lanes[laneString] = true;
            }
        }
        
        var colorString = eventParams[3];
        if (colorString == "Reset")
        {
            e.Preset = ColorPreset.RESET;
            e.CustomColor = Colors.Transparent;
            return e;
        }
        
        var color = ColorToHexConverter.ParseHexString(eventParams[3],
                                                       AlphaComponentPosition.Trailing);
        if (color == null)
        {
            return null;
        }
        
        e.CustomColor = color.Value;
        foreach (var preset in Enum.GetValues<ColorPreset>())
        {   
            if (preset.ColorCode() == colorString)
            {
                e.Preset = preset;
                break;
            }
        }
        
        e.CustomColor = color.Value;
        return e;
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 6 && chunks.Length != 7)
        {
            return null;
        }

        try
        {
            var e = new NoteColorEvent
            {
                Time = long.Parse(chunks[1]),
            };
            
            if (chunks.Length == 7)
            {
                e.EndTime = long.Parse(chunks[6]);
            }

            for (var i = 0; i < NoteTypeNames.Count; ++i)
            {
                e.NoteTypes[NoteTypeNames[i]] = chunks[2][i] == '1';
            }

            for (var i = 0; i < LaneNames.Count; ++i)
            {
                e.Lanes[LaneNames[i]] = chunks[3][i] == '1';
            }
            
            e.Preset = (ColorPreset)int.Parse(chunks[4]);
            
            e.CustomColor = ColorToHexConverter.ParseHexString(chunks[5],
                                                               AlphaComponentPosition.Trailing) ??
                            Colors.Transparent;
            
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}