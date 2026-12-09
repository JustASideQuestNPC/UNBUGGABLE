using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

public partial class UiOffsetEventDialog : UnanimatedEventBaseDialog
{
    public long NewEndTime { get; private set; }
    public Vector3D NewPosition => new((double)(PositionXInput.Value ?? 0),
                                       (double)(PositionYInput.Value ?? 0),
                                       (double)(PositionZInput.Value ?? 0));
    public Vector3D NewRotation => new((double)(RotationXInput.Value ?? 0),
                                       (double)(RotationYInput.Value ?? 0),
                                       (double)(RotationZInput.Value ?? 0));
    
    private long _startTime;
    
    public UiOffsetEventDialog(long startTime, long endTime, Vector3D position, Vector3D rotation)
    {
        InitializeComponent();
        _startTime = startTime;
        NewEndTime = endTime;
        EndTimeBox.Text = endTime.ToString();
        
        PositionXInput.Value = (decimal)position.X;
        PositionYInput.Value = (decimal)position.Y;
        PositionZInput.Value = (decimal)position.Z;
        RotationXInput.Value = (decimal)rotation.X;
        RotationYInput.Value = (decimal)rotation.Y;
        RotationZInput.Value = (decimal)rotation.Z;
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

public class UiOffsetEvent : UnanimatedEventBase
{
    public override EventType EventType => EventType.UI_OFFSET;
    
    public Vector3D Position { get; set; } = new(0, 0, 0);
    public Vector3D Rotation { get; set; } = new(0, 0, 0);
    
    // camera resets have nothing to edit, so this always returns null after initialization to
    // prevent empty commands from being added to the undo stack
    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new UiOffsetEventDialog(Time, EndTime, Position, Rotation);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewEndTime != EndTime || !editDialog.NewPosition.Equals(Position) ||
             !editDialog.NewRotation.Equals(Rotation) || isNew))
        {
            return new UiOffsetEvent
            {
                Time = Time,
                EndTime = editDialog.NewEndTime,
                Position = editDialog.NewPosition,
                Rotation = editDialog.NewRotation
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        var lineStart = EndTime > Time ?
            $"UI,{Time + Chart.Metadata.ChartOffset},{EndTime + Chart.Metadata.ChartOffset}," :
            $"UI,{Time + Chart.Metadata.ChartOffset},";

        List<string> lines = [];
        if (Position.X != 0 || Position.Y != 0 || Position.Z != 0)
        {
            lines.Add($"{lineStart},PositionOffset:{Position.X}:{Position.Y}:{Position.Z}");
        }

        if (Rotation.X != 0 || Rotation.Y != 0 || Rotation.Z != 0)
        {
            lines.Add($"{lineStart},RotationOffset:{Rotation.X}:{Rotation.Y}:{Rotation.Z}");
        }
        
        return string.Join("\n", lines);
    }

    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "uio",
            $"{Time - startTime}",
            $"{Position.X}:{Position.Y}:{Position.Z}",
            $"{Rotation.X}:{Rotation.Y}:{Rotation.Z}"
        ];
        
        if (EndTime > Time)
        {
            chunks.Add($"{EndTime - startTime}");
        }
        
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if ((chunks.Length != 3 && chunks.Length != 4) || chunks[0] != "UI")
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
        if (eventParams.Length != 4 || (eventParams[0] != "PositionOffset" &&
                                        eventParams[0] != "RotationOffset"))
        {
            return null;
        }

        var e = new UiOffsetEvent
        {
            Time = time,
            EndTime = endTime
        };

        if (!double.TryParse(eventParams[1], out var x) ||
            !double.TryParse(eventParams[2], out var y) ||
            !double.TryParse(eventParams[3], out var z))
        {
            return null;
        }

        if (eventParams[0] == "PositionOffset")
        {
            e.Position = new Vector3D(x, y, z);
        }
        else
        {
            e.Rotation = new Vector3D(x, y, z);
        }

        return e;
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 5 && chunks.Length != 6)
        {
            return null;
        }

        try
        {
            var e = new UiOffsetEvent
            {
                Time = long.Parse(chunks[1]),
            };
            
            if (chunks.Length == 6)
            {
                e.EndTime = long.Parse(chunks[5]);
            }
            
            var positionParams = chunks[3].Split(':');
            e.Position = new Vector3D(double.Parse(positionParams[0]),
                                      double.Parse(positionParams[1]),
                                      double.Parse(positionParams[2]));
            
            var rotationParams = chunks[4].Split(':');
            e.Rotation = new Vector3D(double.Parse(rotationParams[0]),
                                      double.Parse(rotationParams[1]),
                                      double.Parse(rotationParams[2]));
            
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    protected override bool MergeWith(UnanimatedEventBase other_)
    {
        var other = (UiOffsetEvent)other_;
        Position += other.Position;
        Rotation += other.Rotation;
        return true;
    }
}