using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UNBUGGABLE.ConfigParser;
using UNBUGGABLE.Notes;
using UNBUGGABLE.Notes.UnanimatedEvents;

namespace UNBUGGABLE.ChartBuilder.Commands;

public class AddNotesCommand(List<NoteBase> notes, bool allowAutoSelect = true) : ICommand
{
    public string Name => "Add Notes";
    
    public bool UpdatesPriorityList => true;
    
    public void Execute()
    {
        ChartBuilder.ClearSelection();
        foreach (var note in notes)
        {
            Chart.AddNote(note);
        }

        if (Config.Settings.AutoSelectBehavior == "all" && allowAutoSelect)
        {
            ChartBuilder.SelectedNotes = [..notes];
        }
    }
    
    public void Undo()
    {
        ChartBuilder.ClearSelection();
        Trace.WriteLine(notes.Count);
        foreach (var note in notes)
        {
            Chart.RemoveNote(note);
        }
    }

    public override string ToString() => $"Add {notes.Count} note(s)";
}

public class PasteNotesCommand : ICommand
{
    public string Name => "Paste Notes";
    
    public bool UpdatesPriorityList => true;

    private readonly List<NoteBase> _addedNotes;
    private readonly List<NoteBase> _removedNotes = [];
    
    public PasteNotesCommand(List<NoteBase> notes)
    {
        // if we only pasted unanimated events or camera changes, never remove notes
        if (notes.All(n => n.Lane is NoteLane.UNANIMATED or NoteLane.CAMERA))
        {
            _addedNotes = [];
            foreach (var note in notes)
            {
                var existingNote = Chart.GetNote(note.Time, note.Lane);
                if (existingNote == null)
                {
                    _addedNotes.Add(note);
                }
            }

            return;
        }
        
        switch (Config.Settings.PasteBehavior)
        {
            case "region":
            {
                _addedNotes = notes;
                var start = notes.Min(n => n.Time);
                var end = Math.Max(notes.Max(n => n.Time), notes.Max(n => n.EndTime));
                _removedNotes = Chart.GetNoteRegion(start, end);
                break;
            }
            case "notes":
            {
                _addedNotes = notes;
                foreach (var note in notes)
                {
                    var existingNote = Chart.GetNote(note.Time, note.Lane);
                    if (existingNote != null)
                    {
                        _removedNotes.Add(existingNote);
                    }
                }

                break;
            }
            default: // "none"
            {
                _addedNotes = [];
                foreach (var note in notes)
                {
                    var existingNote = Chart.GetNote(note.Time, note.Lane);
                    if (existingNote == null)
                    {
                        _addedNotes.Add(note);
                    }
                }
                break;
            }
        }
    }
    
    public void Execute()
    {
        ChartBuilder.ClearSelection();
        foreach (var note in _removedNotes)
        {
            Chart.RemoveNote(note);
        }

        foreach (var note in _addedNotes)
        {
            Chart.AddNote(note);
        }
        
        if (Config.Settings.AutoSelectBehavior != "none")
        {
            ChartBuilder.SelectedNotes = [.._addedNotes];
        }
    }

    public void Undo()
    {
        ChartBuilder.ClearSelection();
        foreach (var note in _addedNotes)
        {
            Chart.RemoveNote(note);
        }
        
        foreach (var note in _removedNotes)
        {
            Chart.AddNote(note);
        }
    }

    public override string ToString() => $"Paste {_addedNotes.Count} note(s) (overwrites " +
                                         $"{_removedNotes.Count} existing note(s))";
}

public class DeleteNotesCommand(List<NoteBase> notes) : ICommand
{
    public string Name => "Delete Notes";
    
    public bool UpdatesPriorityList => true;
    
    public void Execute()
    {
        ChartBuilder.ClearSelection();
        foreach (var note in notes)
        {
            Chart.RemoveNote(note);
        }
    }
    
    public void Undo()
    {
        ChartBuilder.ClearSelection();
        foreach (var note in notes)
        {
            Chart.AddNote(note);
        }
    }
    
    public override string ToString() => $"Delete {notes.Count} note(s)";
}

public class UpdateNotesCommand(List<NoteBase> oldNotes, List<NoteBase> newNotes,
    bool transferSelected = false) : ICommand
{
    public string Name => "Update Notes";
    
    public bool UpdatesPriorityList => true;
    
    public void Execute()
    {
        if (transferSelected)
        {
            ChartBuilder.SelectedNotes = [..newNotes];
        }
        else
        {
            ChartBuilder.ClearSelection();
        }
        
        foreach (var note in oldNotes)
        {
            Chart.RemoveNote(note);
        }
        foreach (var note in newNotes)
        {
            Chart.AddNote(note);
        }
    }
    
    public void Undo()
    {
        if (transferSelected)
        {
            ChartBuilder.SelectedNotes = [..oldNotes];
        }
        else
        {
            ChartBuilder.ClearSelection();
        }
        
        foreach (var note in newNotes)
        {
            Chart.RemoveNote(note);
        }
        foreach (var note in oldNotes)
        {
            Chart.AddNote(note);
        }
    }
    
    public override string ToString() => $"Update {newNotes.Count} note(s), " +
                                         $"transferSelected = {transferSelected}";
}

