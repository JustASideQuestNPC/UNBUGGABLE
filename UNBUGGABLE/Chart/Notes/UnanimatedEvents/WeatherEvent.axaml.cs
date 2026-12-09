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

internal class WeatherAttribute : Attribute
{
    public string Name { get; }
    public string InternalName { get; }
    
    internal WeatherAttribute(string name, string internalName)
    {
        InternalName = internalName;
        Name = name;
    }
}

public static class Weathers
{
    public static string Name(this Weather p)
    {
        return GetAttr(p)?.Name ?? Enum.GetName(p) ?? "";
    }
    
    public static string InternalName(this Weather p)
    {
        return GetAttr(p)?.InternalName ?? Enum.GetName(p) ?? "";
    }   
    
    private static WeatherAttribute? GetAttr(Weather p)
    {
        var a = Attribute.GetCustomAttribute(ForValue(p),
                                             typeof(WeatherAttribute));
        return (WeatherAttribute?)a;
    }

    private static FieldInfo? ForValue(Weather p)
    {
        return typeof(Weather).GetField(Enum.GetName(typeof(Weather), p));
    }
}

public enum Weather
{
    [Weather("Morning Clear", "Morning_Clear")] MORNING_CLEAR,
    [Weather("Morning Foggy", "Morning_Foggy")] MORNING_FOGGY,
    [Weather("Midday Clear", "Midday_Clear")] MIDDAY_CLEAR,
    [Weather("Afternoon Clear", "Afternoon_Clear")] AFTERNOON_CLEAR,
    [Weather("Sunset Clear", "Sunset_Clear")] SUNSET_CLEAR,
    [Weather("Evening Clear", "Evening_Clear")] EVENING_CLEAR,
    [Weather("Evening Foggy", "Evening_Foggy")] EVENING_FOGGY,
    [Weather("Reset", "Reset")] RESET
}

public class WeatherSelectorBoxItem(Weather position)
{
    public readonly Weather Position = position;
    public string Name => Position.Name();
}

public partial class WeatherEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    public Weather NewWeather { get; private set; }
    private readonly ObservableCollection<WeatherSelectorBoxItem> _WeatherSelectors = [];
    
    private readonly long _startTime;
    
    public WeatherEventDialog(long startTime, long endTime, Weather weather)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        NewWeather = weather;

        foreach (var p in Enum.GetValues<Weather>())
        {
            _WeatherSelectors.Add(new WeatherSelectorBoxItem(p));
        }

        WeatherSelectorBox.ItemsSource = _WeatherSelectors;
        WeatherSelectorBox.SelectedIndex = (int)weather;
        
        EndTimeBox.Text = endTime.ToString();
    }
    
    private void WeatherSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e == null || e.AddedItems.Count == 0)
        {
            return;
        }

        NewWeather = ((WeatherSelectorBoxItem)WeatherSelectorBox.SelectionBoxItem).Position;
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

public class WeatherEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.WEATHER;
    public Weather Weather { get; set; } = Weather.RESET;
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new WeatherEventDialog(Time, EndTime, Weather);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewWeather != Weather || editDialog.NewEndTime != EndTime || isNew))
        {
            return new WeatherEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime,
                Weather = editDialog.NewWeather
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        // i think EndTime will always be >= Time, but specifically TimeAndWeather has a bug and
        // only works if you explicitly set an end time
        var eventString = EndTime > Time ?
            $"Visuals,{Time + Chart.Metadata.ChartOffset},{EndTime + Chart.Metadata.ChartOffset}," :
            $"Visuals,{Time + Chart.Metadata.ChartOffset},";
        eventString += $"TimeAndWeather:{Weather.InternalName()}";
        return eventString;
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "vtw",
            $"{Time - startTime}",
            $"{(int)Weather}"
        ];
        if (EndTime > Time)
        {
            chunks.Add($"{EndTime - startTime}");
        }
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if ((chunks.Length != 3 && chunks.Length != 4) || chunks[0] != "Visuals")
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
        
        if (eventParams[0] == "TimeAndWeather")
        {
            if (eventParams.Length != 2)
            {
                return null;
            }
            
            Weather? weather = null;
            foreach (var w in Enum.GetValues<Weather>())
            {
                if (w.InternalName() == eventParams[1])
                {
                    weather = w;
                }
            }

            if (weather == null)
            {
                return null;
            }

            return new WeatherEvent
            {
                Time = startTime,
                EndTime = endTime,
                Weather = weather.Value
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
            var e = new WeatherEvent
            {
                Time = long.Parse(chunks[1]),
                Weather = (Weather)int.Parse(chunks[2])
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