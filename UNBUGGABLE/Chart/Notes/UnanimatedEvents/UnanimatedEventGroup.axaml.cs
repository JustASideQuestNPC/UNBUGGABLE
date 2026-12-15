using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Media;
using NLog;
using UNBUGGABLE.ConfigParser;
using UNBUGGABLE.Views;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

public class EventGroupListEntry(EventGroupDialog parentDialog, UnanimatedEventBase e)
{
    public UnanimatedEventBase Event = e;
    public string Name => Event.EventType.Name();

    public void RemoveEvent()
    {
        parentDialog.RemoveEvent(this);
    }

    public async void EditEvent()
    {
        await parentDialog.EditEvent(this);
    }
}

public partial class EventGroupDialog : UnanimatedEventBaseDialog
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    
    public bool GroupChanged { get; private set; }
    
    public List<UnanimatedEventBase> Events => _listEntries.Select(e => e.Event).ToList();

    private readonly ObservableCollection<EventGroupListEntry> _listEntries = [];

    private long _startTime;
    
    public EventGroupDialog(long startTime, List<UnanimatedEventBase> events)
    {
        InitializeComponent();
        _startTime = startTime;

        foreach (var e in events)
        {
            _listEntries.Add(new EventGroupListEntry(this, e));
        }
        
        EventList.ItemsSource = _listEntries;
    }

    public async Task EditEvent(EventGroupListEntry e)
    {
        var edited = await e.Event.ShowEditDialog();
        if (edited != null)
        {
            e.Event = edited;
            GroupChanged = true;
        }
    }

    public void RemoveEvent(EventGroupListEntry e)
    {
        _listEntries.Remove(e);
        GroupChanged = true;
    }

    private async void AddEventButtonClick(object? sender, RoutedEventArgs e)
    {
        var eventType = await new ChooseEventTypeDialog().ShowAsync();
        if (eventType != null && eventType is { HasValue: true, Value: not null })
        {
            var eventClass = ((EventType)eventType.Value).EventClass();
            if (eventClass == null)
            {
                return;
            }
                
            Logger.Debug("Creating unanimated event: {0}", eventType);
                
            // create a dummy instance of the note to spawn the edit dialog and generate the
            // actual note
            if (Activator.CreateInstance(eventClass) is UnanimatedEventBase eventInstance)
            {
                eventInstance.Time = _startTime;
                var configured = await eventInstance.ShowEditDialog(true);
                if (configured != null)
                {
                    _listEntries.Add(new EventGroupListEntry(this, configured));
                    GroupChanged = true;
                }
            }
        }
    }
}