public class MirrorNotesCommand(List<NoteBase> notes) : ICommand
{
    public string Name => "Mirror Notes";
    
    public bool UpdatesPriorityList => true;
    
    public void Execute()
    {
        foreach (var note in notes)
        {
            MirrorNote(note);
        }
    }
    
    public void Undo()
    {
        foreach (var note in notes)
        {
            MirrorNote(note);
        }
    }
    
    private void MirrorNote(NoteBase note)
    {
        if (note.Lane == NoteLane.TOP)
        {
            note.Lane = NoteLane.BOTTOM;
        }
        else if (note.Lane == NoteLane.BOTTOM)
        {
            note.Lane = NoteLane.TOP;
        }
    }
    
    public override string ToString() => $"Mirror {notes.Count} note(s)";
}

public class SetFlagsCommand(char flag, bool newValue, List<(NoteBase, bool)> notes) : ICommand
{
    public string Name => newValue ? "Set note flags" : "Unset note flags";
    
    public bool UpdatesPriorityList => true;
    
    public void Execute()
    {
        foreach (var note in notes)
        {
            if (flag == 'n' && (note.Item1.Type is not NoteType.SINGLE and not NoteType.SPIKE
                    and not NoteType.HOLD and not NoteType.DOUBLE))
            {
                continue;
            }
            switch (flag)
            {
                case 'c':
                    note.Item1.Flags.C = newValue;
                    break;
                case 'f':
                    note.Item1.Flags.F = newValue;
                    break;
                case 'w':
                    note.Item1.Flags.W = newValue;
                    break;
                case 'n':
                    note.Item1.Flags.N = newValue;
                    break;
            }
        }
    }

    public void Undo()
    {
        foreach (var note in notes)
        {
            if (flag == 'n' && (note.Item1.Type is not NoteType.SINGLE and not NoteType.SPIKE
                    and not NoteType.HOLD and not NoteType.DOUBLE))
            {
                continue;
            }
            switch (flag)
            {
                case 'c':
                    note.Item1.Flags.C = note.Item2;
                    break;
                case 'f':
                    note.Item1.Flags.F = note.Item2;
                    break;
                case 'w':
                    note.Item1.Flags.W = note.Item2;
                    break;
                case 'n':
                    note.Item1.Flags.N = note.Item2;
                    break;
            }
        }   
    }

    public override string ToString() => $"Set flag {char.ToUpper(flag)} to {newValue} on " +
                                         $"{notes.Count} note(s)";
}

public class SetNotesCopIdCommand : ICommand
{
    public string Name => "Set Cop ID";
    
    public bool UpdatesPriorityList => true;
    
    private readonly List<NoteBase> _oldNotes;
    private readonly List<NoteBase> _newNotes;

    public SetNotesCopIdCommand(List<NoteBase> notes, int copId)
    {
        _oldNotes = notes;
        _newNotes = notes.Select(note => GetNoteWithCopId(note, copId)).ToList();
    }
    
    public void Execute()
    {
        for (var i = 0; i < _oldNotes.Count; i++)
        {
            Chart.ReplaceNote(_oldNotes[i], _newNotes[i]);
        }
        ChartBuilder.SelectedNotes = _newNotes;
    }
    
    public void Undo()
    {
        for (var i = 0; i < _oldNotes.Count; i++)
        {
            Chart.ReplaceNote(_newNotes[i], _oldNotes[i]);
        }
        ChartBuilder.SelectedNotes = _oldNotes;
    }

    // all the new notes will have the same cop id
    public override string ToString() => $"Set cop ID to {_newNotes[0].CopId} on " +
                                         $"{_newNotes.Count} note(s)";

