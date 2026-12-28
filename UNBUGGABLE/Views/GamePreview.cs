using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using UNBUGGABLE.ConfigParser;
using UNBUGGABLE.Notes;
using UNBUGGABLE.Notes.UnanimatedEvents;

namespace UNBUGGABLE.Views;

public enum CopState
{
    LEFT,
    RIGHT,
    DEAD
}

public class GamePreview : Control
{
    public static double PreviewWidth { get; private set; }
    public static double PreviewHeight { get; private set; }
    public static double TopLaneY { get; private set; }
    public static double NoteTargetX { get; private set; }
    public static double BottomLaneY { get; private set; }
    public static bool CurrentNotesFromRight { get; private set; } = true;
    
    public static Vector3D CameraPosition { get; private set; } = new(0, 0, 0);
    public static Vector3D CameraAngle { get; private set; } = new(0, 0, 0);
    public static string CurrentStageName { get; private set; } = "";
    
    public static CopState Cop1State = CopState.DEAD;
    public static CopState Cop2State = CopState.DEAD;
    public static CopState Cop3State = CopState.DEAD;
    public static CopState Cop4State = CopState.DEAD;
    
    public const int PixelsPerSecond = 650;

    private static readonly Geometry DirectionIndicatorShape = new PolylineGeometry([
        new Point(22, -40),
        new Point(-22, 0),
        new Point(22, 40)
    ], true);

    // same order as the font enum
    private static readonly List<Typeface> CountdownTypefaces = [
        new((FontFamily)App.Current.Resources["LiberationSans"]),
        new((FontFamily)App.Current.Resources["Mostwasted"]),
        new((FontFamily)App.Current.Resources["PermanentMarker"]),
        new((FontFamily)App.Current.Resources["LondrinaSolid"]),
        new((FontFamily)App.Current.Resources["NikkyouSans"]),
        new((FontFamily)App.Current.Resources["RubikMonoOne"]),
        new((FontFamily)App.Current.Resources["ZCOOLKuaLie"]),
        new((FontFamily)App.Current.Resources["Mochiy Pop One"]),
        new((FontFamily)App.Current.Resources["Jua"]),
    ];

    // thank you stefy for being too lazy to right a proper function for this
    private static readonly List<string> CountNumberStrings = [
        "ONE",
        "TWO",
        "THREE",
        "FOUR",
        "FIVE",
        "SIX",
        "SEVEN",
        "EIGHT",
        "NINE",
        "TEN",
        "ELEVEN",
        "TWELVE",
        "THIRTEEN",
        "FOURTEEN",
        "FIFTEEN",
        "SIXTEEN"
    ];

    private static SolidColorBrush _backgroundBrush;
    private static SolidColorBrush _copBrush;
    private static SolidColorBrush _viewableAreaOutlineBrush;
    private static SolidColorBrush _cameraArrowBrush;
    private static SolidColorBrush _noteTargetLineBrush;
    private static SolidColorBrush _noteTargetCircleFillBrush;
    private static SolidColorBrush _noteTargetCircleOutlineBrush;
    private static SolidColorBrush _cop1Brush;
    private static SolidColorBrush _cop2Brush;
    private static SolidColorBrush _cop3Brush;
    private static SolidColorBrush _cop4Brush;

    private static double _cornerRadius;
    private static double _viewableAreaOutlineThickness;
    private static double _cameraArrowScale;
    private static double _noteTargetLineThickness;
    private static double _noteTargetCircleOutlineThickness;
    private static double _noteTargetCircleRadius;

