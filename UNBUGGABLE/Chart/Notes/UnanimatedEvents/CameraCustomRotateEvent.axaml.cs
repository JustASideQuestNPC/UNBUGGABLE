using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

public partial class CameraCustomRotateEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    public bool NewOffset => OffsetToggle.IsChecked ?? false;
    public bool NewUseStart => UseStartToggleButton.IsChecked ?? false;
    public bool NewInstant => InstantToggle.IsChecked ?? false;
    public bool NewReverse => ReverseToggle.IsChecked ?? false;

    public Vector3D NewAngleVector => new((double)(XInput.Value ?? 0), (double)(YInput.Value ?? 0),
                                          (double)(ZInput.Value ?? 0));
    
    public Vector3D NewStartAngleVector => new((double)(StartXInput.Value ?? 0),
                                                (double)(StartYInput.Value ?? 0),
                                                (double)(StartZInput.Value ?? 0));
    
    private long _startTime;

    public CameraCustomRotateEventDialog(long startTime, long endTime, bool offset, bool useStart,
        bool instant, bool reverse, Vector3D angleVector, Vector3D startAngleVector)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        
        EndTimeBox.Text = endTime.ToString();
        OffsetToggle.IsChecked = offset;
        UseStartToggleButton.IsChecked = useStart;
        StartPointContainer.IsVisible = useStart;
        StartPointContainer.IsEnabled = useStart;
        InstantToggle.IsChecked = instant;
        ReverseToggle.IsChecked = reverse;

        XInput.Value = (decimal)angleVector.X;
        YInput.Value = (decimal)angleVector.Y;
        ZInput.Value = (decimal)angleVector.Z;
        StartXInput.Value = (decimal)startAngleVector.X;
        StartYInput.Value = (decimal)startAngleVector.Y;
        StartZInput.Value = (decimal)startAngleVector.Z;
    }

    private void UseStartToggleClicked(object? sender, RoutedEventArgs e)
    {
        StartPointContainer.IsVisible = UseStartToggleButton.IsChecked ?? false;
        StartPointContainer.IsEnabled = UseStartToggleButton.IsChecked ?? false;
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

public class CameraCustomRotateEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.CAMERA_CUSTOM_ROTATE;
    
    public bool Offset { get; set; }
    public Vector3D AngleVector { get; set; }
    public Vector3D StartAngleVector { get; set; }
    public bool UseStart { get; set; }
    public new bool Instant { get; set; }
    public bool Reverse { get; set; }
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CameraCustomRotateEventDialog(Time, EndTime, Offset, UseStart, Instant,
                                                           Reverse, AngleVector, StartAngleVector);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewOffset != Offset || editDialog.NewUseStart != UseStart ||
             editDialog.NewInstant != Instant || editDialog.NewReverse != Reverse ||
             editDialog.NewEndTime != EndTime || !editDialog.NewAngleVector.Equals(AngleVector) ||
             !editDialog.NewStartAngleVector.Equals(StartAngleVector) || isNew))
        {
            return new CameraCustomRotateEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime,
                Offset = editDialog.NewOffset,
                AngleVector = editDialog.NewAngleVector,
                UseStart = editDialog.NewUseStart,
                Instant = editDialog.NewInstant,
                Reverse = editDialog.NewReverse,
                StartAngleVector = editDialog.NewStartAngleVector
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        var eventString = EndTime > Time ?
            $"Camera,{Time + Chart.Metadata.ChartOffset},{EndTime + Chart.Metadata.ChartOffset}," :
            $"Camera,{Time + Chart.Metadata.ChartOffset},";
        eventString += Offset ? "CustomRotOffset:" : "CustomRotTarget:";
        eventString += $"{AngleVector.X}:{AngleVector.Y}:{AngleVector.Z}";
        if (Reverse)
        {
            eventString += ":Reverse";
        }
        if (Instant)
        {
            eventString += ":Instant";
        }
        if (UseStart)
        {
            eventString +=
                $":StartPoint:{StartAngleVector.X}:{StartAngleVector.Y}:{StartAngleVector.Z}";
        }
        return eventString;
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "ccr",
            $"{Time - startTime}",
            $"{EndTime - startTime}",
            Offset ? "1" : "0",
            $"{AngleVector.X}:{AngleVector.Y}:{AngleVector.Z}",
            Instant ? "1" : "0",
            Reverse ? "1" : "0"
        ];
        if (UseStart)
        {
            chunks.Add($"{StartAngleVector.X}:{StartAngleVector.Y}:{StartAngleVector.Z}");
        }
        return string.Join(',', chunks);
    }
    
    public override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if ((chunks.Length != 3 && chunks.Length != 4) || chunks[0] != "Camera")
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
        if (eventParams[0] == "CustomRotTarget" || eventParams[0] == "CustomRotOffset")
        {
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

            return new CameraCustomRotateEvent
            {
                Time = startTime,
                EndTime = endTime,
                AngleVector = new Vector3D(x, y, z),
                UseStart = eventParams.Contains("StartPoint"),
                StartAngleVector = new Vector3D(startX ?? x, startY ?? y, startZ ?? z),
                Instant = eventParams.Contains("Instant"),
                Reverse = eventParams.Contains("Reverse"),
                Offset = eventParams[0] == "CustomCameraOffset"
            };
        }

        return null;
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 7 && chunks.Length != 8)
        {
            return null;
        }

        try
        {
            var e = new CameraCustomRotateEvent
            {
                Time = long.Parse(chunks[1]),
                EndTime = long.Parse(chunks[2]),
                Offset = chunks[3] == "1",
                AngleVector = new Vector3D(double.Parse(chunks[4].Split(':')[0]),
                                           double.Parse(chunks[4].Split(':')[1]), 
                                           double.Parse(chunks[4].Split(':')[2])),
                Instant = chunks[5] == "1",
                Reverse = chunks[6] == "1",
                UseStart = chunks.Length == 8
            };
            
            if (chunks.Length == 8)
            {

                e.StartAngleVector = new Vector3D(double.Parse(chunks[7].Split(':')[0]),
                                                  double.Parse(chunks[7].Split(':')[1]),
                                                  double.Parse(chunks[7].Split(':')[2]));
            }

            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}