    /// <summary>
    /// Attempts to return a copy of a note with a new cop id. When converting non-cop notes to cop
    /// notes, only singles and holds will become cop notes. When converting cop notes to non-cop
    /// notes, both cop holds and cop mashes will become hold notes. Note flags are reset when
    /// converting between cop notes and non-cop notes.
    /// </summary>
    private static NoteBase GetNoteWithCopId(NoteBase note, int copId)
    {
        Trace.WriteLine($"{note.Type}");
        
        NoteBase newNote;
        if (copId == 0)
        {
            newNote = note.Type switch
            {
                NoteType.COP_SINGLE => new SingleNote
                {
                    Lane = note.Lane, Time = note.Time
                },
                NoteType.COP_HOLD or NoteType.COP_MASH => new HoldNote
                {
                    Lane = note.Lane, Time = note.Time, EndTime = note.EndTime
                },
                _ => note
            };
        }
        else
        {
            newNote = note.Type switch
            {
                NoteType.SINGLE => new CopNote(NoteType.COP_SINGLE, copId)
                {
                    Lane = note.Lane, Time = note.Time
                },
                NoteType.HOLD => new CopNote(NoteType.COP_HOLD, copId)
                {
                    Lane = note.Lane, Time = note.Time, EndTime = note.EndTime
                },
                NoteType.COP_SINGLE or NoteType.COP_HOLD or NoteType.COP_MASH =>
                    new CopNote(note.Type, copId)
                    {
                        Lane = note.Lane, Time = note.Time, EndTime = note.EndTime,
                        Flags = note.Flags
                    },
                _ => note
            };
        }
        
        return newNote;
    }
}

public class ReorderNotesCommand(List<(NoteBase, int)> indexedOldOrder, List<NoteBase> newOrder) :
    ICommand
{
    public string Name => "Reorder Notes";
    
    public bool UpdatesPriorityList => false;
    
    private readonly List<NoteBase> _oldOrder = indexedOldOrder.Select(i => i.Item1).ToList();
    private readonly List<(NoteBase, int)> _indexedNewOrder =
        newOrder.Select((note, i) => (note, i)).ToList();

    // prevents a crash caused by modifying the ui during an event
    private bool _isFirstRun = true;
    
    public void Execute()
    {
        Chart.SetNoteOrder(newOrder);
        Trace.WriteLine(string.Join(',', _indexedNewOrder.Select(n => n.Item1.Lane)));
        if (!_isFirstRun)
        {
            App.MainWindowViewModel.UpdatePriorityListEntries(_indexedNewOrder);
        }
        else
        {
            _isFirstRun = false;
        }
    }
    
    public void Undo()
    {
        Chart.SetNoteOrder(_oldOrder);
        App.MainWindowViewModel.UpdatePriorityListEntries(indexedOldOrder);
        Trace.WriteLine(string.Join(',', indexedOldOrder.Select(n => n.Item1.Lane)));
    }
    
    public override string ToString() =>
        $"Reorder {_oldOrder.Count} note(s) to order " +
        $"[{string.Join(',', _indexedNewOrder.Select(n => n.Item1.Lane))}]";
}

public class NudgeNotesCommand(List<(NoteBase, int, int)> nudges) : ICommand
{
    public string Name => "Nudge Notes";
    
    public bool UpdatesPriorityList => true;
    
    public void Execute()
    {
        foreach (var nudge in nudges)
        {
            nudge.Item1.Time += nudge.Item2;
            if (nudge.Item1.Type is NoteType.UNANIMATED_EVENT_GROUP)
            {
                foreach (var e in ((UnanimatedEventGroup)nudge.Item1).Events)
                {
                    e.Time += nudge.Item2;
                    e.EndTime += nudge.Item2;
                }
                ((UnanimatedEventGroup)nudge.Item1).UpdateEndTime();
            }
            else if (!nudge.Item1.Instant)
            {
                nudge.Item1.EndTime += nudge.Item3;
            }
        }
        App.MainWindowViewModel.UpdatePriorityListEntries(Chart.GetNotesAtCurrentTime());
    }
    
    public void Undo()
    {
        foreach (var nudge in nudges)
        {
            nudge.Item1.Time -= nudge.Item2;
            if (nudge.Item1.Type is NoteType.UNANIMATED_EVENT_GROUP)
            {
                foreach (var e in ((UnanimatedEventGroup)nudge.Item1).Events)
                {
                    e.Time -= nudge.Item2;
                    e.EndTime -= nudge.Item2;
                }
                ((UnanimatedEventGroup)nudge.Item1).UpdateEndTime();
            }
            else if (!nudge.Item1.Instant)
            {
                nudge.Item1.EndTime -= nudge.Item3;
            }
        }
        App.MainWindowViewModel.UpdatePriorityListEntries(Chart.GetNotesAtCurrentTime());
    }
    
    public override string ToString() => $"Nudge {nudges.Count} note(s) by {nudges[0].Item2} ms";
}

public class UpdateMarkerCommand(long time, int type) : ICommand
{
    public string Name => "Update Marker";
    
    public bool UpdatesPriorityList => true;

    public void Execute()
    {
        Chart.AddOrUpdateMarker(time, type == 0, type == 1, type == 2);
    }

    public void Undo()
    {
        // this stays the same because AddOrUpdateMarker toggles colors rather than setting them
        Chart.AddOrUpdateMarker(time, type == 0, type == 1, type == 2);
    }
    
    public override string ToString() => $"Update marker at {time} (color {type})";
}