    public static void UpdateStyles()
    {
        _backgroundBrush = (SolidColorBrush)App.Current.Resources["GamePreview.BackgroundColor"];
        _copBrush = (SolidColorBrush)App.Current.Resources["GamePreview.CopColor"];
        _viewableAreaOutlineBrush =
            (SolidColorBrush)App.Current.Resources["GamePreview.ViewableArea.OutlineColor"];
        _cameraArrowBrush = (SolidColorBrush)App.Current.Resources["GamePreview.CameraArrowColor"];
        _noteTargetLineBrush =
            (SolidColorBrush)App.Current.Resources["GamePreview.NoteTargets.LineColor"];
        _noteTargetCircleFillBrush =
            (SolidColorBrush)App.Current.Resources["GamePreview.NoteTargets.Circles.FillColor"];
        _noteTargetCircleOutlineBrush =
            (SolidColorBrush)App.Current.Resources["GamePreview.NoteTargets.Circles.OutlineColor"];

        _cop1Brush = new SolidColorBrush(
            ((SolidColorBrush)App.Current.Resources["Notes.Cop1.FillColor"]).Color)
        {
            Opacity = 0.7
        };
        _cop2Brush = new SolidColorBrush(
            ((SolidColorBrush)App.Current.Resources["Notes.Cop2.FillColor"]).Color)
        {
            Opacity = 0.7
        };
        _cop3Brush = new SolidColorBrush(
            ((SolidColorBrush)App.Current.Resources["Notes.Cop3.FillColor"]).Color)
        {
            Opacity = 0.7
        };
        _cop4Brush = new SolidColorBrush(
            ((SolidColorBrush)App.Current.Resources["Notes.Cop4.FillColor"]).Color)
        {
            Opacity = 0.7
        };
        
        _cornerRadius = ((CornerRadius)App.Current.Resources["GamePreview.CornerRadius"]).TopLeft;
        _viewableAreaOutlineThickness =
            ((Thickness)App.Current.Resources["GamePreview.ViewableArea.OutlineThickness"]).Top;
        _noteTargetLineThickness =
            (double)App.Current.Resources["GamePreview.NoteTargets.LineThickness"];
        _noteTargetCircleOutlineThickness = ((Thickness)
            App.Current.Resources["GamePreview.NoteTargets.Circles.OutlineThickness"]).Top;
        _noteTargetCircleRadius =
            (double)App.Current.Resources["GamePreview.NoteTargets.Circles.Radius"];
        _cameraArrowScale = (double)App.Current.Resources["GamePreview.CameraArrowScale"];
    }
    
    /// <summary>
    /// Given a time in milliseconds, returns the x coordinate of that time.
    /// </summary>
    public static double TimeToScreenCoords(double time)
    {
        var x = ((time - Chart.CurrentTimeRaw) / 1000) * PixelsPerSecond + NoteTargetX;
        return (CurrentNotesFromRight ? x : -x);
    }
    
