using System;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Media;
using AvaloniaDialogs.Views;
using NAudio.Midi;
using UNBUGGABLE.ConfigParser;
using UNBUGGABLE.Views;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

internal class EventTypeAttribute : Attribute
{
    public string Name { get; }
    public string CopyPasteName { get; }
    public Type? EventClass { get; }
    
    internal EventTypeAttribute(string name, string copyPasteName, Type? eventClass)
    {
        Name = name;
        CopyPasteName = copyPasteName;
        EventClass = eventClass;
    }
}

public static class EventTypes
{
    public static string Name(this EventType t)
    {
        return GetAttr(t)?.Name ?? Enum.GetName(t) ?? "";
    }

    public static string CopyPasteName(this EventType t)
    {
        return GetAttr(t)?.CopyPasteName ?? Enum.GetName(t) ?? "";
    }

    public static Type? EventClass(this EventType t)
    {
        return GetAttr(t)?.EventClass ?? null;
    }
    
    private static EventTypeAttribute? GetAttr(EventType t)
    {
        var a = Attribute.GetCustomAttribute(ForValue(t),
                                             typeof(EventTypeAttribute));
        return (EventTypeAttribute?)a;
    }

    private static FieldInfo? ForValue(EventType t)
    {
        return typeof(EventType).GetField(Enum.GetName(typeof(EventType), t));
    }
}

/// <summary>
/// All available trigger types. Camera triggers with both offset and target modes are merged into
/// a single enum value.
/// </summary>
public enum EventType
{
    [EventType("Reset Camera", "cra", typeof(CameraResetAllEvent))] CAMERA_RESET_ALL,
    [EventType("Move Camera to Preset Position", "cpp",
               typeof(CameraPresetPositionEvent))] CAMERA_PRESET_POSITION,
    [EventType("Move Camera Horizontally", "chz",
               typeof(CameraHorizontalEvent))] CAMERA_HORIZONTAL,
    [EventType("3D Camera Movement", "ccp",
               typeof(CameraCustomPositionEvent))] CAMERA_CUSTOM_POSITION,
    [EventType("3D Camera Rotation", "ccr", typeof(CameraCustomRotateEvent))] CAMERA_CUSTOM_ROTATE,
    [EventType("Zoom Camera In/Out", "czm", typeof(CameraZoomEvent))] CAMERA_ZOOM,
    [EventType("Basic Camera Rotation", "crt", typeof(CameraRotateEvent))] CAMERA_ROTATE,
    [EventType("Change Camera FOV", "cfv", typeof(CameraFovEvent))] CAMERA_FOV,
    [EventType("Change Camera Easing Mode", "cem", typeof(CameraEaseModeEvent))] CAMERA_EASE_MODE,
    [EventType("Change Camera Easing Duration", "ced",
               typeof(CameraEaseDurationEvent))] CAMERA_EASE_TIME,
    [EventType("Reset UI", "ura", typeof(UiResetAllEvent))] UI_RESET_ALL,
    [EventType("Lock/Unlock UI Position", "uil", typeof(UiLockEvent))] UI_LOCK,
    [EventType("Show/Hide UI Elements", "ush", typeof(UiShowHideEvent))] UI_SHOW_HIDE,
    [EventType("Slide UI Elements In/Out", "usl", typeof(UiSlideEvent))] UI_SLIDE,
    [EventType("Pulse UI", "pui", typeof(UiPulseEvent))] UI_PULSE,
    [EventType("Move/Rotate UI", "uio", typeof (UiOffsetEvent))] UI_OFFSET,
    [EventType("Reset Gameplay", "gra", typeof(GameplayResetAllEvent))] GAMEPLAY_RESET_ALL,
    [EventType("Set Gameplay Motion", "gpm",
               typeof(GameplayMotionEvent))] GAMEPLAY_MOTION,
    [EventType("Configure Enemy Debris", "ndb", typeof(NoteDebrisEvent))] NOTE_DEBRIS,
    [EventType("Note Color", "ncl", typeof(NoteColorEvent))] NOTE_COLOR,
    [EventType("Note in Range Color", "nrc", typeof(NoteInRangeColorEvent))] NOTE_IN_RANGE_COLOR,
    [EventType("Reset Visuals", "vra", typeof(VisualsResetAllEvent))] VISUALS_RESET_ALL,
    [EventType("Time and Weather", "vtw", typeof(WeatherEvent))] WEATHER,
    [EventType("Cloud Rotation", "clr", typeof(CloudRotationEvent))] CLOUD_ROTATION,
    [EventType("BG Dimming", "bgd", typeof(BgDimmingEvent))] BG_DIMMING,
    [EventType("Change Stage", "cst", typeof(ChangeStageEvent))] STAGE_CHANGE,
    [EventType("Reset Character", "hra", typeof(CharacterResetAllEvent))] CHARACTER_RESET_ALL,
    [EventType("Change Primary/Assist Character", "cch",
               typeof(ChangeCharacterEvent))] CHARACTER_CHANGE,
    [EventType("Show/Hide Assist Character", "csh",
               typeof(ShowHideAssistCharacterEvent))] CHARACTER_SHOW_HIDE_ASSIST,
    [EventType("Set Primary Character Opacity", "cso",
               typeof(PrimaryCharacterOpacityEvent))] PRIMARY_CHARACTER_OPACITY,
    [EventType("BG Character Opacity", "bco",
               typeof(BgCharacterOpacityEvent))] BG_CHARACTER_OPACITY,
    [EventType("Show/Hide BG Video", "bsh", typeof(BgVideoShowHideEvent))] BG_VIDEO_SHOW_HIDE,
    [EventType("BG Video Aspect Ratio", "bar",
               typeof(BgVideoAspectRatioEvent))] BG_VIDEO_ASPECT_RATIO,
    [EventType("Lock Background Video", "lbv", typeof(BgVideoLockEvent))] BG_VIDEO_LOCK,
    [EventType("Custom Countdown", "ccd", typeof(CountdownEvent))] COUNTDOWN,
    [EventType("Rotate Countdown", "cdr", typeof(CountdownRotateEvent))] COUNTDOWN_ROTATE,
    [EventType("Countdown Font", "cdf", typeof(CountdownFontEvent))] COUNTDOWN_FONT,
    [EventType("What is wrong with you?", "gcf", typeof(CrashGameEvent))] CRASH_GAME
}

