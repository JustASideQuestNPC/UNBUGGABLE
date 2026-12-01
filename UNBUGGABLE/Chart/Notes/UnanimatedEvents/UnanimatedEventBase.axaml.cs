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
        // predefine some shared variables to keep c# happy
        bool setting;
        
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
            
            var eventParams = chunks.Length > 2 ? chunks[^1].Split(':') : [];
            UnanimatedEventBase? eventNote = null;
            
            switch (chunks[0])
            {
                case "Camera":
                    eventNote = ParseCameraEventString(chunks, startTime);
                    break;
                case "Visuals":
                    eventNote = ParseVisualEventString(chunks, startTime);
                    break;
                case "Character":
                    if (chunks.Length != 3 || eventParams is not ["SetCharacter", _, _])
                    {
                        break;
                    }

                    Character? primaryCharacter = null;
                    Character? assistCharacter = null;
                    foreach (var c in Enum.GetValues<Character>())
                    {
                        if (c.Name() == eventParams[1])
                        {
                            primaryCharacter = c;
                        }

                        if (c.Name() == eventParams[2])
                        {
                            assistCharacter = c;
                        }
                    }

                    if (primaryCharacter == null || assistCharacter == null)
                    {
                        break;
                    }

                    eventNote = new ChangeCharacterEvent
                    {
                        Time = startTime,
                        PrimaryCharacter = primaryCharacter.Value,
                        AssistCharacter = assistCharacter.Value
                    };
                    break;
                case "StageScene":
                    if (chunks.Length != 3)
                    {
                        break;
                    }

                    Stage? stage = null;
                    foreach (var s in Enum.GetValues<Stage>())
                    {
                        if (s.InternalName() == chunks[2])
                        {
                            stage = s;
                            break;
                        }
                    }

                    if (stage == null)
                    {
                        break;
                    }

                    eventNote = new ChangeStageEvent
                    {
                        Time = startTime,
                        Stage = stage.Value
                    };
                    break;
                case "Gameplay":
                    var gameplayMotionEvent = new GameplayMotionEvent
                    {
                        Time = startTime
                    };
                    
                    eventParams = chunks.Length > 2 ? chunks[^1].Split(':') : [];
                    if (bool.TryParse(eventParams[1], out setting))
                    {
                        var invalidKey = false;
                        switch (eventParams[0])
                        {
                            case "ScreenShake":
                                gameplayMotionEvent.ScreenShake = setting;
                                break;
                            case "ScreenRot":
                                gameplayMotionEvent.Rotation = setting;
                                break;
                            case "ScreenZoom":
                                gameplayMotionEvent.Zoom = setting;
                                break;
                            default:
                                invalidKey = true;
                                break;
                        }

                        if (invalidKey)
                        {
                            break;
                        }
                                
                        eventNote = gameplayMotionEvent;
                    }

                    break;
                case "UI":
                    long endTime;
                    if (long.TryParse(chunks[2], out var time))
                    {
                        endTime = time;
                    }
                    else
                    {
                        endTime = startTime;
                    }
                    
                    if (eventParams.Length != 2)
                    {
                        break;
                    }
                    var affectedElements = eventParams[1].Split('|');

                    if (eventParams[0] is "Show" or "Hide")
                    {
                        if (affectedElements.Any(e => !UiShowHideEvent.UiElementNames.Contains(e)))
                        {
                            break;
                        }

                        Dictionary<string, ShowHideState> showHideStates = new();
                        foreach (var e in UiShowHideEvent.UiElementNames)
                        {
                            if (affectedElements.Contains(e))
                            {
                                showHideStates[e] = eventParams[0] == "Show" ? ShowHideState.SHOW :
                                    ShowHideState.HIDE;
                            }
                            else
                            {
                                showHideStates[e] = ShowHideState.NONE;
                            }
                        }

                        eventNote = new UiShowHideEvent
                        {
                            Time = startTime,
                            EndTime = endTime,
                            ShowHideStates = showHideStates
                        };
                    }
                    else if (eventParams[0] is "SlideIn" or "SlideOut")
                    {
                        if (affectedElements.Any(e => !UiSlideEvent.UiElementNames.Contains(e)))
                        {
                            break;
                        }

                        Dictionary<string, SlideState> slideStates = new();
                        foreach (var e in UiSlideEvent.UiElementNames)
                        {
                            if (affectedElements.Contains(e))
                            {
                                slideStates[e] = eventParams[0] == "SlideIn" ? SlideState.IN :
                                    SlideState.OUT;
                            }
                            else
                            {
                                slideStates[e] = SlideState.NONE;
                            }
                        }

                        eventNote = new UiSlideEvent
                        {
                            Time = startTime,
                            EndTime = endTime,
                            SlideStates = slideStates
                        };
                    }
                    else if (eventParams[0] == "ForceLockedUI")
                    {
                        if (bool.TryParse(eventParams[1], out setting))
                        {
                            eventNote = new UiLockEvent
                            {
                                Time = startTime,
                                LockUi = setting
                            };
                        }
                    }
                    break;
                case "BackgroundVideo":
                    if (eventParams[0] == "Show")
                    {
                        eventNote = new BgVideoShowHideEvent
                        {
                            Time = startTime,
                            ShowVideo = true
                        };
                    }
                    else if (eventParams[0] == "Hide")
                    {
                        eventNote = new BgVideoShowHideEvent
                        {
                            Time = startTime,
                            ShowVideo = false
                        };
                    }
                    else if (eventParams[0] == "AspectRatioMode")
                    {
                        AspectRatio? ratio = null;
                        foreach (var r in Enum.GetValues<AspectRatio>())
                        {
                            if (r.InternalName() == eventParams[1])
                            {
                                ratio = r;
                                break;
                            }
                        }
                        
                        if (ratio == null)
                        {
                            break;
                        }
                        
                        eventNote = new BgVideoAspectRatioEvent
                        {
                            Time = startTime,
                            AspectRatio = ratio.Value
                        };
                    }
                    break;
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

        // prevents issues where the next section gets skipped
        // if (events.Count > 0)
        // {
        //     --i;
        // }
        
        return true;
    }

    private static UnanimatedEventBase? ParseVisualEventString(string[] chunks, long startTime)
    {
        long endTime;
        if (long.TryParse(chunks[2], out var time))
        {
            endTime = time;
        }
        else
        {
            endTime = startTime;
        }
        
        var i = endTime == startTime ? 1 : 2;
        var eventParams = chunks[i + 1].Split(':');
        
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

    private static UnanimatedEventBase? ParseCameraEventString(string[] chunks, long startTime)
    {
        long endTime;
        if (long.TryParse(chunks[2], out var time))
        {
            endTime = time;
        }
        else
        {
            endTime = startTime;
        }
        
        // find the correct camera note type
        var i = endTime == startTime ? 2 : 3;
        var eventParams = chunks[i].Split(':');
        if (chunks[i].StartsWith("CameraTarget"))
        {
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

        if (eventParams[0] == "HorizontalTarget" || eventParams[0] == "HorizontalOffset" ||
            eventParams[0] == "RotTarget" || eventParams[0] == "RotOffset" ||
            eventParams[0] == "ZoomTarget" || eventParams[0] == "ZoomOffset" ||
            eventParams[0] == "FovTarget" || eventParams[0] == "FovOffset")
        {
            if (eventParams.Length < 2 || !double.TryParse(eventParams[1], out var amount) ||
                eventParams.Length > 3)
            {
                return null;
            }
            
            UnanimatedEventBase eventNote = eventParams[0] switch
            {
                "HorizontalTarget" or "HorizontalOffset" => new CameraHorizontalEvent
                {
                    Time = startTime,
                    EndTime = endTime,
                    Distance = amount,
                    Offset = eventParams[0] == "HorizontalOffset",
                    Reverse = eventParams.Contains("Reverse")
                },
                "RotTarget" or "RotOffset" => new CameraRotateEvent
                {
                    Time = startTime,
                    EndTime = endTime,
                    Angle = amount,
                    Offset = eventParams[0] == "RotOffset",
                    Reverse = eventParams.Contains("Reverse")
                },
                "ZoomTarget" or "ZoomOffset" => new CameraZoomEvent
                {
                    Time = startTime,
                    EndTime = endTime,
                    Zoom = amount,
                    Offset = eventParams[0] == "ZoomOffset",
                    Reverse = eventParams.Contains("Reverse")
                },
                _ => new CameraFovEvent
                {
                    Time = startTime,
                    EndTime = endTime,
                    Fov = amount,
                    Offset = eventParams[0] == "HorizontalOffset",
                    Reverse = eventParams.Contains("Reverse")
                }
            };

            return eventNote;
        }

        if (eventParams[0] == "CustomCameraTarget" || eventParams[0] == "CustomCameraOffset" ||
            eventParams[0] == "CustomRotTarget" || eventParams[0] == "CustomRotOffset")
        {
            // param format: x:y:z[:Reverse,:Instant,:StartPoint:x:y:z]
            if (eventParams.Length < 4 || !double.TryParse(eventParams[1], out var x) ||
                !double.TryParse(eventParams[2], out var y) ||
                !double.TryParse(eventParams[3], out var z))
            {
                return null;
            }
            
            double? startX = null, startY = null, startZ = null;
            if (eventParams.Length > 8 && eventParams.Contains("StartPoint"))
            {
                var si = Array.FindIndex(eventParams, s => s == "StartPoint");
                if (si == -1 || si + 3 >= eventParams.Length)
                {
                    return null;
                }

                if (double.TryParse(eventParams[si + 1], out var _x) &&
                    double.TryParse(eventParams[si + 2], out var _y) &&
                    double.TryParse(eventParams[si + 3], out var _z))
                {
                    startX = _x;
                    startY = _y;
                    startZ = _z;
                }
                else
                {
                    return null;
                }
            }

            UnanimatedEventBase eventNote = eventParams[0] switch
            {
                "CustomCameraTarget" or "CustomCameraOffset" => new CameraCustomPositionEvent
                {
                    Time = startTime,
                    EndTime = endTime,
                    Position = new Vector3D(x, y, z),
                    UseStart = eventParams.Contains("StartPoint"),
                    StartPosition = new Vector3D(startX ?? x, startY ?? y, startZ ?? z),
                    Instant = eventParams.Contains("Instant"),
                    Reverse = eventParams.Contains("Reverse"),
                    Offset = eventParams[0] == "CustomCameraOffset"
                },
                _ => new CameraCustomRotateEvent
                {
                    Time = startTime,
                    EndTime = endTime,
                    AngleVector = new Vector3D(x, y, z),
                    UseStart = eventParams.Contains("StartPoint"),
                    StartAngleVector = new Vector3D(startX ?? x, startY ?? y, startZ ?? z),
                    Instant = eventParams.Contains("Instant"),
                    Reverse = eventParams.Contains("Reverse"),
                    Offset = eventParams[0] == "CustomRotOffset"
                }
            };

            return eventNote;
        }

        if (chunks[i].StartsWith("EaseMode"))
        {
            if (eventParams.Length < 2)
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

        if (chunks[i].StartsWith("EaseTime"))
        {
            if (eventParams.Length < 2 || !long.TryParse(chunks[1], out var duration))
            {
                return null;
            }

            return new CameraEaseDurationEvent
            {
                Time = startTime,
                Duration = duration
            };
        }

        if (chunks[i] == "Reset")
        {
            return new CameraResetAllEvent
            {
                Time = startTime,
                EndTime = endTime
            };
        }

        return null;
    }

    public abstract Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false);

    public abstract string ToEventString();
    
    public abstract string ToCopyPasteString(long startTime);

    public abstract UnanimatedEventBase? FromCopyPasteChunks(string[] chunks);
    
}