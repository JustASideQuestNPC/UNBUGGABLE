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

public partial class NoteInRangeColorEventDialog : UnanimatedEventBaseDialog
{
    public Color NewCustomColor => _colorPicker.Color;
    public ColorPreset NewPreset { get; private set; }
    public long NewEndTime { get; private set; }
    private readonly long _startTime;
    
    private readonly CustomColorPicker _colorPicker;
    
    private readonly ObservableCollection<NoteColorPresetSelectorBoxItem> _colorPresetSelectors = [];
    
    public NoteInRangeColorEventDialog(long startTime, long endTime, Color customColor,
        ColorPreset preset)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        EndTimeBox.Text = endTime.ToString();

        _colorPicker = new CustomColorPicker(ColorCanvas, ColorCodeBox, ColorPreview)
        {
            Color = customColor
        };
        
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

public class NoteInRangeColorEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.NOTE_IN_RANGE_COLOR;
    public Color CustomColor { get; set; } = Colors.White;
    public ColorPreset Preset { get; set; } = ColorPreset.CUSTOM;
    
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new NoteInRangeColorEventDialog(Time, EndTime, CustomColor, Preset);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEndTime != EndTime || editDialog.NewCustomColor != CustomColor || 
             editDialog.NewPreset != Preset || isNew))
        {
            return new NoteInRangeColorEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime,
                CustomColor = editDialog.NewCustomColor
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        var lineStart = EndTime > Time ?
            $"Gameplay,{Time + Chart.Metadata.ChartOffset}," +
                $"{EndTime + Chart.Metadata.ChartOffset}," :
            $"Gameplay,{Time + Chart.Metadata.ChartOffset},";
        
        List<string> eventParams = [
            "NoteInRangeColour", // wtf stefy, i'm too patriotic for canadian spelling
            ColorToHexConverter.ToHexString(CustomColor, AlphaComponentPosition.Trailing, true,
                                            true)
        ];
        
        return lineStart + string.Join(':', eventParams);
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "nrc",
            $"{Time - startTime}",
            $"{(int)Preset}",
            ColorToHexConverter.ToHexString(CustomColor, AlphaComponentPosition.Trailing, true,
                                            true)
        ];
        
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
        if (eventParams is not ["NoteInRangeColour", _])
        {
            return null;
        }
        
        var e = new NoteInRangeColorEvent
        {
            Time = startTime,
            EndTime = endTime
        };
        
        var colorString = eventParams[1];
        if (colorString == "Reset")
        {
            e.Preset = ColorPreset.RESET;
            e.CustomColor = Colors.Transparent;
            return e;
        }
        
        var color = ColorToHexConverter.ParseHexString(eventParams[1],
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
        
        return e;
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 4 && chunks.Length != 5)
        {
            return null;
        }

        try
        {
            var e = new NoteInRangeColorEvent
            {
                Time = long.Parse(chunks[1]),
                Preset = (ColorPreset)int.Parse(chunks[2]),
                CustomColor = ColorToHexConverter.ParseHexString(chunks[3],
                                                                 AlphaComponentPosition.Trailing) ??
                              Colors.White
            };
            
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