public class EventTypeSelectorBoxItem(EventType eventType)
{
    public readonly EventType EventType = eventType;
    public string Name => EventType.Name();
}

public partial class ChooseEventTypeDialog : BaseDialog<EventType?>
{
    private readonly ObservableCollection<EventTypeSelectorBoxItem> _eventTypeSelectors = [];

    public ChooseEventTypeDialog()
    {
        InitializeComponent();

        foreach (var eventType in Enum.GetValues<EventType>())
        {
            if (eventType is EventType.BG_VIDEO_SHOW_HIDE or EventType.BG_VIDEO_ASPECT_RATIO &&
                !Chart.Metadata.UnanimatedConfig.ShowBackgroundVideo)
            {
                continue;
            }

            if (eventType is EventType.CRASH_GAME && !Config.Settings.SecretUnanimatedEvents)
            {
                continue;
            }
            
            _eventTypeSelectors.Add(new EventTypeSelectorBoxItem(eventType));
        }
        
        EventTypeSelectorBox.ItemsSource = _eventTypeSelectors;
    }
    
    public async Task<Optional<EventType?>> ShowAsync()
    {
        ++App.NumDialogsOpen;
        var result = await base.ShowAsync();
        --App.NumDialogsOpen;
        return result;
    }
    
    private void ConfirmButtonClick(object? sender, RoutedEventArgs e)
    {
        Close(((EventTypeSelectorBoxItem?)
                  EventTypeSelectorBox.SelectionBoxItem)?.EventType);
    }
    
    private void CancelButtonClick(object? sender, RoutedEventArgs e)
    {
        Close(null);
    }
}