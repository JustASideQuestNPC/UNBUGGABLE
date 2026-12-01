using System;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Data;
using Avalonia.Interactivity;
using AvaloniaDialogs.Views;
using NAudio.Midi;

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
               typeof(CameraPresetPositionEvent))]CAMERA_PRESET_POSITION,
    [EventType("Move Camera Horizontally", "chz",
               typeof(CameraHorizontalEvent))] CAMERA_HORIZONTAL,
    [EventType("3D Camera Movement", "ccp",
               typeof(CameraCustomPositionEvent))] CAMERA_CUSTOM_POSITION,
    [EventType("Zoom Camera In/Out", "czm", typeof(CameraZoomEvent))] CAMERA_ZOOM,
    [EventType("Basic Camera Rotation", "crt", typeof(CameraRotateEvent))] CAMERA_ROTATE,
    [EventType("3D Camera Rotation", "ccr", typeof(CameraCustomRotateEvent))] CAMERA_CUSTOM_ROTATE,
    [EventType("Change Camera FOV", "cfv", typeof(CameraFovEvent))] CAMERA_FOV,
    [EventType("Change Camera Easing Mode", "cem", typeof(CameraEaseModeEvent))] CAMERA_EASE_MODE,
    [EventType("Change Camera Easing Duration", "ced",
               typeof(CameraEaseDurationEvent))] CAMERA_EASE_TIME,
    [EventType("Toggle Reduced Motion Settings", "gpm",
               typeof(GameplayMotionEvent))] GAMEPLAY_MOTION,
    [EventType("Change Primary/Assist Character", "cch",
               typeof(ChangeCharacterEvent))] CHARACTER_CHANGE,
    [EventType("Change Stage", "cst", typeof(ChangeStageEvent))] STAGE_CHANGE,
    [EventType("Lock UI Position", "uil", typeof(UiLockEvent))] UI_LOCK,
    [EventType("Show/Hide UI Elements", "ush", typeof(UiShowHideEvent))] UI_SHOW_HIDE,
    [EventType("Slide UI Elements In/Out", "usl", typeof(UiSlideEvent))] UI_SLIDE,
    [EventType("Time and Weather", "vtw", typeof(WeatherEvent))] WEATHER,
    [EventType("Show/Hide Bg Video", "bsh", typeof(BgVideoShowHideEvent))] BG_VIDEO_SHOW_HIDE,
    [EventType("Bg Video Aspect Ratio", "bar",
               typeof(BgVideoAspectRatioEvent))] BG_VIDEO_ASPECT_RATIO,
    [EventType("Show/Hide Assist Character", "csh",
               typeof(ShowHideAssistCharacterEvent))] CHARACTER_SHOW_HIDE_ASSIST,
    [EventType("Set Primary Character Opacity", "cso",
               typeof(PrimaryCharacterOpacityEvent))] PRIMARY_CHARACTER_OPACITY,
    [EventType("Custom Countdown", "ccd", typeof(CountdownEvent))] COUNTDOWN,
    [EventType("Pulse UI", "pui", typeof(UiPulseEvent))] UI_PULSE,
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
            if ((eventType != EventType.BG_VIDEO_SHOW_HIDE &&
                 eventType != EventType.BG_VIDEO_ASPECT_RATIO) ||
                Chart.Metadata.UnanimatedConfig.ShowBackgroundVideo)
            {
                _eventTypeSelectors.Add(new EventTypeSelectorBoxItem(eventType));
            }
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