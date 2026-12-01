using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Media;
using AvaloniaDialogs.Views;
using UNBUGGABLE.ConfigParser;
using UNBUGGABLE.Views;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

public partial class GameplayMotionEventDialog : UnanimatedEventBaseDialog
{
    public bool NewScreenShake => ScreenShakeToggle.IsChecked ?? false;
    public bool NewRotation => RotationToggle.IsChecked ?? false;
    public bool NewZoom => ZoomToggle.IsChecked ?? false;
    
    public GameplayMotionEventDialog(bool screenShake, bool rotation, bool zoom)
    {
        InitializeComponent();
        ScreenShakeToggle.IsChecked = screenShake;
        RotationToggle.IsChecked = rotation;
        ZoomToggle.IsChecked = zoom;
    }
}

public class GameplayMotionEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.GAMEPLAY_MOTION;
    
    // these start null to avoid issues when parsing events from file
    public bool? ScreenShake { get; set; }
    public bool? Rotation { get; set; }
    public bool? Zoom { get; set; }
    
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new GameplayMotionEventDialog(ScreenShake ?? false, Rotation ?? false,
                                                       Zoom ?? false);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewScreenShake != ScreenShake || editDialog.NewRotation != Rotation ||
             editDialog.NewZoom != Zoom))
        {
            return new GameplayMotionEvent
            {
                Time = Time,
                ScreenShake = editDialog.NewScreenShake,
                Rotation = editDialog.NewRotation,
                Zoom = editDialog.NewZoom
            };
        }

        return null;
    }

    public override string ToEventString()
    {
        var screenShake = $"{ScreenShake ?? false}";
        var screenRot = $"{Rotation ?? false}";
        var screenZoom = $"{Zoom ?? false}";
        
        return $"Gameplay,{Time + Chart.Metadata.ChartOffset},ScreenShake:{screenShake}\r\n" +
               $"Gameplay,{Time + Chart.Metadata.ChartOffset},ScreenRot:{screenRot}\r\n" +
               $"Gameplay,{Time + Chart.Metadata.ChartOffset},ScreenZoom:{screenZoom}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "gpm",
            $"{Time - startTime}",
            (ScreenShake ?? false ? "1" : "0") + (Rotation ?? false ? "1" : "0") +
            (Zoom ?? false ? "1" : "0")
        ];
        return string.Join(',', chunks);
    }

    public override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["Gameplay", _, _])
        {
            return null;
        }

        var newEvent = new GameplayMotionEvent
        {
            Time = startTime
        };
        
        var eventParams = chunks[2].Split(':');
        if (eventParams.Length != 2)
        {
            return null;
        }

        if (bool.TryParse(eventParams[1], out var setting))
        {
            switch (eventParams[0])
            {
                case "ScreenShake":
                    newEvent.ScreenShake = setting;
                    break;
                case "ScreenRot":
                    newEvent.Rotation = setting;
                    break;
                case "ScreenZoom":
                    newEvent.Zoom = setting;
                    break;
                default:
                    return null;
            }
        }
        
        return newEvent;
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 3)
        {
            return null;
        }

        try
        {
            var e = new GameplayMotionEvent
            {
                Time = long.Parse(chunks[1]),
                ScreenShake = chunks[2][0] == '1',
                Rotation = chunks[2][1] == '1',
                Zoom = chunks[2][2] == '1'
            };
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}