public class UnanimatedEventGroup : CameraChange
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    
    private static readonly Regex _copyPasteRegex =
        new(",(?=(?:[^\"]*\"[^\"]*\")*[^\"]*$)");
    private static readonly Regex _subChunkCopyPasteRegex = new(",(?=(?:[^/]*/[^/]*/)*[^/]*$)");
    
    private static SolidColorBrush _fillBrush;
    private static SolidColorBrush _outlineBrush;
    private static double _outlineThickness;
    private static SolidColorBrush _tailFillBrush;
    private static SolidColorBrush _tailOutlineBrush;
    private static double _tailOutlineThickness;
    
    private static SolidColorBrush _selectedOutlineBrush;
    private static SolidColorBrush _selectedFillBrush;
    private static double _selectedOutlineThickness;
    private static SolidColorBrush _selectedTailFillBrush;
    private static SolidColorBrush _selectedTailOutlineBrush;
    private static double _selectedTailOutlineThickness;
    
    public List<UnanimatedEventBase> Events { get; set; } = [];
    public override NoteType Type => NoteType.UNANIMATED_EVENT_GROUP;
    public override NoteLane Lane => NoteLane.UNANIMATED;
    
    private static readonly List<Point> Vertices =
    [
        new(-33.412, -10.920),
        new(-20.500, -5.973),
        new(-20.500, -14.000),
        new(20.500, -14.000),
        new(20.500, 14.000),
        new(-20.500, 14.000),
        new(-20.500, 5.973),
        new(-33.412, 10.920)
    ];
    
    private readonly Geometry _shape = new PolylineGeometry(Vertices, true);

    public async Task<UnanimatedEventGroup?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new EventGroupDialog(Time, Events);
        var result = await editDialog.ShowAsync();
        
        var updated = editDialog.GroupChanged || isNew;
        if (!updated)
        {
            updated = !editDialog.Events.SequenceEqual(Events);
        }
        
        if (result is { HasValue: true, Value: true } && updated)
        {
            var group = new UnanimatedEventGroup
            {
                Time = Time,
                EndTime = EndTime,
                Events = editDialog.Events
            };
            group.UpdateEndTime();
            return group;
        }
        
        return null;
    }

    public static void UpdateStyles()
    {
        _fillBrush = (SolidColorBrush)App.Current.Resources["Notes.UnanimatedEvent.FillColor"];
        _outlineBrush =
            (SolidColorBrush)App.Current.Resources["Notes.UnanimatedEvent.OutlineColor"];
        // thickness is always the same on all sides
        _outlineThickness =
            ((Thickness)App.Current.Resources["Notes.UnanimatedEvent.OutlineThickness"]).Top;
        _tailFillBrush =
            (SolidColorBrush)App.Current.Resources["Notes.UnanimatedEvent.TailColor"];
        _tailOutlineBrush =
            (SolidColorBrush)App.Current.Resources["Notes.UnanimatedEvent.TailOutlineColor"];
        _tailOutlineThickness =
            ((Thickness)App.Current.Resources["Notes.UnanimatedEvent.TailOutlineThickness"]).Top;
        
        _selectedFillBrush =
            (SolidColorBrush)App.Current.Resources["Notes.UnanimatedEvent.Selected.FillColor"];
        _selectedOutlineBrush =
            (SolidColorBrush)App.Current.Resources["Notes.UnanimatedEvent.Selected.OutlineColor"];
        _selectedOutlineThickness =
            ((Thickness)App.Current.Resources["Notes.UnanimatedEvent.Selected.OutlineThickness"])
            .Top;
        _selectedTailFillBrush =
            (SolidColorBrush)App.Current.Resources["Notes.UnanimatedEvent.Selected.TailColor"];
        _selectedTailOutlineBrush =
            (SolidColorBrush)App.Current
                                .Resources["Notes.UnanimatedEvent.Selected.TailOutlineColor"];
        _selectedTailOutlineThickness =
            ((Thickness)App.Current
                           .Resources["Notes.UnanimatedEvent.Selected.TailOutlineThickness"]).Top;
    }

    public string ToEventString()
    {
        List<string> lines = [];
        foreach (var e in Events)
        {
            lines.Add(e.ToEventString());
        }

        return string.Join("\r\n", lines);
    }

    public override string ToCopyPasteString(long startTime)
    {
        var eventStrings = Events.Select(e => e.ToCopyPasteString(startTime)).ToList();
        return $"eg,{Time - startTime},\"" + string.Join('|', eventStrings) + "\"";
    }

    public new static UnanimatedEventGroup? FromCopyPasteString(string str, long startTime)
    {
        var chunks = _copyPasteRegex.Split(str);
        if (chunks.Length != 3)
        {
            return null;
        }

        if (!long.TryParse(chunks[1], out var time))
        {
            return null;
        }
        
        var group = new UnanimatedEventGroup
        {
            Time = time + startTime
        };
        
        var eventStrings = chunks[2][1..^1].Split('|');
        foreach (var eventString in eventStrings)
        {
            if (string.IsNullOrWhiteSpace(eventString))
            {
                continue;
            }
            
            var subChunks = _subChunkCopyPasteRegex.Split(eventString);
            Logger.Debug(string.Join(", ", subChunks));
            foreach (var eventType in Enum.GetValues<EventType>())
            {
                if (subChunks[0] == eventType.CopyPasteName())
                {
                    // create a dummy note and use it to generate the actual note (this is why
                    // FromCopyPasteChunks() isn't static)
                    if (Activator.CreateInstance(eventType.EventClass()) is
                        UnanimatedEventBase eventSpawner)
                    {
                        var e = eventSpawner.FromCopyPasteChunks(subChunks);
                        if (e != null)
                        {
                            e.Time += startTime;
                            e.EndTime += startTime;
                            group.Events.Add(e);
                        }
                        else
                        {
                            return null;
                        }
                    }
                }
            }
        }

        group.UpdateEndTime();
        return group;
    }

    public override NoteBase Clone(long? newTime = null)
    {
        var clone = (UnanimatedEventGroup)MemberwiseClone();
        if (newTime != null)
        {
            clone.EndTime = newTime.Value + (EndTime - Time);
            clone.Time = newTime.Value;
            foreach (var e in clone.Events)
            {
                e.EndTime = newTime.Value + (e.EndTime - e.Time);
                e.Time = newTime.Value;
            }
        }
        return clone;
    }

    public void UpdateEndTime()
    {
        EndTime = Events.Count > 0 ? Events.Max(e => e.EndTime) : Time;
    }
    
    public override void Render(DrawingContext dc, bool selected)
    {
        // the unanimated lane is only used internally when searching for notes to edit
        var x = NoteViewer.GetNoteX(NoteLane.CAMERA);
        
        var startY = NoteViewer.TimeToScreenCoords(Time);
        var endY = NoteViewer.TimeToScreenCoords(EndTime);

        if ((startY < -50 && endY < -50) ||
            (startY > NoteViewer.ViewerHeight + 50 && endY > NoteViewer.ViewerHeight + 50))
        {
            return;
        }
        
        // if the event is stacked on a camera note, only cover half of it
        var stackedOnCamera = Chart.GetNote(Time, NoteLane.CAMERA) != null;

        if (endY > startY)
        {
            var tailPen = selected ?
                new Pen(_selectedTailOutlineBrush, _selectedTailOutlineThickness) :
                new Pen(_tailOutlineBrush, _tailOutlineThickness);
            dc.DrawRectangle(selected ? _selectedTailFillBrush : _tailFillBrush, tailPen,
                             stackedOnCamera
                                 ? new Rect(x + 5, startY, 10.5, endY - startY)
                                 : new Rect(x - 8, startY, 16, endY - startY));
        }

        var shape = _shape.Clone();
        shape.Transform = new TranslateTransform(x, startY);
        
        var pen = selected ?
            new Pen(_selectedOutlineBrush, _selectedOutlineThickness) :
            new Pen(_outlineBrush, _outlineThickness);
        
        if (stackedOnCamera)
        {
            dc.DrawRectangle(selected ? _selectedFillBrush : _fillBrush, pen,
                             new Rect(x, startY - 14, 20.5, 28));
        }
        else
        {
            dc.DrawGeometry(selected ? _selectedFillBrush : _fillBrush, pen, shape);
        }
        
        RenderFlags(dc, x, startY);
        
        RenderDebugTime(dc, x, startY, endY);
    }
    
    public override void RenderPreview(DrawingContext dc) { }

    public override long? ShouldPlayHitSound(double rangeStart, double rangeEnd)
    {
        if (Time > rangeStart && Time <= rangeEnd && Config.Settings.HitSounds.UnanimatedEvent)
        {
            return (long)(Time - rangeStart);
        }

        return null;
    }

    public override string ToHitObjectString(bool isFirstNote, bool isStandardFile) => "";
}