using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Media;
using AvaloniaDialogs.Views;
using UNBUGGABLE.ConfigParser;
using UNBUGGABLE.Views;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

public partial class UnanimatedEventBaseDialog : BaseDialog<bool>
{
    public UnanimatedEventBaseDialog()
    {
        InitializeComponent();
    }
    
    public async Task<Optional<bool>> ShowAsync()
    {
        ++App.NumDialogsOpen;
        var result = await base.ShowAsync();
        --App.NumDialogsOpen;
        return result;
    }
    
    protected void ConfirmButtonClick(object? sender, RoutedEventArgs e)
    {
        Close(true);
    }
    
    protected void CancelButtonClick(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }
}

public abstract class UnanimatedEventBase
{
    public long Time { get; set; }
    public long EndTime { get; set; }
    
    public abstract EventType EventType { get; }
    
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    public static bool ParseEventStrings(string[] lines, ref int i, ref List<string> errors)
    {
        var hadError = false;
        List<UnanimatedEventBase> events = [];
        for (; i < lines.Length; ++i)
        {
            var str = lines[i].Trim();
            if (string.IsNullOrEmpty(str))
            {
                break;
            }
            
            var chunks = str.Split(',').Select(s => s.Trim()).ToArray();
            if (chunks.Length < 2 || !long.TryParse(chunks[1], out var startTime))
            {
                errors.Add($"Error parsing event \"{str}\" at line {i + 1}");
                hadError = true;
                continue;
            }
            
            UnanimatedEventBase eventNote = null;
            foreach (var eventType in Enum.GetValues<EventType>())
            {
                // create a dummy note and use it to generate the actual note (this is why
                // FromEventStringChunks() isn't static)
                if (Activator.CreateInstance(eventType.EventClass()) is
                    UnanimatedEventBase eventSpawner)
                {
                    var e = eventSpawner.FromEventStringChunks(chunks, startTime);
                    if (e != null)
                    {
                        eventNote = e;
                        break;
                    }
                }
            }
            
            if (eventNote == null)
            {
                errors.Add($"Error parsing event \"{str}\" at line {i + 1}");
                hadError = true;
            }
            else
            {
                events.Add(eventNote);
            }
        }

        if (hadError)
        {
            return false;
        }
        
        // some unbuggable events have to become multiple unanimated events, so step through every
        // loaded event and merge stacked ones
        if (events.Count > 1)
        {
            var loopBreakout = 100;

            bool eventsUpdated;
            do
            {
                List<UnanimatedEventBase> mergedEvents = [];
                eventsUpdated = false;
                var j = 0;
                for (; j < events.Count - 1; ++j)
                {
                    var current = events[j];
                    var next = events[j + 1];

                    if (current.EventType == next.EventType && current.Time == next.Time &&
                        current.EndTime == next.EndTime)
                    {
                        switch (current.EventType)
                        {
                            case EventType.UI_SHOW_HIDE:
                                var currentShowHide = (UiShowHideEvent)current;
                                var nextShowHide = (UiShowHideEvent)next;
                                foreach (var (k, v) in nextShowHide.ShowHideStates)
                                {
                                    if (currentShowHide.ShowHideStates[k] == ShowHideState.NONE)
                                    {
                                        currentShowHide.ShowHideStates[k] = v;
                                    }
                                }

                                ++j;
                                eventsUpdated = true;
                                break;
                            case EventType.UI_SLIDE:
                                var currentSlide = (UiSlideEvent)current;
                                var nextSlide = (UiSlideEvent)next;
                                foreach (var (k, v) in nextSlide.SlideStates)
                                {
                                    if (currentSlide.SlideStates[k] == SlideState.NONE)
                                    {
                                        currentSlide.SlideStates[k] = v;
                                    }
                                }

                                ++j;
                                eventsUpdated = true;
                                break;
                            case EventType.GAMEPLAY_MOTION:
                                var currentGameplayMotion = (GameplayMotionEvent)current;
                                var nextGameplayMotion = (GameplayMotionEvent)next;

                                if (nextGameplayMotion.ScreenShake != null)
                                {
                                    currentGameplayMotion.ScreenShake =
                                        nextGameplayMotion.ScreenShake;
                                }

                                if (nextGameplayMotion.Rotation != null)
                                {
                                    currentGameplayMotion.Rotation =
                                        nextGameplayMotion.Rotation;
                                }

                                if (nextGameplayMotion.Zoom != null)
                                {
                                    currentGameplayMotion.Zoom =
                                        nextGameplayMotion.Zoom;
                                }

                                ++j;
                                eventsUpdated = true;
                                break;
                        }
                    }

                    mergedEvents.Add(current);
                }

                if (j == events.Count - 1)
                {
                    mergedEvents.Add(events[^1]);
                }

                events = mergedEvents;
            }
            while (eventsUpdated && loopBreakout-- > 0);
        }
        Logger.Debug($"Merged into {events.Count} event(s)");

        // step through again to construct event groups
        if (events.Count > 1)
        {
            List<UnanimatedEventGroup> groupedEvents = [];
            var j = 0;
            for (; j < events.Count - 1; ++j)
            {
                if (events[j].Time == events[j + 1].Time)
                {
                    List<UnanimatedEventBase> group = [];
                    while (j < events.Count - 1 && events[j].Time == events[j + 1].Time)
                    {
                        group.Add(events[j++]);
                    }
                    group.Add(events[j]);
                    
                    groupedEvents.Add(new UnanimatedEventGroup
                    {
                        Time = events[j - 1].Time,
                        Events = group
                    });
                }
                else
                {
                    groupedEvents.Add(new UnanimatedEventGroup
                    {
                        Time = events[j].Time,
                        Events = [events[j]]
                    });
                }
            }

            if (j == events.Count - 1)
            {
                groupedEvents.Add(new UnanimatedEventGroup
                {
                    Time = events[^1].Time,
                    Events = [events[^1]]
                });
            }
            
            foreach (var e in groupedEvents)
            {
                Chart.AddNote(e);
            }
        }
        
        return true;
    }

    public abstract Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false);

    public abstract string ToEventString();
    
    public abstract string ToCopyPasteString(long startTime);

    public abstract UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime);
    
    public abstract UnanimatedEventBase? FromCopyPasteChunks(string[] chunks);
    
}