    public override void Render(DrawingContext dc)
    {
        PreviewWidth = Bounds.Size.Width;
        PreviewHeight = Bounds.Size.Height;
        NoteTargetX = 80;
        TopLaneY = -PreviewHeight / 2 + 75;
        BottomLaneY = PreviewHeight / 2 - 75;
        
        var clip = dc.PushClip(
            new RoundedRect(new Rect(0, 0, Bounds.Size.Width, Bounds.Size.Height), _cornerRadius));
        dc.DrawRectangle(_backgroundBrush, null, new Rect(0, 0, PreviewWidth, PreviewHeight));
        
        var positionOffset = dc.PushTransform(new Matrix(1, 0, 0, 1, PreviewWidth / 2,
                                                         PreviewHeight / 2));
        
        var linePen = new Pen(_noteTargetLineBrush, _noteTargetLineThickness);
        var circlePen = new Pen(_noteTargetCircleOutlineBrush, _noteTargetCircleOutlineThickness);
        
        // left line/note targets
        dc.DrawLine(linePen, new Point(-NoteTargetX, -PreviewHeight / 2),
                    new Point(-NoteTargetX, PreviewHeight / 2));
        dc.DrawEllipse(_noteTargetCircleFillBrush, circlePen, new Point(-NoteTargetX, TopLaneY),
                       _noteTargetCircleRadius, _noteTargetCircleRadius);
        dc.DrawEllipse(_noteTargetCircleFillBrush, circlePen, new Point(-NoteTargetX, BottomLaneY),
                       _noteTargetCircleRadius, _noteTargetCircleRadius);
        
        // right line/note targets
        dc.DrawLine(linePen, new Point(NoteTargetX, -PreviewHeight / 2),
                    new Point(NoteTargetX, PreviewHeight / 2));
        dc.DrawEllipse(_noteTargetCircleFillBrush, circlePen, new Point(NoteTargetX, TopLaneY),
                       _noteTargetCircleRadius, _noteTargetCircleRadius);
        dc.DrawEllipse(_noteTargetCircleFillBrush, circlePen, new Point(NoteTargetX, BottomLaneY),
                       _noteTargetCircleRadius, _noteTargetCircleRadius);
        
        // get cop states because the cop sprite gets rendered below notes
        Cop1State = CopState.DEAD;
        Cop2State = CopState.DEAD;
        Cop3State = CopState.DEAD;
        Cop4State = CopState.DEAD;
        var fromRight = true;
        foreach (var note in Chart.Notes)
        {
            if (note.Time > Chart.CurrentTimeRaw + 1000)
            {
                break;
            }
            if (note.Type is NoteType.CAMERA_SWAP or NoteType.CAMERA_INSTANT or
                NoteType.CAMERA_SWAP_AND_ZOOM)
            {
                fromRight = !fromRight;
            }

            if (note is CopNote copNote)
            {

                var finishTime = (note.Type == NoteType.COP_SINGLE ? note.Time : note.EndTime);
                switch (copNote.CopId)
                {
                    case 1:
                        if (copNote.IsFinisher)
                        {
                            if (finishTime <= Chart.CurrentTimeRaw)
                            {
                                Cop1State = CopState.DEAD;
                            }
                        }
                        else
                        {
                            Cop1State = (fromRight ? CopState.RIGHT : CopState.LEFT);
                        }
                        break;
                    case 2:
                        if (copNote.IsFinisher)
                        {
                            if (finishTime <= Chart.CurrentTimeRaw)
                            {
                                Cop2State = CopState.DEAD;
                            }
                        }
                        else
                        {
                            Cop2State = (fromRight ? CopState.RIGHT : CopState.LEFT);
                        }
                        break;
                    case 3:
                        if (copNote.IsFinisher)
                        {
                            if (finishTime <= Chart.CurrentTimeRaw)
                            {
                                Cop3State = CopState.DEAD;
                            }
                        }
                        else
                        {
                            Cop3State = (fromRight ? CopState.RIGHT : CopState.LEFT);
                        }
                        break;
                    case 4:
                        if (copNote.IsFinisher)
                        {
                            if (finishTime <= Chart.CurrentTimeRaw)
                            {
                                Cop4State = CopState.DEAD;
                            }
                        }
                        else
                        {
                            Cop4State = (fromRight ? CopState.RIGHT : CopState.LEFT);
                        }
                        break;
                }
            }
        }
        
        RenderCops(dc);
        
        // render notes
        var viewableNotesFromRight = true;
        CurrentNotesFromRight = true;
        
        var viewableZoomedOut = false;
        var currentNoteZoomedOut = false;
        
        // draw all marker notes first so they always appear below actual notes
        if (Config.Settings.EnhancedPreview)
        {
            var cameraAndMarkers = Chart.Notes.Where(
                n => n.Type is NoteType.CAMERA_SWAP or NoteType.CAMERA_INSTANT or
                    NoteType.CAMERA_SWAP_AND_ZOOM or NoteType.MARKER);
            foreach (var note in cameraAndMarkers)
            {
                // camera notes have an empty RenderPreview() method
                note.RenderPreview(dc);
                
                if (note.Type is NoteType.CAMERA_SWAP or NoteType.CAMERA_INSTANT or
                    NoteType.CAMERA_SWAP_AND_ZOOM)
                {
                    CurrentNotesFromRight = !CurrentNotesFromRight;
                }
            }
            
            // reset for rendering actual notes
            CurrentNotesFromRight = true; 
        }

        CurrentStageName = Chart.Metadata.UnanimatedConfig.DefaultStage.DisplayName();
        Vector3D? cameraPosition = null;
        Vector3D? cameraAngle = null;
        
        foreach (var note in Chart.Notes)
        {
            if (note.Type is NoteType.MARKER)
            {
                continue;
            }

            if (note is UnanimatedEventGroup eventGroup && note.Time < Chart.CurrentTimeRaw)
            {
                foreach (var e in eventGroup.Events)
                {
                    CheckUnanimatedEvent(e, ref cameraPosition, ref cameraAngle);
                }
            }
            
            if (note.Type is NoteType.CAMERA_ZOOM or NoteType.CAMERA_SWAP_AND_ZOOM)
            {
                currentNoteZoomedOut = !currentNoteZoomedOut;
                if (note.Time < Chart.CurrentTimeRaw)
                {
                    viewableZoomedOut = currentNoteZoomedOut;
                }
            }

            if (note.Type is NoteType.CAMERA_SWAP or NoteType.CAMERA_INSTANT or
                NoteType.CAMERA_SWAP_AND_ZOOM)
            {
                CurrentNotesFromRight = !CurrentNotesFromRight;
                if (note.Time < Chart.CurrentTimeRaw)
                {
                    viewableNotesFromRight = CurrentNotesFromRight;
                }
            }

            if (cameraPosition == null)
            {
                if (viewableZoomedOut)
                {
                    CameraPosition = new Vector3D(0, 2, -9);
                }
                else if (viewableNotesFromRight)
                {
                    CameraPosition = new Vector3D(5.5, 2, -7);
                }
                else
                {
                    CameraPosition = new Vector3D(-5.5, 2, -7);
                }
            }
            
            note.RenderPreview(dc);
        }

        // if there's no custom position, set it based on the base game camera position
        if (cameraPosition != null)
        {
            CameraPosition = cameraPosition.Value;
        }
        else
        {
            if (viewableZoomedOut)
            {
                CameraPosition = new Vector3D(0, 2, -8);
            }
            else if (viewableNotesFromRight)
            {
                CameraPosition = new Vector3D(5.5, 2, -6);
            }
            else
            {
                CameraPosition = new Vector3D(-5.5, 2, -6);
            }
        }
        
        CameraAngle = cameraAngle ?? new Vector3D(0, 0, 0);

        double viewableX, viewableY, viewableWidth, viewableHeight;
        if (viewableZoomedOut)
        {
            viewableX = -PreviewWidth / 2 + 100;
            viewableY = -PreviewHeight / 2 + 20;
            viewableWidth = PreviewWidth - 200;
            viewableHeight = PreviewHeight - 40;
        }
        else if (viewableNotesFromRight)
        {
            viewableX = 30;
            viewableY = -PreviewHeight / 2 + 30;
            viewableWidth = PreviewWidth / 2 - 60;
            viewableHeight = PreviewHeight - 60;
        }
        else
        {
            viewableX = -PreviewWidth / 2 + 30;
            viewableY = -PreviewHeight / 2 + 30;
            viewableWidth = PreviewWidth / 2 - 60;
            viewableHeight = PreviewHeight - 60;
        }
        
        dc.DrawRectangle(null, new Pen(_viewableAreaOutlineBrush, _viewableAreaOutlineThickness),
                         new Rect(viewableX, viewableY, viewableWidth, viewableHeight));

        if (viewableZoomedOut && Config.Settings.EnhancedPreview)
        {
            var shape = DirectionIndicatorShape.Clone();
            var transform = new TransformGroup
            {
                Children =
                {
                    new ScaleTransform(_cameraArrowScale, _cameraArrowScale)
                }
            };
            if (viewableNotesFromRight)
            {
                transform.Children.Add(new RotateTransform(180));
            }
            shape.Transform = transform;
            
            dc.DrawGeometry(_cameraArrowBrush, null, shape);
        }
        
        // check for custom countdown text
        if (Chart.Metadata.UnanimatedConfig.Enabled)
        {
            var countdownText = "";
            var forceUpper = false;
            var countdownTypeface = CountdownTypefaces[1]; // default font is most wasted
            foreach (var group in Chart.UnanimatedEvents)
            {
                if (group.Time > Chart.CurrentTimeRaw)
                {
                    break;
                }
                
                foreach (var e in ((UnanimatedEventGroup)group).Events)
                {
                    // countdown fonts persist indefinitely
                    if (e.EventType == EventType.COUNTDOWN_FONT)
                    {
                        countdownTypeface = CountdownTypefaces[(int)((CountdownFontEvent)e).Font];
                        // for some reason, unbeatable forces text in specifically rubik to be
                        // uppercase, but not any other fonts
                        forceUpper = ((CountdownFontEvent)e).Font == Font.RUBIK_MONO_ONE;
                    }
                    // time is already guaranteed to be < current time here
                    else if (e.EventType == EventType.COUNTDOWN &&
                             e.EndTime >= Chart.CurrentTimeRaw)
                    {
                        if (((CountdownEvent)e).Type is CountdownType.COUNT or
                            CountdownType.DISPLAY && ((CountdownEvent)e).CountNumber >= 1)
                        {
                            countdownText = CountNumberStrings[((CountdownEvent)e).CountNumber - 1];
                        }
                        else if (((CountdownEvent)e).Type is CountdownType.TEXT)
                        {
                            countdownText = ((CountdownEvent)e).CustomText;
                        }
                    }
                }
            }

            if (countdownText != "")
            {
                if (forceUpper)
                {
                    countdownText = countdownText.ToUpper();
                }

                var brush = new SolidColorBrush(Colors.White)
                {
                    Opacity = 0.5
                };
                
                var text = new FormattedText(countdownText, CultureInfo.CurrentCulture,
                                             FlowDirection.LeftToRight, countdownTypeface, 100,
                                             brush);
                dc.DrawText(text, new Point(-text.Width / 2, -text.Height / 2));
            }
        }
        
        positionOffset.Dispose();
        clip.Dispose();
    }

