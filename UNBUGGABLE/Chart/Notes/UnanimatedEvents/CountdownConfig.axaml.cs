using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

internal class CountdownModeAttribute : Attribute
{
    public string DisplayName { get; }
    
    internal CountdownModeAttribute(string displayName)
    {
        DisplayName = displayName;
    }
}

public static class CountdownModes
{
    public static string DisplayName(this CountdownMode s)
    {
        return GetAttr(s)?.DisplayName ?? Enum.GetName(s) ?? "";
    }
    
    private static CountdownModeAttribute? GetAttr(CountdownMode s)
    {
        var a = Attribute.GetCustomAttribute(ForValue(s),
                                             typeof(CountdownModeAttribute));
        return (CountdownModeAttribute?)a;
    }

    private static FieldInfo? ForValue(CountdownMode s)
    {
        return typeof(CountdownMode).GetField(Enum.GetName(typeof(CountdownMode), s));
    }
}

public enum CountdownMode
{
    [CountdownMode("Base Game")] STANDARD,
    [CountdownMode("Disabled")] NONE,
    [CountdownMode("Custom")] CUSTOM
}

public class CountdownModeSelectorBoxItem(CountdownMode mode)
{
    public readonly CountdownMode Mode = mode;
    public string Name => mode.DisplayName();
}

public partial class CountdownConfigDialog : UnanimatedEventBaseDialog
{
    public CountdownMode NewMode { get; private set; }
    public double NewBpm => (double)(BpmBox.Value ?? 0);
    public long NewEndTime { get; private set; }
    public long NewLeadInTime { get; private set; }
    public List<int> BeatNumbers;

    private readonly long _startTime;
    private readonly ObservableCollection<CountdownModeSelectorBoxItem> _modeSelectors = [];
    
    public CountdownConfigDialog(long startTime, long endTime, long leadInTime, double bpm,
        CountdownMode currentMode, List<int> beatNumbers)
    {
        InitializeComponent();
        
        _startTime = startTime;
        NewEndTime = endTime;
        NewLeadInTime = leadInTime;
        BpmBox.Value = (decimal)bpm;
        
        BeatNumbers = beatNumbers;
        BeatNumbersBox.Text = string.Join(",", beatNumbers);

        foreach (var mode in Enum.GetValues<CountdownMode>())
        {
            _modeSelectors.Add(new CountdownModeSelectorBoxItem(mode));
        }
        
        ModeSelectorBox.ItemsSource = _modeSelectors;
        ModeSelectorBox.SelectedIndex = (int)currentMode;
        
        BeatNumbersContainer.IsVisible = NewMode == CountdownMode.CUSTOM;
        BeatNumbersContainer.IsEnabled = NewMode == CountdownMode.CUSTOM;
    }

    private void ModeSelectionChanged(object? sender, SelectionChangedEventArgs? e)
    {
        if (e == null || e.AddedItems.Count == 0)
        {
            return;
        }

        NewMode = ((CountdownModeSelectorBoxItem)ModeSelectorBox.SelectionBoxItem).Mode;
        BeatNumbersContainer.IsVisible = NewMode == CountdownMode.CUSTOM;
        BeatNumbersContainer.IsEnabled = NewMode == CountdownMode.CUSTOM;
    }
    
    private void BeatNumberBoxLostFocus(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(BeatNumbersBox.Text))
        {
            BeatNumbersBox.Text = string.Join(",", BeatNumbers);
            return;
        }
        
        var beatNumbers = BeatNumbersBox.Text.Split(',');
        if (beatNumbers.Any(s => !int.TryParse(s, out _)))
        {
            BeatNumbersBox.Text = string.Join(",", BeatNumbers);
            return;
        }

        BeatNumbers = beatNumbers.Select(int.Parse).ToList();
    }
    
    private void LeadInTimeBoxLostFocus(object? sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(LeadInTimeBox.Text) &&
            long.TryParse(LeadInTimeBox.Text, out var leadInTime) && leadInTime > 0)
        {
            NewLeadInTime = leadInTime;
        }
        else
        {
            LeadInTimeBox.Text = NewLeadInTime.ToString();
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
}

public class CountdownConfigEvent : UnanimatedEventBase
{
    public CountdownMode CountdownMode { get; set; } = CountdownMode.STANDARD;
    
    // configs for custom countdown
    public long EndTime { get; private set; } = 0;
    public long LeadInTime { get; private set; } = 750;
    public double Bpm { get; private set; } = 0;
    public List<int> BeatNumbers = [1, 0, 2, 0, 1, 2, 3, 4];

    // event type doesn't matter because countdown config is only used as part of chart metadata
    public override EventType EventType => EventType.STAGE_CHANGE;

    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CountdownConfigDialog(Time, EndTime, LeadInTime, Bpm, CountdownMode,
                                                   BeatNumbers);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEndTime != EndTime || editDialog.NewLeadInTime != LeadInTime ||
             editDialog.NewBpm != Bpm || editDialog.NewMode != CountdownMode ||
             !editDialog.BeatNumbers.SequenceEqual(BeatNumbers) || isNew))
        {
            return new CountdownConfigEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime,
                LeadInTime = editDialog.NewLeadInTime,
                Bpm = editDialog.NewBpm,
                CountdownMode = editDialog.NewMode,
                BeatNumbers = editDialog.BeatNumbers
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
        return "";
    }

    public override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        return null;
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        return null;
    }
}