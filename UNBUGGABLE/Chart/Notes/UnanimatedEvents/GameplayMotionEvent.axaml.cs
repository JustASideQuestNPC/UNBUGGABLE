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
    public double NewScreenShake => (double)(ScreenShakeInput.Value ?? 1);
    public double NewRotation => (double)(RotationInput.Value ?? 1);
    public double NewZoom => (double)(ZoomInput.Value ?? 1);
    
    public GameplayMotionEventDialog(double screenShake, double rotation, double zoom)
    {
        InitializeComponent();
        ScreenShakeInput.Value = (decimal)screenShake;
        RotationInput.Value = (decimal)rotation;
        ZoomInput.Value = (decimal)zoom;
    }
}

public class GameplayMotionEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.GAMEPLAY_MOTION;
    
    // these start null to avoid issues when parsing events from file
    public double? ScreenShake { get; set; }
    public double? Rotation { get; set; }
    public double? Zoom { get; set; }
    
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new GameplayMotionEventDialog(ScreenShake ?? 1, Rotation ?? 1, Zoom ?? 1);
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
        List<string> lines = [];

        if (ScreenShake is >= 0)
        {
            if (ScreenShake == 0)
            {
                lines.Add($"Gameplay,{Time + Chart.Metadata.ChartOffset},ScreenShake:False");
            }
            else
            {
                lines.Add($"Gameplay,{Time + Chart.Metadata.ChartOffset},ScreenShake:True");
                lines.Add($"Gameplay,{Time + Chart.Metadata.ChartOffset}," +
                          $"ScreenShakeIntensity:{ScreenShake}");
            }
        }
        
        if (Rotation is >= 0)
        {
            if (Rotation == 0)
            {
                lines.Add($"Gameplay,{Time + Chart.Metadata.ChartOffset},ScreenRot:False");
            }
            else
            {
                lines.Add($"Gameplay,{Time + Chart.Metadata.ChartOffset},ScreenRot:True");
                lines.Add($"Gameplay,{Time + Chart.Metadata.ChartOffset}," +
                          $"ScreenRotIntensity:{Rotation}");
            }
        }
        
        if (Zoom is >= 0)
        {
            if (Zoom == 0)
            {
                lines.Add($"Gameplay,{Time + Chart.Metadata.ChartOffset},ScreenZoom:False");
            }
            else
            {
                lines.Add($"Gameplay,{Time + Chart.Metadata.ChartOffset},ScreenZoom:True");
                lines.Add($"Gameplay,{Time + Chart.Metadata.ChartOffset}," +
                          $"ScreenZoomIntensity:{Zoom}");
            }
        }
        
        
        
        return string.Join("\r\n", lines);
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        return $"gpm,{Time - startTime},{ScreenShake},{Rotation},{Zoom}";
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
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

        if (!eventParams[0].StartsWith("ScreenShake") && !eventParams[0].StartsWith("ScreenRot") &&
            !eventParams[0].StartsWith("ScreenZoom"))
        {
            return null;
        }

        double setting;
        if (eventParams[0].EndsWith("Intensity"))
        {
            if (!double.TryParse(eventParams[1], out setting))
            {
                return null;
            }
        }
        else if (bool.TryParse(eventParams[1], out var toggle))
        {
            setting = toggle ? 1 : 0;
        }
        else
        {
            return null;
        }

        if (eventParams[0].StartsWith("ScreenShake"))
        {
            newEvent.ScreenShake = setting;
        }
        else if (eventParams[0].StartsWith("ScreenRot"))
        {
            newEvent.Rotation = setting;
        }
        else if (eventParams[0].StartsWith("ScreenZoom"))
        {
            newEvent.Zoom = setting;
        }
        
        return newEvent;
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 5)
        {
            return null;
        }

        try
        {
            var e = new GameplayMotionEvent
            {
                Time = long.Parse(chunks[1]),
                ScreenShake = double.Parse(chunks[2]),
                Rotation = double.Parse(chunks[3]),
                Zoom = double.Parse(chunks[4])
            };
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    protected override bool MergeWith(UnanimatedEventBase other_)
    {
        var other = (GameplayMotionEvent)other_;
        if (other.ScreenShake != null)
        {
            ScreenShake = other.ScreenShake;
        }

        if (other.Rotation != null)
        {
            Rotation = other.Rotation;
        }

        if (other.Zoom != null)
        {
            Zoom = other.Zoom;
        }
        
        return true;
    }
}