    private void RenderCops(DrawingContext dc)
    {
        if (Cop1State == CopState.LEFT)
        {
            dc.DrawFace(_cop1Brush, new Point(-NoteTargetX - 250, -42), 1.2);
        }
        else if (Cop1State == CopState.RIGHT)
        {
            dc.DrawFace(_cop1Brush, new Point(NoteTargetX + 175, -42), 1.2);
        }
        
        if (Cop2State == CopState.LEFT)
        {
            dc.DrawFace(_cop2Brush, new Point(-NoteTargetX - 175, -42), 1.2);
        }
        else if (Cop2State == CopState.RIGHT)
        {
            dc.DrawFace(_cop2Brush, new Point(NoteTargetX + 250, -42), 1.2);
        }
        
        if (Cop3State == CopState.LEFT)
        {
            dc.DrawFace(_cop3Brush, new Point(-NoteTargetX - 250, 32), 1.2);
        }
        else if (Cop3State == CopState.RIGHT)
        {
            dc.DrawFace(_cop3Brush, new Point(NoteTargetX + 175, 32), 1.2);
        }
        
        if (Cop4State == CopState.LEFT)
        {
            dc.DrawFace(_cop4Brush, new Point(-NoteTargetX - 175, 32), 1.2);
        }
        else if (Cop4State == CopState.RIGHT)
        {
            dc.DrawFace(_cop4Brush, new Point(NoteTargetX + 250, 32), 1.2);
        }
        
        // cop note targets
        if (Cop1State == CopState.LEFT || Cop2State == CopState.LEFT ||
            Cop3State == CopState.LEFT || Cop4State == CopState.LEFT)
        {
            var rect = new RoundedRect(
                new Rect(-NoteTargetX - 120, TopLaneY + 20, 60, -TopLaneY + BottomLaneY - 40), 15);
            dc.DrawRectangle(Brushes.Transparent, new Pen(_copBrush, 5), rect);
            dc.DrawFace(_copBrush, new Point(-NoteTargetX - 90, TopLaneY + 50), 1);
        }
        
        if (Cop1State == CopState.RIGHT || Cop2State == CopState.RIGHT ||
            Cop3State == CopState.RIGHT || Cop4State == CopState.RIGHT)
        {
            var rect = new RoundedRect(
                new Rect(NoteTargetX + 60, TopLaneY + 20, 60, -TopLaneY + BottomLaneY - 40), 15);
            dc.DrawRectangle(Brushes.Transparent, new Pen(_copBrush, 5), rect);
            dc.DrawFace(_copBrush, new Point(NoteTargetX + 90, TopLaneY + 50), 1);
        }
    }

    private void CheckUnanimatedEvent(UnanimatedEventBase e, ref Vector3D? cameraPosition,
        ref Vector3D? cameraAngle)
    {
        if (e is ChangeStageEvent changeStageEvent)
        {
            CurrentStageName = changeStageEvent.Stage.DisplayName();
        }
        else if (e is CameraCustomPositionEvent camera3DPositionEvent)
        {
            if (camera3DPositionEvent.Offset && cameraPosition != null)
            {
                cameraPosition =
                    new Vector3D(cameraPosition.Value.X + camera3DPositionEvent.Position.X,
                                 cameraPosition.Value.Y + camera3DPositionEvent.Position.Y,
                                 cameraPosition.Value.Z + camera3DPositionEvent.Position.Z);
            }
            else
            {
                cameraPosition = camera3DPositionEvent.Position;
            }
        }
        else if (e is CameraCustomRotateEvent camera3DRotateEvent)
        {
            if (camera3DRotateEvent.Offset && cameraAngle != null)
            {
                cameraAngle =
                    new Vector3D(cameraAngle.Value.X + camera3DRotateEvent.AngleVector.X,
                                 cameraAngle.Value.Y + camera3DRotateEvent.AngleVector.Y,
                                 cameraAngle.Value.Z + camera3DRotateEvent.AngleVector.Z);
            }
            else
            {
                cameraAngle = camera3DRotateEvent.AngleVector;
            }
        }
        else if (e is CameraRotateEvent cameraRotateEvent)
        {
            if (cameraRotateEvent.Offset && cameraAngle != null)
            {
                cameraAngle = new Vector3D(cameraAngle.Value.X,
                                           cameraAngle.Value.Y,
                                           cameraAngle.Value.Z + cameraRotateEvent.Angle);
            }
            else
            {
                cameraAngle = new Vector3D(0, 0, cameraRotateEvent.Angle);
            }
        }
        else if (e is CameraPresetPositionEvent cameraPresetPositionEvent)
        {
            if (cameraPresetPositionEvent.Position == PresetPosition.RESET)
            {
                cameraPosition = null;
            }
            else
            {
                cameraPosition = cameraPresetPositionEvent.Position.Position();
            }
        }
    }
}