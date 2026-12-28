using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection.Metadata.Ecma335;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia.Threading;
using CSCore;
using CSCore.Codecs;
using CSCore.SoundOut;
using UNBUGGABLE.Audio;
using UNBUGGABLE.ConfigParser;
using UNBUGGABLE.Input;
using UNBUGGABLE.Notes;
using UNBUGGABLE.Notes.UnanimatedEvents;
using UNBUGGABLE.Views;
using DirectSoundOut = CSCore.SoundOut.DirectSoundOut;
using Path = System.IO.Path;
using PlaybackState = CSCore.SoundOut.PlaybackState;

namespace UNBUGGABLE;

/// <summary>
/// Which slot the chart appears in in-game. The difficulty slot is part of the chart file name, but
/// UNBEATABLE sometimes uses different names internally:
/// <ul>
///     <li><c>BEGINNER</c>: "beginner"</li>
///     <li><c>NORMAL</c>: "easy"</li>
///     <li><c>HARD</c>: "normal"</li>
///     <li><c>EXPERT</c>: "hard"</li>
///     <li><c>UNBEATABLE</c>: "unbeatable"</li>
///     <li><c>STAR</c>: "star"</li>
/// </ul>
/// <br></br>
/// <b>Note:</b> The file name is always the same for star charts; the display name of the
/// difficulty is separate and set in the chart metadata.
/// </summary>
public enum DifficultySlot
{
    BEGINNER,
    NORMAL,
    HARD,
    EXPERT,
    UNBEATABLE,
    STAR
}

public class ChartDebugInfo
{
    public required bool SongLoaded;
    public required bool Playing;
    public required long MediaPlayerTime;
    public required PlaybackState MediaPlayerState;
    public required double ChartTime;
    public required double PlaySpeed;
    public required List<long> JumpTargets;
}

/// <summary>
/// Controls saving, loading, notes, and audio playback for a chart.
/// </summary>
public static partial class Chart
{
    /// <summary>
    /// A large named label.
    /// </summary>
    public class Label(long time, string text)
    {
        public long Time { get; set; } = time;
        public string Text => text;
    }
    
    public class MetadataContainer
    {
        public class UnanimatedConfigContainer
        {
            public bool Enabled = false;
            public bool ShowBackgroundVideo = false;
            public bool DisableMouseMovement = false;
            public Stage DefaultStage = Stage.RESET;
            public CountdownConfigEvent CountdownConfig = new();
        }
        
        public string SongName = "";
        public string ArtistName = "";
        public string CoverArtistName = "";
        public string CharterName = "";
        public string FlavorText = "";
        public DifficultySlot DifficultySlot = DifficultySlot.BEGINNER;
        // this is supposed to only be used for star charts but using it for other difficulty slots
        // doesn't break the game, so have fun :)
        public string DifficultyName = "Beginner";
        public int DifficultyLevel = 0;
        public long ChartOffset = 0;
        public long PreviewStartTime = 0;
        public UnanimatedConfigContainer UnanimatedConfig = new();

        public override string ToString()
        {
            return $"""
                    - Song name: {SongName}
                    - Artist name: {ArtistName}
                    - Cover artist name: {CoverArtistName}
                    - Charter name: {CharterName}
                    - Flavor text: {FlavorText}
                    - Difficulty slot: {DifficultySlot}
                    - Difficulty name: {DifficultyName}
                    - Difficulty level: {DifficultyLevel}
                    - Offset: {ChartOffset} ms
                    - Preview start time: {PreviewStartTime} s
                    - Unanimated:
                        - Enabled: {UnanimatedConfig.Enabled}
                        - Show background video: {UnanimatedConfig.ShowBackgroundVideo}
                        - Default stage: {UnanimatedConfig.DefaultStage.DisplayName()}
                    """;
        }
    }

    public class TagJson
    {
        [JsonPropertyName("Level")]
        public int DifficultyLevel { get; set; }

        [JsonPropertyName("FlavorText")]
        public string FlavorText { get; set; } = "";
        
        [JsonPropertyName("CoverArt")]
        public string CoverArtistName { get; set; } = "";
    }
    
    public static ChartDebugInfo DebugInfo => new()
    {
        Playing = Playing,
        SongLoaded = SongLoaded,
        MediaPlayerTime = _chartSongSource != null ?
            (long)_chartSongSource.GetPosition().TotalMilliseconds : -1,
        MediaPlayerState = _soundOut?.PlaybackState ?? PlaybackState.Stopped,
        ChartTime = CurrentTimeRaw,
        PlaySpeed = PlaySpeed,
        JumpTargets = _jumpTargets,
    };

    private static List<NoteBase> _notes = [];
    /// <summary>
    /// All notes in the chart, including markers and UNANIMATED events.
    /// </summary>
    public static ReadOnlyCollection<NoteBase> Notes => _notes.AsReadOnly();

    /// <summary>
    /// All notes that become actual in-game notes. This list doesn't contain markers (which are
    /// only used by UNBUGGABLE) or UNANIMATED events (which go in the <c>Events</c> section
    /// of the chart file).
    /// </summary>
    public static ReadOnlyCollection<NoteBase> RealNotes =>
        _notes.Where(n => n is not MarkerNote and not UnanimatedEventGroup).ToList().AsReadOnly();
    
    public static ReadOnlyCollection<NoteBase> MarkerNotes =>
        _notes.Where(n => n is MarkerNote).ToList().AsReadOnly();

    public static ReadOnlyCollection<NoteBase> UnanimatedEvents =>
        _notes.Where(n => n is UnanimatedEventGroup).ToList().AsReadOnly();
    
    private static List<BpmRegion> _bpmRegions = [];
    public static ReadOnlyCollection<BpmRegion> BpmRegions => _bpmRegions.AsReadOnly();
    
    private static List<Label> _labels = [];
    public static ReadOnlyCollection<Label> Labels => _labels.AsReadOnly();
    
    private static MetadataContainer _metadata = new();
    public static MetadataContainer Metadata
    {
        get => _metadata;
        set
        {
            // technically the chart can only be saved if it has a difficulty slot, but the way the
            // enum is set up makes it impossible to not have one
            var canSave = (_metadata.SongName != "" && _metadata.ArtistName != "" &&
                           _metadata.CharterName != "");
            App.MainWindowViewModel.CanSave = canSave;

            // charts can't be autosaved unless they've been saved with their current file name at
            // least once (or were loaded from a chart file and the metadata hasn't changed)
            _canAutosave = false;

            if (_metadata.ChartOffset != value.ChartOffset)
            {
                var delta = value.ChartOffset - _metadata.ChartOffset;
                
                if (_bpmRegions.Count != 0)
                {
                    // foreach (var region in _bpmRegions)
                    // {
                    //     region.StartTime -= delta;
                    // }
                    
                    RebuildSnapLineSets();
                }

                if (_labels.Count != 0)
                {
                    foreach (var label in _labels)
                    {
                        label.Time += delta;
                    }
                }
                
                _jumpTargetsOutOfDate = true;
            }

            var transferBreakpoint = (_metadata.ChartOffset != value.ChartOffset);
            var prevBreakpoint = ChartBuilder.ChartBuilder.BreakpointTime;
            if (transferBreakpoint)
            {
                ChartBuilder.ChartBuilder.TryRemoveBreakpoint(false);
            }
            
            _metadata = value;
            
            if (transferBreakpoint)
            {
                ChartBuilder.ChartBuilder.SetBreakpoint(prevBreakpoint, false);
            }
            
            Metadata.UnanimatedConfig.CountdownConfig = value.UnanimatedConfig.CountdownConfig;
            
            UpdateWindowTitle();
        }
    }

    public static string AudioFileName = "";
    public static int BeatSnap = 1;

    public static string ChartFolderName { get; private set; } = "";
    public static string ChartFileName { get; private set; } = "";
    
    public static long Length =>
        _chartSongSource != null ? (long)_chartSongSource.GetLength().TotalMilliseconds : -1;

    public static long AdjustedOffset =>
        Metadata.ChartOffset + Config.Settings.HardChartOffset;
    
    public static bool IsSaving { get; private set; }

    public static bool UnsavedChanges { get; set; }

    private static double _currentTimeRaw = 0;
    public static double CurrentTimeRaw
    {
        get => _currentTimeRaw;
        private set
        {
            _currentTimeRaw = value;
            
            foreach (var region in _bpmRegions)
            {
                if (CurrentTimeRaw >= region.StartTime && CurrentTimeRaw <= region.EndTime)
                {
                    App.MainWindowViewModel.SongBpmText = region.Bpm.ToString("0.00");
                }
            }
            
            App.MainWindowViewModel.LastLabelText =
                Labels.LastOrDefault(l => l.Time <= CurrentTime + AdjustedOffset)?.Text ?? "";

            if (!Playing)
            {
                App.MainWindowViewModel.UpdatePriorityListEntries(GetNotesAtCurrentTime());
            }
        }
    }
    public static long CurrentTime => (long)Math.Round(CurrentTimeRaw);

    private static bool _songLoaded = false;
    public static bool SongLoaded
    {
        get => _songLoaded;
        private set
        {
            _songLoaded = value;
            App.MainWindowViewModel.SongLoaded = value;
            App.MainWindowViewModel.EditorUiEnabled = true;
        }
    }
    
    private static int _songVolume = 100;
    public static int SongVolume
    {
        get => _songVolume;
        set
        {
            _songVolume = value;
            if (_soundOut != null)
            {
                _soundOut.Volume = value / 100.0f;
            }
        }
    }
    
    private static int _sfxVolume = 100;
    public static int SfxVolume
    {
        get => _sfxVolume;
        set
        {
            _sfxVolume = value;
            if (_hitSoundEngine != null)
            {
                _hitSoundEngine.Volume = value / 100.0f;
            }
        }
    }
    
    private static int _playSpeed = 100;
    public static int PlaySpeed
    {
        get => _playSpeed;
        set
        {
            _playSpeed = value;
            _chartSongSource?.SetPlaySpeed(value / 100.0f);
        }
    }

    public static bool Playing { get; private set; } = false;
    
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    private static ISoundOut? _soundOut;
    private static ChartSongSource? _chartSongSource;
    
    private static CachedSound? _hitSound;
    private static CachedAudioPlaybackEngine? _hitSoundEngine;
    
    // used for keeping track of the song's actual play position
    private static Stopwatch _stopwatch = null!;

    private static double _lastStopwatchTime = 0;
    
    private static int _beatSnapIndex = 0;
    private static List<int> _sortedBeatSnaps = [];
    
    // timestamps for where every line appears for every snap setting, updated whenever bpm regions
    // change
    private static readonly Dictionary<int, List<long>> SnapLineSets = new();
    private static List<long> _currentSnapLineSet = [];
    private static int _currentSnapLineSetIndex = 0;
    
    // for debugging
    private static string _lastVlcConsoleOutput = "";
    
    private static bool _canAutosave = false;
    
    private static readonly JsonSerializerOptions MetadataJsonSerializerOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static List<long> _jumpTargets = [];
    private static bool _jumpTargetsOutOfDate = true;
    
    [GeneratedRegex("^-?[0-9]+,[0-9]+.[0-9]+,[0-9]+,[0-9]+,[0-9]+,[0-9]+,[0-9]+,[0-9]+$")]
    private static partial Regex TimingPointRegex();

    [GeneratedRegex(@".*\[(.+)\].*")]
    private static partial Regex DifficultySlotRegex();

    /// <summary>
    /// Initializes everything. This must be called before any other methods are used!
    /// </summary>
    public static void Init()
    { 
        InitAudioEngine();
        
        _stopwatch = new Stopwatch();
        _stopwatch.Start();
    }

    public static void DisposeResources()
    {
        _soundOut?.Stop();
        _soundOut?.Dispose();
        _chartSongSource?.Dispose();
        _hitSoundEngine?.Dispose();
    }

    public static void ResetAudioEngine()
    {
        InitAudioEngine();
    }

    /// <summary>
    /// Prints the chart metadata to the logger.
    /// </summary>
    public static void LogMetadata()
    {
        Logger.Info("updated chart metadata:\r\n{0}", Metadata.ToString());
        if (App.MainWindowViewModel.CanSave)
        {
            UpdateSuggestedFileName();
            Logger.Info("chart file name: \"{0}\"", ChartFileName);
        }
    }
    
    /// <summary>
    /// Plays the song if it is paused, or pauses the song if it is playing.
    /// </summary>
    public static void PlayOrPauseSong()
    {
        if (SongLoaded)
        {
            if (Playing)
            {
                PauseSong();
            }
            else
            {
                PlaySong();
            }
        }
    }

    /// <summary>
    /// Sets beat snap to an index (not a value) in the beat snap list.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">If the index is out of range.</exception>
    public static void SetBeatSnapIndex(int index)
    {
        if (index < 0 || index >= Config.Settings.BeatSnaps.Count)
        {
            throw new ArgumentOutOfRangeException($"Beat snap index {index} out of range.");
        }
        
        _beatSnapIndex = index;
        BeatSnap = Config.Settings.BeatSnaps[_beatSnapIndex];
        App.MainWindow.BeatSnapText.Text = BeatSnap.ToString();
        _currentSnapLineSet = SnapLineSets[BeatSnap];
        
        Logger.Debug("beat snap changed to {0} (index {1})", BeatSnap, _beatSnapIndex);
        SetTimeToNearestSnap();
    }
    
    /// <summary>
    /// Goes to the next beat snap. Increasing past the last snap will wrap around to the first one.
    /// </summary>
    public static void IncreaseBeatSnap()
    {
        ++_beatSnapIndex;
        if (_beatSnapIndex >= Config.Settings.BeatSnaps.Count)
        {
            _beatSnapIndex = 0;
        }
        SetBeatSnapIndex(_beatSnapIndex);
    }
    
    /// <summary>
    /// Goes to the previous beat snap. Decreasing past the first snap will wrap around to the last
    /// one.
    /// </summary>
    public static void DecreaseBeatSnap()
    {
        --_beatSnapIndex;
        if (_beatSnapIndex < 0)
        {
            _beatSnapIndex = Config.Settings.BeatSnaps.Count - 1;
        }
        SetBeatSnapIndex(_beatSnapIndex);
    }

    /// <summary>
    /// Moves to the previous snap line. If the chart is at the first snap already, calling this
    /// does nothing.
    /// </summary>
    public static void MoveToPreviousSnap()
    {
        if (_currentSnapLineSetIndex < _currentSnapLineSet.Count - 1)
        {
            ++_currentSnapLineSetIndex;
            CurrentTimeRaw = _currentSnapLineSet[_currentSnapLineSetIndex];
        }
    }

    /// <summary>
    /// Moves to the next snap line. If the chart is at the last snap already, calling this does
    /// nothing.
    /// </summary>
    public static void MoveToNextSnap()
    {
        if (_currentSnapLineSetIndex > 0)
        {
            --_currentSnapLineSetIndex;
            CurrentTimeRaw = _currentSnapLineSet[_currentSnapLineSetIndex];
        }
    }

    public static long GetPreviousSnapTime() => _currentSnapLineSetIndex > 0
        ? _currentSnapLineSet[_currentSnapLineSetIndex - 1]
        : _currentSnapLineSet[0];

    public static long GetNextSnapTime() =>
        _currentSnapLineSetIndex < _currentSnapLineSet.Count - 1 ?
        _currentSnapLineSet[_currentSnapLineSetIndex + 1] : _currentSnapLineSet[^1];

    public static long GetSnapTimeWithinThreshold(long time, long threshold,
        bool searchAllSets = false)
    {
        long closest = -1;

        if (searchAllSets)
        {
            // start with the smallest snap values to minimize duplicates
            foreach (var i in _sortedBeatSnaps)
            {
                foreach (var snap in SnapLineSets[i])
                {
                    if (Math.Abs(snap - time) <= threshold)
                    {
                        closest = snap;
                    }
                    
                    if (snap > time)
                    {
                        break;
                    }
                }

                if (closest != -1)
                {
                    break;
                }
            }
        }
        else
        {
            foreach (var snap in _currentSnapLineSet)
            {
                if (Math.Abs(snap - time) <= threshold)
                {
                    closest = snap;
                }
            
                if (snap > time)
                {
                    break;
                }
            }
        }

        return closest;
    }
    
    /// <summary>
    /// Quick scrolls by a number of beats. Positive values go forward, negative values go back.
    /// </summary>
    public static void QuickScroll(int numBeats)
    {
        var lastSnapLineSet = _currentSnapLineSet;
        
        _currentSnapLineSet = SnapLineSets[1];
        SetTimeToNearestSnap();
        
        for (var i = 0; i < Math.Abs(numBeats); ++i)
        {
            if (numBeats > 0)
            {
                MoveToNextSnap();
            }
            else
            {
                MoveToPreviousSnap();
            }
        }
        
        _currentSnapLineSet = lastSnapLineSet;
        SetTimeToNearestSnap();
    }

    /// <summary>
    /// Moves to the next jump target if it exists. Jump targets contain more than just labels, but
    /// this method was created and named before the jump target system was added.
    /// </summary>
    public static void MoveToNextLabel()
    {
        if (_jumpTargetsOutOfDate)
        {
            RebuildJumpTargets();
            _jumpTargetsOutOfDate = false;
        }
        
        if (CurrentTimeRaw >= Length)
        {
            return;
        }
        
        // skip labels within the next snap - this may end up jumping past the next label (but that
        // shouldn't be an issue unless you have multiple labels within a single beat) but prevents
        // an infinite loop if the next label isn't quite on a snap line
        if (_jumpTargets.Any(t => t >= GetNextSnapTime()))
        {
            var time = _jumpTargets.Find(t => t >= GetNextSnapTime());
            CurrentTimeRaw = time;
        }
        else
        {
            CurrentTimeRaw = Length;
        }
        
        SetTimeToNearestSnap();
        App.MainWindowViewModel.UpdatePriorityListEntries();
    }
    
    /// <summary>
    /// Moves to the previous jump target if it exists. Jump targets contain more than just labels,
    /// but this method was created and named before the jump target system was added.
    /// </summary>
    public static void MoveToPreviousLabel()
    {
        if (_jumpTargetsOutOfDate)
        {
            RebuildJumpTargets();
            _jumpTargetsOutOfDate = false;
        }
        
        if (CurrentTimeRaw <= 0)
        {
            return;
        }
        
        // skip labels within the previous snap - this may end up jumping past the actual previous
        // label (but that shouldn't be an issue unless you have multiple labels within a single
        // beat) but prevents an infinite loop if the previous label isn't quite on a snap line
        if (_jumpTargets.Any(t => t <= GetPreviousSnapTime()))
        {
            var time = _jumpTargets.FindLast(t => t <= GetPreviousSnapTime());
            CurrentTimeRaw = time;
        }
        else
        {
            CurrentTimeRaw = 0;
        }
        
        SetTimeToNearestSnap();
        App.MainWindowViewModel.UpdatePriorityListEntries();
    }

    public static void MoveToBreakpoint()
    {
        if (ChartBuilder.ChartBuilder.BreakpointTime != -1000)
        {
            CurrentTimeRaw = ChartBuilder.ChartBuilder.BreakpointTime;
            SetTimeToNearestSnap();
        }
    }

    public static void MoveToTime(double time)
    {
        CurrentTimeRaw = time;
        SetTimeToNearestSnap();
    }

    /// <summary>
    /// Called once per tick, used to update chart time and play hit sounds.
    /// </summary>
    public static void PerTickUpdate()
    {
        if (SongLoaded && Playing)
        {
            var prevTime = CurrentTimeRaw;
            CurrentTimeRaw +=
                (_stopwatch.ElapsedMilliseconds - _lastStopwatchTime) * PlaySpeed / 100;
            _lastStopwatchTime = _stopwatch.ElapsedMilliseconds;
            
            if (CurrentTimeRaw + Metadata.ChartOffset >= 0 &&
                _soundOut?.PlaybackState != PlaybackState.Playing)
            {
                _chartSongSource?.SetPosition(
                    TimeSpan.FromMilliseconds(CurrentTimeRaw + Metadata.ChartOffset));
                _chartSongSource.Seek();
                _soundOut?.Play();

                // temporarily stop playback to sync up with the audio
                Playing = false;
                _chartSongSource.FireNextReadEvent = true;
                Logger.Debug("stopping playback to sync up with audio");
            }
            else
            {
                if (CurrentTimeRaw > Length)
                {
                    Playing = false;
                    CurrentTimeRaw = Length;
                }
            }

            var hitSoundRangeStart = prevTime - Config.Settings.HitSoundOffset;
            var hitSoundRangeEnd = CurrentTimeRaw - Config.Settings.HitSoundOffset;
            foreach (var note in Notes)
            {
                if (note.ShouldPlayHitSound(hitSoundRangeStart, hitSoundRangeEnd)
                    is { } offset)
                {
                    if (_hitSound != null)
                    {
                        // SfxEngine.Play(_hitSound, offset);
                        _hitSoundEngine?.Play(_hitSound, offset);
                    }
                    break;
                }
            }
        }
        else
        {
            _lastStopwatchTime = _stopwatch.ElapsedMilliseconds;
        }
    }
    
    /// <summary>
    /// Attempts to load a .wav or .mp3 file and create a new chart with empty metadata.
    /// </summary>
    public static bool TryCreateChartFromAudio(string path, out string errorMessage)
    {
        SongLoaded = false;
        _canAutosave = false;
        _jumpTargetsOutOfDate = true;
        
        if (!TryLoadAudioFile(path, out errorMessage))
        {
            ClearChart();
            UpdateWindowTitle();
            return false;
        }
        
        Logger.Info("Creating chart from audio file...");
        
        App.MainWindow.PlaySpeedSlider.Value = PlaySpeed;

        Metadata = new MetadataContainer();

        if (Config.Settings.UseAudioFileMetadata)
        {
            var tFile = TagLib.File.Create(path);
            Logger.Info("""
                        Audio metadata:
                            Title: {0}
                            Artist: {1}
                        """, tFile.Tag.Title, tFile.Tag.FirstPerformer);
        
            if (tFile.Tag.Title != "")
            {
                Metadata.SongName = tFile.Tag.Title;
            }

            if (tFile.Tag.FirstPerformer != "")
            {
                Metadata.ArtistName = tFile.Tag.FirstPerformer;
            }

            if (tFile.Tag.FirstPerformer != "")
            {
                Metadata.ArtistName = tFile.Tag.FirstPerformer;
            }
        }

        Metadata.CharterName = Config.Settings.DefaultCharterName;
        Metadata.DifficultySlot = Config.Settings.DefaultDifficulty switch
        {
            "beginner" => DifficultySlot.BEGINNER,
            "easy" => DifficultySlot.NORMAL,
            "normal" => DifficultySlot.HARD,
            "hard" => DifficultySlot.EXPERT,
            "unbeatable" => DifficultySlot.UNBEATABLE,
            _ => DifficultySlot.STAR
        };

        if (Metadata.DifficultySlot == DifficultySlot.STAR)
        {
            Metadata.DifficultyName = "Star";
        }
        
        _notes = [];
        _labels = [];
        ChartBuilder.ChartBuilder.ClearSelection();
        ChartBuilder.ChartBuilder.TryRemoveBreakpoint();
            
        _bpmRegions = [new BpmRegion(0, 60)];
        RebuildSnapLineSets();
        SetBeatSnapIndex(0);
        SetTimeToNearestSnap();

        NoteViewer.SetZoom(1.0);
        CurrentTimeRaw = 0;
        ChartFileName = "";
        ChartFolderName = Path.GetFileName(Path.GetDirectoryName(path));
        
        App.MainWindowViewModel.SongBpmText = _bpmRegions[0].Bpm.ToString("0.000");
        App.MainWindowViewModel.LastLabelText = "";
        App.MainWindowViewModel.PreviewStartTimeText = "n/a";
        App.MainWindowViewModel.PlaySpeed = 100;
        App.MainWindowViewModel.CanSave = false;

        SongLoaded = true;
        UnsavedChanges = false;
        UserData.LastOpenedChartFile = ""; 
        UpdateWindowTitle();
        
        errorMessage = "";
        return true;
    }

    /// <summary>
    /// Tries to load a chart file (either a standard .txt file from the official editor or an
    /// UNBUGGABLE .beat.txt file) and set up notes, markers, BPM changes, etc.
    /// </summary>
    /// <returns>
    /// Whether all data could be loaded, followed by an error message (or an empty string if there
    /// was no error).
    /// </returns>
    public static async Task<(bool, string)> TryLoadChartFile(string path)
    {
        SongLoaded = false;
        _canAutosave = false;
        _jumpTargetsOutOfDate = true;
        
        Logger.Info("Loading chart file \"{0}\"", path);
        if (!File.Exists(path))
        {
            Logger.Error("File not found.");
            return (false, "file not found");
        }
        
        
        var fullPath = Path.GetFullPath(path);
        var folderPath = fullPath[..fullPath.LastIndexOf(Path.DirectorySeparatorChar)];
        var lastFolder = folderPath[(folderPath.LastIndexOf(Path.DirectorySeparatorChar) + 1)..];
        
        var errorFileName =
            $"logs/_load_failure_[{lastFolder} - {Path.GetFileName(path)}].log";
        var errorFilePath = Path.Combine(Environment.CurrentDirectory, errorFileName);
        
        Logger.Debug(folderPath);
        var chartData = (await File.ReadAllTextAsync(path)).Split("\n");
        string? audioPath = null;
        (double, int, double, int)? lastEditorState = null;

        var hasGeneralData = false;
        var hasOfficialEditorData = false;
        var hasUnbuggableData = false;
        var hasMetadata = false;
        var hasEvents = false;
        var hasTimingPoints = false;
        var hasHitObjects = false;

        List<string> sectionErrors = [];
        List<string> generalErrors = [];
        List<string> officialEditorErrors = [];
        List<string> metadataErrors = [];
        List<string> eventErrors = [];
        List<string> timingPointErrors = [];
        List<string> hitObjectErrors = [];

        // preview start goes into the metadata but is in the general section of the chart file
        long previewStart = 0;
        
        _labels = [];
        _notes = [];
        ChartBuilder.ChartBuilder.ClearSelection();
        _bpmRegions = [];
        var success = true;
        for (var i = 0; i < chartData.Length; ++i)
        {
            var line = chartData[i].Trim();
            switch (line)
            {
                case "[General]":
                    if (hasGeneralData)
                    {
                        sectionErrors.Add("duplicate section [General]");
                        success = false;
                        break;
                    }
                    
                    Logger.Debug("Parsing general data...");
                    hasGeneralData = true;
                    if (!TryParseGeneralChartData(chartData, folderPath, ref i, out audioPath,
                                                  out previewStart, ref generalErrors))
                    {
                        Logger.Debug("general data parsing failed");
                        success = false;
                    }
                    break;
                case "[Editor]":
                    if (hasOfficialEditorData)
                    {
                        sectionErrors.Add("duplicate section [Editor]");
                        success = false;
                        break;
                    }
                    
                    Logger.Debug("Parsing official editor data...");
                    hasOfficialEditorData = true;
                    // unbuggable 0.14+ saves editor state and markers to the editor section to
                    // avoid issues with unanimated
                    if (!TryParseEditorData(chartData, ref i, out lastEditorState,
                                                    ref officialEditorErrors))
                    {
                        Logger.Debug("official editor data parsing failed");
                        success = false;
                    }
                    break;
                // this section is no longer used because it caused issues with unanimated, but it
                // still gets parsed for backwards compatability
                case "[UNBUGGABLE]":
                    if (hasUnbuggableData)
                    {
                        sectionErrors.Add("duplicate section [UNBUGGABLE]");
                        success = false;
                        break;
                    }
                    
                    Logger.Debug("Parsing UNBUGGABLE data...");
                    hasUnbuggableData = true;
                    if (!TryParseUnbuggableData(chartData, ref i, out lastEditorState))
                    {
                        Logger.Debug("UNBUGGABLE data parsing failed");
                        success = false;
                    }
                    break;
                case "[Metadata]":
                    if (hasMetadata)
                    {
                        sectionErrors.Add("duplicate section [Metadata]");
                        success = false;
                        break;
                    }
                    
                    Logger.Debug("Parsing metadata...");
                    hasMetadata = true;
                    if (!TryParseMetadata(chartData, ref i, ref metadataErrors))
                    {
                        Logger.Debug("metadata parsing failed");
                        success = false;
                    }

                    Metadata.PreviewStartTime = previewStart;
                    
                    // first check the entire filename to account for short filenames
                    var filename = Path.GetFileName(path);
                    filename = filename[..filename.IndexOf('.')];
                    switch (filename.ToLower())
                    {
                        case "beginner":
                            Metadata.DifficultySlot = DifficultySlot.BEGINNER;
                            break;
                        case "easy":
                            Metadata.DifficultySlot = DifficultySlot.NORMAL;
                            break;
                        case "normal":
                            Metadata.DifficultySlot = DifficultySlot.HARD;
                            break;
                        case "hard":
                            Metadata.DifficultySlot = DifficultySlot.EXPERT;
                            break;
                        case "unbeatable":
                            Metadata.DifficultySlot = DifficultySlot.UNBEATABLE;
                            break;
                        default:
                            // see??? do you see how easy it would be to make the official editor
                            // save star charts correctly??? why would you not do this???
                            Metadata.DifficultySlot =
                                DifficultySlotRegex().Match(path).Groups[1].Value.ToLower() switch
                                {
                                    "beginner" => DifficultySlot.BEGINNER,
                                    "easy" => DifficultySlot.NORMAL,
                                    "normal" => DifficultySlot.HARD,
                                    "hard" => DifficultySlot.EXPERT,
                                    "unbeatable" => DifficultySlot.UNBEATABLE,
                                    _ => DifficultySlot.STAR
                                };
                            break;
                    }
                    break;
                case "[Events]":
                    if (hasEvents)
                    {
                        sectionErrors.Add("duplicate section [Events]");
                        success = false;
                        break;
                    }
                    
                    Logger.Debug("Parsing events...");
                    hasEvents = true;
                    if (!TryParseEvents(chartData, ref i, ref eventErrors))
                    {
                        Logger.Debug("event parsing failed");
                        success = false;
                    }
                    break;
                case "[TimingPoints]":
                    if (hasTimingPoints)
                    {
                        sectionErrors.Add("duplicate section [TimingPoints]");
                        success = false;
                        break;
                    }
                    
                    Logger.Debug("Parsing timing points...");
                    hasTimingPoints = true;
                    if (!TryParseTimingPoints(chartData, ref i, ref timingPointErrors))
                    {
                        Logger.Debug("timing points parsing failed");
                        success = false;
                    }
                    break;
                case "[HitObjects]":
                    if (hasHitObjects)
                    {
                        sectionErrors.Add("duplicate section [HitObjects]");
                        success = false;
                        break;
                    }
                    
                    Logger.Debug("Parsing hit objects (notes)...");
                    hasHitObjects = true;
                    if (!TryParseHitObjects(chartData, ref i, ref hitObjectErrors))
                    {
                        Logger.Debug("hit objects parsing failed");
                        success = false;
                    }
                    break;
            }
        }

        if (!hasGeneralData)
        {
            sectionErrors.Add("[General] section not found");
            success = false;
        }

        if (!hasOfficialEditorData)
        {
            sectionErrors.Add("[Editor] section not found");
            success = false;
        }
        
        // no check for the unbuggable section because it doesn't exist in standard .txt charts

        if (!hasMetadata)
        {
            sectionErrors.Add("[Metadata] section not found");
            success = false;
        }
        
        // also no check for unanimated events because they're for modded charts and the official
        // editor doesn't support them

        if (!hasTimingPoints)
        {
            sectionErrors.Add("[TimingPoints] (bpm/tempo settings) section not found");
            success = false;
        }

        if (!hasHitObjects)
        {
            sectionErrors.Add("[HitObjects] (notes) section not found");
            success = false;
        }

        if (!success)
        {
            var errorMessageBuilder = new StringBuilder();
            if (sectionErrors.Count > 0)
            {
                var builder = new StringBuilder();
                foreach (var error in sectionErrors)
                {
                    builder.AppendLine(error);
                }
                errorMessageBuilder.AppendLine(builder.ToString());
                errorMessageBuilder.AppendLine();
            }
            
            if (generalErrors.Count > 0)
            {
                var builder = new StringBuilder();
                builder.AppendLine($"[General]: {generalErrors.Count} error(s)");
                foreach (var error in generalErrors)
                {
                    builder.AppendLine(error);
                }
                errorMessageBuilder.AppendLine(builder.ToString());
                errorMessageBuilder.AppendLine();
            }
            
            if (officialEditorErrors.Count > 0)
            {
                var builder = new StringBuilder();
                builder.AppendLine($"[Editor]: {officialEditorErrors.Count} error(s)");
                foreach (var error in officialEditorErrors)
                {
                    builder.AppendLine(error);
                }
                errorMessageBuilder.AppendLine(builder.ToString());
                errorMessageBuilder.AppendLine();
            }
            
            if (metadataErrors.Count > 0)
            {
                var builder = new StringBuilder();
                builder.AppendLine($"[Metadata]: {metadataErrors.Count} error(s)");
                foreach (var error in metadataErrors)
                {
                    builder.AppendLine(error);
                }
                errorMessageBuilder.AppendLine(builder.ToString());
                errorMessageBuilder.AppendLine();
            }
            
            if (eventErrors.Count > 0)
            {
                var builder = new StringBuilder();
                builder.AppendLine($"[Events]: {eventErrors.Count} error(s)");
                foreach (var error in eventErrors)
                {
                    builder.AppendLine(error);
                }
                errorMessageBuilder.AppendLine(builder.ToString());
                errorMessageBuilder.AppendLine();
            }
            
            if (timingPointErrors.Count > 0)
            {
                var builder = new StringBuilder();
                builder.AppendLine($"[TimingPoints]: {timingPointErrors.Count} error(s)");
                foreach (var error in timingPointErrors)
                {
                    builder.AppendLine(error);
                }
                errorMessageBuilder.AppendLine(builder.ToString());
                errorMessageBuilder.AppendLine();
            }
            
            if (hitObjectErrors.Count > 0)
            {
                var builder = new StringBuilder();
                builder.AppendLine($"[HitObjects]: {hitObjectErrors.Count} error(s)");
                foreach (var error in hitObjectErrors)
                {
                    builder.AppendLine(error);
                }
                errorMessageBuilder.AppendLine(builder.ToString());
                errorMessageBuilder.AppendLine();
            }
            
            await File.WriteAllTextAsync(errorFilePath, errorMessageBuilder.ToString());

            ClearChart();
            UpdateWindowTitle();
            return (false, $"Error(s) occurred while loading chart file. See {errorFileName} for " +
                           $"a detailed error list.");
        }

        // check for an alternate audio format
        if (TryLoadAudioFile(audioPath, out var errorMessage))
        {
            LogMetadata();
            
            RebuildSnapLineSets();
            SetBeatSnapIndex(0);
            UpdateSuggestedFileName();
            ChartFolderName = Directory.GetParent(path)?.Name ?? "";
            SongLoaded = true;
            UnsavedChanges = false;
            UserData.LastOpenedChartFile = path;

            Metadata.PreviewStartTime = previewStart;

            // last editor state never makes the load fail (and the data for it may not even exist)
            if (lastEditorState != null)
            {
                var time = lastEditorState.Value.Item1;
                var beatSnap = lastEditorState.Value.Item2;
                var zoom = lastEditorState.Value.Item3;
                ChartBuilder.ChartBuilder.SetCopId(lastEditorState.Value.Item4);

                if (time >= 0 && time <= Length)
                {
                    CurrentTimeRaw = time;
                }

                Logger.Debug(
                    $"Restoring last editor state: {time} ms, snap {beatSnap}, {zoom}x zoom");
                for (var i = 0; i < Config.Settings.BeatSnaps.Count; ++i)
                {
                    if (beatSnap == Config.Settings.BeatSnaps[i])
                    {
                        SetBeatSnapIndex(i);
                        break;
                    }
                }

                if (zoom >= Config.Settings.MinZoom && zoom <= Config.Settings.MaxZoom)
                {
                    NoteViewer.SetZoom(zoom);
                }
            }
            // clear the editor state from the last file that was open
            else
            {
                CurrentTimeRaw = 0;
                SetBeatSnapIndex(0);
                NoteViewer.SetZoom(1);
            }
            
            // apply offset to unanimated events -- this can't be done when parsing them because the
            // offset is in the timing points which come after events in the chart file
            foreach (var e in UnanimatedEvents)
            {
                e.Time -= Metadata.ChartOffset;
                e.EndTime -= Metadata.ChartOffset;
                if (e is UnanimatedEventGroup group)
                {
                    foreach (var grouped in group.Events)
                    {
                        grouped.Time -= Metadata.ChartOffset;
                        grouped.EndTime -= Metadata.ChartOffset;
                    }
                    group.UpdateEndTime();
                }
            }
            
            App.MainWindowViewModel.PreviewStartTimeText =
                TimeSpan.FromSeconds(Metadata.PreviewStartTime).ToString(@"mm\:ss\.fff");

            var difficultySlotName = _metadata.DifficultySlot switch
            {
                DifficultySlot.BEGINNER => "Beginner",
                DifficultySlot.NORMAL => "Normal",
                DifficultySlot.HARD => "Hard",
                DifficultySlot.EXPERT => "Expert",
                DifficultySlot.UNBEATABLE => "UNBEATABLE",
                _ => "Star"
            };
            App.MainWindowViewModel.DifficultyText = $"{difficultySlotName} " +
                                                     $"{_metadata.DifficultyLevel}";
            App.MainWindowViewModel.CanSave = (_metadata.SongName != "" &&
                                               _metadata.ArtistName != "" &&
                                               _metadata.CharterName != "");
            
            ChartBuilder.ChartBuilder.CheckExistingBreakpoint();
            SetTimeToNearestSnap();
            _canAutosave = true;
            
            UpdateWindowTitle();
            
            Logger.Info("Chart loaded successfully.");
            return (true, "");
        }
        
        await File.WriteAllTextAsync(errorFilePath, $"Audio loading error {errorMessage}");
        
        ClearChart();
        UpdateWindowTitle();
        return (false, errorFileName);
    }

    /// <summary>
    /// Saves the chart to a .beat.txt with extra UNBUGGABLE data.
    /// </summary>
    public static async Task<bool> SaveToBeatPath(string path, bool isManualSave = true)
    {
        ChartBuilder.ChartBuilder.ClearLanePlacements();
        InputManager.ResetInputStates();
        IsSaving = true;

        var builder = new StringBuilder();
        await using var writer = new StringWriter(builder);
        writer.NewLine = "\r\n";

        // write a BOM manually because i can't get Utf8Encoding to do it automatically. i spent
        // two weeks thinking that unanimated didn't work on my system because of THREE BYTES.
        await writer.WriteAsync("\xfeff");
        
        Logger.Info("saving chart to \"{0}\"", path);
        await writer.WriteLineAsync($"// Output from NPC's UNBUGGABLE editor v{App.Version}");
        await writer.WriteLineAsync("// based on output from TaroNuke's unity editor");
        
        Logger.Debug("writing general chart data");
        await writer.WriteLineAsync("");
        await WriteGeneralChartData(writer);
        
        Logger.Debug("writing official editor data");
        await writer.WriteLineAsync("");
        await WriteOfficialEditorData(writer);
        
        Logger.Debug("writing unbuggable data");
        await writer.WriteLineAsync("");
        await WriteUnbuggableData(writer);

        Logger.Debug("writing metadata");   
        await writer.WriteLineAsync("");
        await WriteMetadata(writer);
        
        // difficulty is a holdover from osu and does nothing in unbeatable
        await writer.WriteLineAsync("");
        await writer.WriteLineAsync("[Difficulty]");
        await writer.WriteLineAsync("");
        
        // events are only used by unanimated
        if (Metadata.UnanimatedConfig.Enabled)
        {
            Logger.Debug("writing unanimated events");
            await WriteEvents(writer);
            await writer.WriteLineAsync("");
        }
        else
        {
            await writer.WriteLineAsync("[Events]");
            await writer.WriteLineAsync("");
        }

        Logger.Debug("writing timing points");
        await WriteTimingPoints(writer);
        
        Logger.Debug("writing hit objects");
        await WriteHitObjects(writer, false);
        
        UserData.LastOpenedChartFile = path;
        UnsavedChanges = false;

        Logger.Info("Chart saved successfully.");
        if (isManualSave)
        {
            _canAutosave = true;
        }
        
        await File.WriteAllTextAsync(path, builder.ToString());
        IsSaving = false;
        return true;
    }
    
    /// <summary>
    /// Saves the chart to a standard .txt file.
    /// </summary>
    public static async Task<bool> SaveToStandardPath(string path, bool isManualSave = true)
    {
        ChartBuilder.ChartBuilder.ClearLanePlacements();
        InputManager.ResetInputStates();
        IsSaving = true;
        
        var builder = new StringBuilder();
        await using var writer = new StringWriter(builder);
        writer.NewLine = "\r\n";
        
        await writer.WriteAsync("\xfeff");
        
        Logger.Info("saving chart to \"{0}\"", path);
        await writer.WriteLineAsync("// Output from NPC's UNBUGGABLE editor");
        await writer.WriteLineAsync("// based on TaroNuke's unity editor");
        
        Logger.Debug("writing general chart data");
        await writer.WriteLineAsync("");
        await WriteGeneralChartData(writer);
        
        Logger.Debug("writing official editor data");
        await writer.WriteLineAsync("");
        await WriteOfficialEditorData(writer);

        Logger.Debug("writing metadata");   
        await writer.WriteLineAsync("");
        await WriteMetadata(writer);
        
        // difficulty is a holdover from osu and does nothing in unbeatable
        await writer.WriteLineAsync("");
        await writer.WriteLineAsync("[Difficulty]");
        await writer.WriteLineAsync("");
        
        // events are only used by unanimated
        if (Metadata.UnanimatedConfig.Enabled)
        {
            Logger.Debug("writing unanimated events");
            await WriteEvents(writer);
            await writer.WriteLineAsync("");
        }
        else
        {
            await writer.WriteLineAsync("[Events]");
            await writer.WriteLineAsync("");
        }

        Logger.Debug("writing timing points");
        await WriteTimingPoints(writer);
        
        Logger.Debug("writing hit objects");
        await WriteHitObjects(writer, false);
        
        UserData.LastOpenedChartFile = path;
        UnsavedChanges = false;

        Logger.Info("Chart saved successfully.");
        if (isManualSave)
        {
            _canAutosave = true;
        }

        await File.WriteAllTextAsync(path, builder.ToString());
        IsSaving = false;
        return true;
    }

    /// <summary>
    /// Returns the timestamps (in milliseconds) of every single full beat in some range, along with
    /// their beat number.
    /// </summary>
    public static IEnumerable<(double, int)> GetBeatTimesInRange(double start, double end)
    {
        start = Math.Max(start, 0);
        end = Math.Min(end, Length);
        for (var i = 0; i < SnapLineSets[1].Count; ++i)
        {
            var beatTime = SnapLineSets[1][i];
            if (beatTime >= start && beatTime <= end)
            {
                yield return (beatTime, i);
            }
        }
    }
    
    /// <summary>
    /// Returns every timestamp (in milliseconds) in some range that can be snapped to.
    /// </summary>
    public static IEnumerable<double> GetSnapTimesInRange(double start, double end)
    {
        start = Math.Max(start, 0);
        end = Math.Min(end, Length);
        foreach (var beatTime in _currentSnapLineSet) 
        {
            if (beatTime >= start && beatTime <= end)
            {
                yield return beatTime;
            }
        }
    }

    /// <summary>
    /// Adds a marker to the chart if one doesn't already exist at that time. This is only used
    /// during chart file loading.
    /// </summary>
    public static void TryAddMarker(long time)
    {
        var marker = MarkerNotes.FirstOrDefault(n => n.Time == time);
        if (marker == null)
        {
            AddNote(new MarkerNote(time)
            {
                Color1 = true,
                Color2 = false,
                Color3 = false
            });
        }
    }

    /// <summary>
    /// Returns a list of every non-marker note that exists at a timestamp (in milliseconds). List
    /// elements are formatted as <c>(note, index in the main note list)</c>.
    /// </summary>
    public static List<(NoteBase, int)> GetNotesAtTime(long time, bool includeUnanimated = false)
    {
        List<(NoteBase, int)> notes = [];
        foreach (NoteBase note in RealNotes)
        {
            if (note.Time == time && (note.Type != NoteType.UNANIMATED_EVENT_GROUP ||
                                      includeUnanimated))
            {
                notes.Add((note, RealNotes.IndexOf(note)));
            }
            else if (note.Time > time)
            {
                break;
            }
        }
        return notes;
    }
    
    public static List<(NoteBase, int)> GetNotesAtCurrentTime(bool includeUnanimated = false) =>
        GetNotesAtTime(CurrentTime, includeUnanimated);

    /// <summary>
    /// Returns a list of every non-marker, non-instant note that ends at a timestamp
    /// (in milliseconds). List elements are formatted as <c>(note, index in the main note
    /// list)</c>.
    /// </summary>
    public static List<(NoteBase, int)> GetNoteEndsAtTime(long time)
    {
        List<(NoteBase, int)> notes = [];
        foreach (NoteBase note in RealNotes)
        {
            if (!note.Instant && note.EndTime == time)
            {
                notes.Add((note, RealNotes.IndexOf(note)));
            }
        }

        return notes;
    }
    
    /// <summary>
    /// Returns the note in a specific lane at a specific time, or null if it doesn't exist.
    /// </summary>
    public static NoteBase? GetNote(long time, NoteLane lane, long maxDistance = 0)
        => _notes.FirstOrDefault(n => Math.Abs(n.Time - time) <= maxDistance && n.Lane == lane);
    
    /// <summary>
    /// Returns the (non-instant) note in a specific lane that <i>ends</i> at a specific time, or
    /// null if it doesn't exist.
    /// <param name="includeInstant">
    ///     If true, an instant note placed at that time will also be returned.
    /// </param>
    /// </summary>
    public static NoteBase? GetNoteFromEnd(long time, NoteLane lane, long maxDistance = 0,
        bool includeInstant = false) =>
        _notes.FirstOrDefault(n => n.Lane == lane &&
                                   ((!n.Instant && Math.Abs(n.EndTime - time) <= maxDistance) ||
                                   (includeInstant && n.Instant && Math.Abs(n.Time - time)
                                       <= maxDistance)));

    /// <summary>
    /// Returns the note before another note, or null if it doesn't exist.
    /// </summary>
    public static NoteBase? GetPreviousNote(NoteBase note)
    {
        var index = RealNotes.IndexOf(note);
        return index > 0 ? RealNotes[index - 1] : null;
    }
    
    /// <summary>
    /// Returns the note after another note, or null if it doesn't exist.
    /// </summary>
    public static NoteBase? GetNextNote(NoteBase note)
    {
        var index = RealNotes.IndexOf(note);
        return index < RealNotes.Count - 1 ? RealNotes[index + 1] : null;
    }
    
    public static int GetNoteIndex(NoteBase note) => Notes.IndexOf(note);

    /// <summary>
    /// Returns all the notes between a start and end time.
    /// </summary>
    /// <param name="lanes">
    ///     Restricts the region to notes only in certain lanes. Omit this to get notes in every
    ///     lane, except for markers.
    /// </param>
    /// <returns></returns>
    public static List<NoteBase> GetNoteRegion(double start, double end,
        List<NoteLane>? lanes = null)
    {
        lanes ??= [
            NoteLane.TOP, NoteLane.BOTTOM, NoteLane.CENTER, NoteLane.CAMERA, NoteLane.UNANIMATED];
        return _notes.Where(n => n.Time >= start && n.Time <= end && lanes.Contains(n.Lane))
                     .ToList();
    }
    
    public static NoteBase? GetLastNoteBeforeTime(long time) =>
        RealNotes.LastOrDefault(n => n.Time <= time);
    
    public static NoteBase? GetLastNoteBeforeTime(long time, NoteLane lane) =>
        RealNotes.LastOrDefault(n => n.Time <= time && n.Lane == lane);
    
    public static NoteBase? GetLastNoteBeforeTime(long time, List<NoteLane> lanes) =>
        RealNotes.LastOrDefault(n => n.Time <= time && lanes.Contains(n.Lane));

    public static NoteBase? GetFirstNoteAfterTime(long time) =>
        RealNotes.FirstOrDefault(n => n.Time >= time);
    
    public static NoteBase? GetFirstNoteAfterTime(long time, NoteLane lane) =>
        RealNotes.FirstOrDefault(n => n.Time >= time && n.Lane == lane);
    
    public static NoteBase? GetFirstNoteAfterTime(long time, List<NoteLane> lanes) =>
        RealNotes.FirstOrDefault(n => n.Time >= time && lanes.Contains(n.Lane));

    /// <summary>
    /// Adds a note. If one or more notes already exist at that timestamp, the new note will be
    /// placed in the note list after the existing notes.
    /// </summary>
    public static void AddNote(NoteBase note)
    {
        if (_notes.Count == 0 || _notes[^1].Time <= note.Time)
        {
            _notes.Add(note);
        }
        else if (_notes[0].Time > note.Time)
        {
            _notes.Insert(0, note);
        }
        else
        {
            var i = _notes.FindIndex(x => x.Time > note.Time);
            _notes.Insert(i, note);
        }
        
        App.MainWindowViewModel.UpdatePriorityListEntries(GetNotesAtCurrentTime());
        UnsavedChanges = true;
        _jumpTargetsOutOfDate = true;
    }

    public static void RemoveNote(NoteBase note)
    {
        _notes.Remove(note);
        App.MainWindowViewModel.UpdatePriorityListEntries(GetNotesAtCurrentTime());
        UnsavedChanges = true;
        _jumpTargetsOutOfDate = true;
    }
    
    /// <summary>
    /// Replaces a note, preserving placement priority.
    /// </summary>
    public static void ReplaceNote(NoteBase oldNote, NoteBase newNote)
    {
        _notes[_notes.IndexOf(oldNote)] = newNote;
        App.MainWindowViewModel.UpdatePriorityListEntries(GetNotesAtCurrentTime());
        UnsavedChanges = true;
        _jumpTargetsOutOfDate = true;
    }

    /// <summary>
    /// Sets the order of a set of notes in the note list.
    /// </summary>
    public static void SetNoteOrder(List<NoteBase> notes)
    {
        List<int> indices = [];
        foreach (var note in notes)
        {
            indices.Add(_notes.IndexOf(note));
        }

        indices.Sort();
        for (var i = 0; i < notes.Count; ++i)
        {
            _notes[indices[i]] = notes[i];
        }
        
        UnsavedChanges = true;
        _jumpTargetsOutOfDate = true;
    }

    /// <summary>
    /// Changes the color(s) of a marker. If no marker exists at that time, a new marker will be
    /// created. If a marker does exist but all colors are removed from it, that marker is removed
    /// entirely.
    /// </summary>
    public static void AddOrUpdateMarker(long time, bool color1, bool color2, bool color3)
    {
        var existing = MarkerNotes.FirstOrDefault(n => n.Time == time);
        if (existing != null)
        {
            var m = (MarkerNote)existing;
            if (color1)
            {
                m.Color1 = !m.Color1;
            }
            else if (color2)
            {
                m.Color2 = !m.Color2;
            }
            else if (color3)
            {
                m.Color3 = !m.Color3;
            }

            if (m is { Color1: false, Color2: false, Color3: false })
            {
                RemoveNote(existing);
                UnsavedChanges = true;
                _jumpTargetsOutOfDate = true;
            }
        }
        else
        {
            AddNote(new MarkerNote(time)
            {
                Color1 = color1,
                Color2 = color2,
                Color3 = color3
            });
            UnsavedChanges = true;
            _jumpTargetsOutOfDate = true;
        }
    }

    /// <summary>
    /// Returns the label at a specific time, or null if it doesn't exist.
    /// </summary>
    public static Label? GetLabel(long time) =>
        _labels.FirstOrDefault(x => x.Time == time + Metadata.ChartOffset);
    
    public static void AddLabel(Label label)
    {
        if (_labels.Count == 0 || _labels[^1].Time <= label.Time)
        {
            _labels.Add(label);
        }
        else if (_labels[0].Time > label.Time)
        {
            _labels.Insert(0, label);
        }
        else
        {
            _labels.Insert(_labels.FindIndex(x => x.Time > label.Time), label);
        }
        
        UnsavedChanges = true;
        _jumpTargetsOutOfDate = true;
        App.MainWindowViewModel.LastLabelText =
            Labels.LastOrDefault(l => l.Time <= CurrentTime + AdjustedOffset)?.Text ?? "";
    }

    public static void RemoveLabel(Label label)
    {
        _labels.Remove(label);
        UnsavedChanges = true;
        _jumpTargetsOutOfDate = true;
        App.MainWindowViewModel.LastLabelText =
            Labels.LastOrDefault(l => l.Time <= CurrentTime + AdjustedOffset)?.Text ?? "";
    }

    /// <summary>
    /// Returns the BPM region that starts at a specific time, or null if it doesn't exist.
    /// </summary>
    public static BpmRegion? GetBpmRegion(long time)
    {
        foreach (var region in _bpmRegions)
        {
            if (region.StartTime == time)
            {
                return region;
            }
            
            if (region.StartTime > time)
            {
                return null;
            }
        }

        return null;
    }

    public static void AddBpmRegion(BpmRegion region)
    {
        if (_bpmRegions[0].StartTime > region.StartTime)
        {
            _bpmRegions.Insert(0, region);
            region.Next = _bpmRegions[1];
            _bpmRegions[1].Previous = region;
        }
        else if (_bpmRegions[^1].StartTime < region.StartTime)
        {
            _bpmRegions.Add(region);
            _bpmRegions[^2].Next = region;
            region.Previous = _bpmRegions[^2];
        }
        else
        {
            for (var i = 0; i < _bpmRegions.Count; ++i)
            {
                if (_bpmRegions[i].StartTime < region.StartTime &&
                    _bpmRegions[i + 1].StartTime > region.StartTime)
                {
                    _bpmRegions.Insert(i + 1, region);
                    region.Next = _bpmRegions[i + 2];
                    _bpmRegions[i + 2].Previous = region;

                    _bpmRegions[i].Next = region;
                    region.Previous = _bpmRegions[i];
                    break;
                }
            }
        }
        
        RebuildSnapLineSets();
        UnsavedChanges = true;
        _jumpTargetsOutOfDate = true;
    }

    public static void RemoveBpmRegion(BpmRegion region)
    {
        if (region.Next != null)
        {
            region.Next.Previous = region.Previous;
        }

        if (region.Previous != null)
        {
            region.Previous.Next = region.Next;
        }

        _bpmRegions.Remove(region);
        RebuildSnapLineSets();
        UnsavedChanges = true;
    }

    public static void EditBpmRegion(BpmRegion region, double newBpm)
    {
        if (newBpm <= 0)
        {
            throw new InvalidOperationException("Bpm must be positive");
        }
        
        region.Bpm = newBpm;
        RebuildSnapLineSets();
        UnsavedChanges = true;
    }

    /// <summary>
    /// Recalculates where every snap line is for every bpm setting. This must be called any time
    /// that a BPM region changes.
    /// </summary>
    public static void RebuildSnapLineSets()
    {
        _sortedBeatSnaps = Config.Settings.BeatSnaps.OrderByDescending(x => x).ToList();
        foreach (var snapValue in _sortedBeatSnaps)
        {
            List<long> snapLineSet = [0];
            double time = 0;
            var bpmRegion = _bpmRegions[0];
            while (bpmRegion != null)
            {
                var nextTime = time + (bpmRegion.MsPerBeat / snapValue);
                if (nextTime >= bpmRegion.EndTime)
                {
                    if (bpmRegion.Next == null)
                    {
                        break;
                    }
                        
                    var snapFractionBeforeRegion =
                        (bpmRegion.EndTime - time) / (bpmRegion.MsPerBeat / snapValue);
                    var snapFractionAfterRegion = 1 - snapFractionBeforeRegion;
                    nextTime = (bpmRegion.EndTime +
                                     bpmRegion.Next.MsPerBeat / snapValue *
                                     snapFractionAfterRegion);
                    
                    bpmRegion = bpmRegion.Next;
                }
                
                time = nextTime;
                snapLineSet.Add((long)Math.Round(time));
            }
            SnapLineSets[snapValue] = snapLineSet;
        }
        
        _currentSnapLineSet = SnapLineSets[BeatSnap];
        SetTimeToNearestSnap();
    }

    /// <summary>
    /// Recalculates every timestamp that label jumping can send you to.
    /// </summary>
    public static void RebuildJumpTargets()
    {
        _jumpTargets = [];
        if (Config.Settings.JumpTargets.Contains("labels"))
        {
            _jumpTargets.AddRange(_labels.Select(l => l.Time - Metadata.ChartOffset));
        }

        if (Config.Settings.JumpTargets.Contains("bpmChanges"))
        {
            _jumpTargets.AddRange(_bpmRegions.Select(r => r.StartTime));
        }

        if (Config.Settings.JumpTargets.Contains("firstNote") && RealNotes.Count > 0)
        {
            _jumpTargets.Add(RealNotes[0].Time);
        }
        
        if (Config.Settings.JumpTargets.Contains("lastNote") && RealNotes.Count > 0)
        {
            _jumpTargets.Add(RealNotes[^1].Time);
        }

        if (Config.Settings.JumpTargets.Contains("secondLastNote") && RealNotes.Count > 1)
        {
            _jumpTargets.Add(RealNotes[^2].Time);
        }
        
        if (Config.Settings.JumpTargets.Contains("firstMarker") && MarkerNotes.Count > 0)
        {
            _jumpTargets.Add(MarkerNotes[0].Time);
        }
        
        if (Config.Settings.JumpTargets.Contains("lastMarker") && MarkerNotes.Count > 0)
        {
            _jumpTargets.Add(MarkerNotes[^1].Time);
        }

        if (Config.Settings.JumpTargets.Contains("breakpoint") &&
            ChartBuilder.ChartBuilder.BreakpointTime != -1000)
        {
            _jumpTargets.Add(ChartBuilder.ChartBuilder.BreakpointTime);
        }
        
        _jumpTargets = _jumpTargets.Distinct().ToList();
        _jumpTargets.Sort();

        // var builder = new StringBuilder("jump targets:\r\n");
        // foreach (var target in _jumpTargets)
        // {
        //     await writer.WriteLineAsync(target.ToString());
        // }
        // Logger.Debug(builder.ToString());
    }

    public static async Task TryAutosave()
    {
        Logger.Info("Attempting to autosave chart...");
        if (!_canAutosave)
        {
            Logger.Warn("Autosave failed: Chart state is invalid.");
            return;
        }
        
        bool successful;
        if (UserData.LastOpenedChartFile.EndsWith(".beat.txt"))
        {
            successful = await SaveToBeatPath(UserData.LastOpenedChartFile + ".auto", false);
        }
        else
        {
            successful = await SaveToStandardPath(UserData.LastOpenedChartFile + ".auto", false);
        }

        if (successful)
        {
            Logger.Info("Autosave complete!");
        
            // reset the last opened file so we don't continuously add ".auto" to the end
            UserData.LastOpenedChartFile = UserData.LastOpenedChartFile.Replace(".auto", "");

            App.MainWindowViewModel.ShowEventIndicator(
                $"Autosaved to {Path.GetFileName(UserData.LastOpenedChartFile)}.auto");
        }
        else
        {
            Logger.Warn("Autosave failed.");
        }
    }
    
    /// <summary>
    /// Parses metadata and updates the suggested filename (without extension) for the chart,
    /// accounting for Unicode characters and brackets/parentheses.
    /// </summary>
    public static void UpdateSuggestedFileName()
    {
        // difficulty slots have different internal names for some reason
        var difficultyName = Metadata.DifficultySlot switch
        {
            DifficultySlot.BEGINNER => "Beginner",
            DifficultySlot.NORMAL => "Easy",
            DifficultySlot.HARD => "Normal",
            DifficultySlot.EXPERT => "Hard",
            DifficultySlot.UNBEATABLE => "UNBEATABLE",
            _ => "Star"
        };

        if (Config.Settings.ShortFileNames)
        {
            ChartFileName = difficultyName.ToLower();
        }
        else
        {
            ChartFileName =
                $"{SanitizeString(Metadata.ArtistName)} - {SanitizeString(Metadata.SongName)} " +
                $"({SanitizeString(Metadata.CharterName)}) [{SanitizeString(difficultyName)}]";
        }
    }

    private static void InitAudioEngine()
    {
        _hitSoundEngine?.Dispose();
        _hitSoundEngine = new CachedAudioPlaybackEngine();
        
        try
        {
            _hitSound = new CachedSound(
                Path.Combine(Environment.CurrentDirectory, "Assets/hitSound.wav"));
        }
        catch (Exception e)
        {
            if (e is FileNotFoundException or DirectoryNotFoundException)
            {
                _hitSound = null;
                Logger.Warn(
                    "Hit sound (Assets/hitSound.wav) not found. Hit sounds are disabled.");
            }
            else
            {
                throw;
            }
        }
        
        // this is set here because user data loading sets the sfx volume *before* the audio engine
        // gets initialized
        _hitSoundEngine.Volume = _sfxVolume / 100.0f;
    }

    private static void SoundOut_OnStopped(object? sender, PlaybackStoppedEventArgs e)
    {
        Dispatcher.UIThread.InvokeAsync(PauseSong);
    }

    private static void ClearChart()
    {
        ChartBuilder.ChartBuilder.ClearSelection();
        ChartBuilder.ChartBuilder.TryRemoveBreakpoint(false);
        
        Metadata = new MetadataContainer();
        _notes = [];
        _labels = [];
            
        _bpmRegions = [];
        _beatSnapIndex = 0;
        _currentSnapLineSet = [];
        SnapLineSets.Clear();

        NoteViewer.SetZoom(1.0);
        CurrentTimeRaw = 0;
        ChartFileName = "";
        ChartFolderName = "";
        
        App.MainWindowViewModel.SongBpmText = "";
        App.MainWindowViewModel.LastLabelText = "";
        App.MainWindowViewModel.PlaySpeed = 100;
        App.MainWindowViewModel.CanSave = false;

        SongLoaded = false;
        UnsavedChanges = false;
    }

    private static void PlaySong()
    {
        if (CurrentTimeRaw + AdjustedOffset >= Length)
        {
            return;
        }
        
        App.MainWindowViewModel.EditorUiEnabled = false;
        InputManager.ResetInputStates();
        App.MainWindowViewModel.ClearPriorityListEntries();
        
        if (CurrentTimeRaw + Metadata.ChartOffset >= 0 &&
            CurrentTimeRaw + Metadata.ChartOffset < Length)
        {
            _chartSongSource.SetPosition(
                TimeSpan.FromMilliseconds(CurrentTimeRaw + Metadata.ChartOffset));
            _chartSongSource.Seek();
            _soundOut?.Play();

            // instead of starting playback immediately, we delay until the buffer is empty to
            // prevent desync
            _chartSongSource.FireNextReadEvent = true;
            _soundOut.Volume = 0; // silence what's left in the buffer
            
            Logger.Debug("waiting for buffer to empty");
        }
        // if the song time is < 0 (because of offset) then immediately start playback and let the
        // tick update handle it
        else
        {
            Playing = true;
        }
    }
    
    private static void PauseSong()
    {
        Logger.Debug("pausing song");
        
        App.MainWindowViewModel.EditorUiEnabled = true;
        InputManager.ResetInputStates();
        
        Playing = false;
        _soundOut?.Pause();
        SetTimeToNearestSnap();
    }

    private static void UpdateWindowTitle()
    {
        if (Metadata.SongName != "" && Metadata.ArtistName != "")
        {
            var difficultySlotName = Metadata.DifficultySlot switch
            {
                DifficultySlot.BEGINNER => "Beginner",
                DifficultySlot.NORMAL => "Normal",
                DifficultySlot.HARD => "Hard",
                DifficultySlot.EXPERT => "Expert",
                DifficultySlot.UNBEATABLE => "UNBEATABLE",
                _ => "Star"
            };
            App.MainWindow.Title = $"{_metadata.ArtistName} — {_metadata.SongName} " +
                                   $"({difficultySlotName}) — UNBUGGABLE";
        }
        else
        {
            App.MainWindow.Title = "UNBUGGABLE";
        }
    }

    private static string SanitizeString(string str)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var pattern = "[" + Regex.Escape(new string(invalid)) + @"]";
        return Regex.Replace(str, pattern, "_").Replace("(", "_").Replace(")", "_")
                    .Replace("[", "_").Replace("]", "_");
    }
    
    private static bool TryLoadAudioFile(string path, out string errorMessage)
    {
        try
        {
            if (!File.Exists(path))
            {
                Logger.Error("Could not load audio file \"{0}\": File not found.", path);
                errorMessage = $"Could not load audio file \"{path}\": File not found.";
                return false;
            }
            AudioFileName = Path.GetFileName(path);

            _chartSongSource?.Dispose();
            var waveSource =
                CodecFactory.Instance.GetCodec(path)
                            .ToSampleSource()
                            .AppendSource(
                                x => new ChartSongSource(x, Config.Settings.AudioBufferSize),
                                out _chartSongSource)
                            .ToWaveSource();
            _chartSongSource.ReadEvent += (_, _) =>
            {
                Logger.Debug("starting playback");
                _soundOut.Volume = _songVolume / 100.0f;
                Playing = true;
            };
            
            _soundOut?.Dispose();
            _soundOut = new DirectSoundOut();
            _soundOut.Initialize(waveSource);
            _soundOut.Stopped += SoundOut_OnStopped;
        }
        catch (Exception e)
        {
            Logger.Error("Could not load audio file \"{0}\": {1}", path, e.Message);
            errorMessage = $"Could not load audio file \"{path}\": {e.Message}";
            return false;
        }
        
        errorMessage = "";
        return true;
    }

    private static void SetTimeToNearestSnap()
    {
        if (CurrentTimeRaw <= _currentSnapLineSet[0])
        {
            CurrentTimeRaw = _currentSnapLineSet[0];
            return;
        }
        
        for (var i = 0; i < _currentSnapLineSet.Count - 1; ++i)
        {
            var currentSnap = _currentSnapLineSet[i];
            var nextSnap = _currentSnapLineSet[i + 1];
            if (CurrentTimeRaw >= currentSnap && CurrentTimeRaw <= nextSnap)
            {
                if (Math.Abs(CurrentTimeRaw - currentSnap) <
                    Math.Abs(CurrentTimeRaw - nextSnap))
                {
                    CurrentTimeRaw = currentSnap;
                    _currentSnapLineSetIndex = i;
                }
                else
                {
                    CurrentTimeRaw = nextSnap;
                    _currentSnapLineSetIndex = i + 1;
                }
                return;
            }
        }
        
        CurrentTimeRaw = _currentSnapLineSet[^1];
        _currentSnapLineSetIndex = _currentSnapLineSet.Count - 1;
    }

    private static bool TryParseGeneralChartData(string[] lines, string folderPath, ref int i,
        out string? audioPath, out long previewStart, ref List<string> errors)
    {
        previewStart = 0;
        audioPath = null;
        
        var foundAudioPath = false;
        ++i;
        for (; i < lines.Length; ++i)
        {
            if (lines[i].StartsWith("AudioFilename:"))
            {
                AudioFileName = lines[i]["AudioFilename: ".Length..].Trim();
                audioPath = Path.GetFullPath($"{folderPath}/{AudioFileName}");
                Logger.Debug("Audio file path: {0}", audioPath);
                foundAudioPath = true;
            }
            else if (lines[i].StartsWith("PreviewTime:"))
            {
                // preview start isn't worth throwing an error for
                if (long.TryParse(lines[i]["PreviewTime: ".Length..].Trim(), out var ps))
                {
                    previewStart = ps;
                    Logger.Debug("Preview start: {0}", previewStart);
                }
            }
            else if (string.IsNullOrWhiteSpace(lines[i]))
            {
                break;
            }
        }

        if (!foundAudioPath)
        {
            errors.Add("No audio file path");
        }
        
        return foundAudioPath;
    }

    private static bool TryParseEditorData(string[] lines, ref int i,
        out (double, int, double, int)? lastEditorState, ref List<string> errors)
    {
        lastEditorState = null;
        
        ++i;
        for (; i < lines.Length; ++i)
        {
            if (lines[i].StartsWith("BookmarksPlus:"))
            {
                Logger.Debug("Parsing labels...");
                var labelData = lines[i]["BookmarksPlus: ".Length..].Trim().Split(',');
                foreach (var label in labelData)
                {
                    var split = label.Split('`');
                    if (split.Length != 2)
                    {
                        break;
                    }
                    if (long.TryParse(split[0], out var time))
                    {
                        _labels.Add(new Label(time, split[1]));
                    }
                    else
                    {
                        errors.Add($"Invalid label \"{label}\"");
                    }
                }
            }
            else if (lines[i].StartsWith("UNBUGGABLE:"))

            {
                var split = lines[i]["UNBUGGABLE: ".Length..].Trim().Split('|');
                if (split.Length != 2)
                {
                    Logger.Warn("Nonfatal load error: Invalid UNBUGGABLE data");
                }
                else
                {
                    var editorState = split[0].Split(',');
                    if (editorState.Length is 3 or 4 &&
                        double.TryParse(editorState[0], out var time) &&
                        int.TryParse(editorState[1], out var beatSnap) &&
                        double.TryParse(editorState[2], out var zoom))
                    {
                        if (editorState.Length == 3)
                        {
                            lastEditorState = (time, beatSnap, zoom, 0);
                        }
                        else if (int.TryParse(editorState[3], out var copId))
                        {
                            lastEditorState = (time, beatSnap, zoom, copId);
                        }
                    }
                    else
                    {
                        Logger.Warn("Nonfatal load error: Invalid last editor state \"{0}\"",
                                    split[0]);
                    }

                    TryParseMarkerLine(split[1]);
                }
            }
            // the "Bookmarks" line just stores the timestamps of every label without their text
            else if (string.IsNullOrWhiteSpace(lines[i]))
            {
                break;
            }
        }
        
        return errors.Count == 0;
    }
    
    private static bool TryParseUnbuggableData(string[] lines, ref int i,
        out (double, int, double, int)? lastEditorState)
    {
        lastEditorState = null;

        ++i;
        for (; i < lines.Length; ++i)
        {
            if (lines[i].StartsWith("LastEditorState:"))
            {
                var split = lines[i]["LastEditorState:".Length..].Trim().Split(',');
                
                // check for length 3 and 4 because older versions of UNBUGGABLE don't save the
                // current cop id as part of the editor state
                if (split.Length is 3 or 4 && double.TryParse(split[0], out var time) &&
                    int.TryParse(split[1], out var beatSnap) &&
                    double.TryParse(split[2], out var zoom))
                {
                    if (split.Length == 3)
                    {
                        lastEditorState = (time, beatSnap, zoom, 0);
                    }
                    else if (int.TryParse(split[3], out var copId))
                    {
                        lastEditorState = (time, beatSnap, zoom, copId);
                    }
                }
                else
                {
                    Logger.Warn($"Nonfatal load error: Invalid LastEditorState \"{lines[i]}\"");
                }
            }
            else if (lines[i].StartsWith("Markers:"))
            {
                ++i;
                // markers are saved across multiple lines (20 markers / line) because a single line
                // would be hundreds of characters long
                for (; i < lines.Length - 1; ++i)
                {
                    if (lines[i] == "" || lines[i] == "\r" || lines[i] == "\n" ||
                        lines[i] == "\r\n")
                    {
                        --i;
                        break;
                    }
                    
                    TryParseMarkerLine(lines[i]);
                }
                Logger.Debug("Loaded {0} markers", MarkerNotes.Count);
            }
            else if (!lines[i].StartsWith("//"))
            {
                break;
            }
        }

        // unbuggable data isn't required for the chart to work, so it never causes a parse error
        return true;
    }

    private static void TryParseMarkerLine(string line)
    {
        var markerData = line.Trim().Split(',');
        foreach (var marker in markerData)
        {
            var split = marker.Split('`');
            if (split.Length != 2)
            {
                Logger.Warn($"Nonfatal load error: Invalid marker string \"{marker}\"");
            }
            if (long.TryParse(split[0], out var time))
            {
                // for compatibility with pre 0.13 charts with 1-color markers
                var color1 = false;
                var color2 = false;
                var color3 = false;
                if (split[1].Length == 1)
                {
                    switch (split[1])
                    {
                        case "0":
                            color1 = true;
                            break;
                        case "1":
                            color2 = true;
                            break;
                        case "2":
                            color3 = true;
                            break;
                    }
                }
                else if (split[1].Length == 3)
                {
                    color1 = split[1][0] == '1';
                    color2 = split[1][1] == '1';
                    color3 = split[1][2] == '1';
                }
                else
                {
                    Logger.Warn($"Nonfatal load error: Invalid marker string " +
                                $"\"{marker}\"");
                }
                
                AddOrUpdateMarker(time, color1, color2, color3);
            }
            else
            {
                break;
            }
        }
    }
    
    private static bool TryParseMetadata(string[] lines, ref int i, ref List<string> errors)
    {
        _metadata = new MetadataContainer();
        
        var hasTitle = false;
        var hasArtist = false;
        var hasCharterName = false;
        var hasDifficulty = false;
        var hasLevelTag = false;
        var hasFlavorTextTag = false;
        var hasCoverArtistTag = false;
        
        ++i;
        for (; i < lines.Length; ++i)
        {
            var line = lines[i].Trim();
            if (line.StartsWith("TitleUnicode:"))
            {
                _metadata.SongName = line["TitleUnicode:".Length..].Trim();
                Logger.Debug("Song name: {0}", _metadata.SongName);
                hasTitle = true;
            }
            else if (line.StartsWith("ArtistUnicode:"))
            {
                _metadata.ArtistName = line["ArtistUnicode:".Length..].Trim();
                Logger.Debug("Artist name: {0}", _metadata.ArtistName);
                hasArtist = true;
            }
            else if (line.StartsWith("Creator:"))
            {
                _metadata.CharterName = line["Creator:".Length..].Trim();
                Logger.Debug("Charter name: {0}", _metadata.CharterName);
                hasCharterName = true;
            }
            else if (line.StartsWith("Version:"))
            {
                // the version is only used for the in-game difficulty name; difficulty slot is
                // determined by the filename
                _metadata.DifficultyName = line["Version:".Length..].Trim();
                Logger.Debug("Difficulty name: \"{0}\"", _metadata.DifficultyName);
                hasDifficulty = true;
            }
            else if (line.StartsWith("Tags:"))
            {
                try
                {
                    // there's actually a chance that this fails on charts created by the official
                    // editor -- it doesn't do any input validation when saving the tags, so if you
                    // put a double quote somewhere it'll happily save it as invalid json
                    var tags = JsonSerializer.Deserialize<TagJson>(line["Tags:".Length..].Trim());
                    _metadata.DifficultyLevel = tags.DifficultyLevel;
                    _metadata.FlavorText = Utils.UnescapeString(tags.FlavorText);
                    _metadata.CoverArtistName = Utils.UnescapeString(tags.CoverArtistName);
                    hasLevelTag = true;
                    hasFlavorTextTag = true;
                    hasCoverArtistTag = true;
                }
                catch (JsonException e)
                {
                    errors.Add($"Could not parse tags: {e.Message}\r\n" +
                               $"If you loaded this chart from the official editor, make sure " +
                               $"you don't have any double quotes (\") in the flavor text or " +
                               $"cover artist name.");
                }
            }
            // i have no idea what the difference between Title/Artist and
            // TitleUnicode/ArtistUnicode is, but AFAIK they are always the same
            else if (string.IsNullOrWhiteSpace(line))
            {
                break;
            }
        }

        if (!hasTitle || !hasArtist || !hasCharterName || !hasDifficulty || !hasLevelTag ||
            !hasFlavorTextTag || !hasCoverArtistTag)
        {
            List<string> errorMessages = [];
            if (!hasTitle)
            {
                errorMessages.Add("Title");
            }

            if (!hasArtist)
            {
                errorMessages.Add("Artist");
            }

            if (!hasCharterName)
            {
                errorMessages.Add("Charter DisplayName");
            }

            if (!hasDifficulty)
            {
                errorMessages.Add("Difficulty name (uses the Version field)");
            }

            if (!hasLevelTag)
            {
                errorMessages.Add("Difficulty level (in the Tags object)");
            }
            
            if (!hasFlavorTextTag)
            {
                errorMessages.Add("Flavor text (in the Tags object)");
            }

            if (!hasCoverArtistTag)
            {
                errorMessages.Add("Cover artist (in the Tags object)");
            }

            errors.Add("Chart is missing one or more required metadata fields (or their values " +
                       $"were invalid): {string.Join(", ", errorMessages)}");
            return false;
        }
        return true;
    }

    private static bool TryParseEvents(string[] lines, ref int i, ref List<string> errors)
    {
        ++i;
        
        // erik's editor (and only erik's editor) adds this to the top of the events section for
        // some reason
        if (lines[i].Trim() == "0,0,\"cover.png\",0,0")
        {
            ++i;
        }
        
        // the UNANIMATED category is special and used for setup
        for (; i < lines.Length; ++i)
        {
            if (lines[i].StartsWith("UNANIMATED"))
            {
                if (lines[i].Contains("Enable"))
                {
                    Metadata.UnanimatedConfig.Enabled = true;
                }
                else if (lines[i].Contains("ShowBackgroundVideo"))
                {
                    Metadata.UnanimatedConfig.ShowBackgroundVideo = true;
                }
                else if (lines[i].Contains("DisableMouseMovement"))
                {
                    Metadata.UnanimatedConfig.DisableMouseMovement = true;
                }
                else if (lines[i].Contains("DefaultStageScene"))
                {
                    // the default stage is always at the end of the setup event
                    var stageName = lines[i].Split(":")[lines[i].Split(":").Length - 1].Trim();
                    var foundStage = false;
                    foreach (var stage in Enum.GetValues<Stage>())
                    {
                        if (stage.InternalName() == stageName)
                        {
                            Metadata.UnanimatedConfig.DefaultStage = stage;
                            foundStage = true;
                            Logger.Debug("default stage: {0}", stageName);
                            break;
                        }
                    }

                    if (!foundStage)
                    {
                        errors.Add($"Invalid default stage: \"{stageName}\"");
                        Logger.Debug("invalid default stage: \"{0}\"", stageName);
                    }
                }
                else if (lines[i].Contains("DisableCountdown"))
                {
                    Metadata.UnanimatedConfig.CountdownConfig.CountdownMode = CountdownMode.NONE;
                }
                else if (lines[i].Contains("CustomCountdown"))
                {
                    var countdownConfig = new CountdownConfigEvent
                    {
                        CountdownMode = CountdownMode.CUSTOM
                    };
                    
                    // custom countdown is more complicated and requires actual event parsing stuff
                    var eventParams = lines[i].Split(',')[lines[i].Split(',').Length - 1]
                                              .Split(':');
                    try
                    {
                        countdownConfig.EndTime = long.Parse(eventParams[1].Trim());
                        countdownConfig.LeadInTime = long.Parse(eventParams[2].Trim());
                        countdownConfig.Bpm = double.Parse(eventParams[3].Trim());
                        var beatNumberStrings = eventParams[4].Split(new [] { '|', ';' });
                        foreach (var beatNumberString in beatNumberStrings)
                        {
                            countdownConfig.BeatNumbers.Add(int.Parse(beatNumberString.Trim()));
                        }
                    }
                    catch (Exception e)
                    {
                        errors.Add($"Could not parse custom countdown: \"{e.Message}\"");
                        Logger.Debug("could not parse custom countdown: \"{0}\"", e.Message);
                    }
                }
            }
            else
            {
                break;
            }
        }

        if (!Metadata.UnanimatedConfig.Enabled)
        {
            return true;
        }

        return UnanimatedEventBase.ParseEventStrings(lines, ref i, ref errors);
    }
    
    private static bool TryParseTimingPoints(string[] lines, ref int i, ref List<string> errors)
    {
        _bpmRegions = [];
        ++i;
        for (; i < lines.Length; ++i)
        {
            var line = lines[i].Trim();
            if (line == "")
            {
                break;
            }
            
            if (TimingPointRegex().IsMatch(line))
            {
                // timing points have 8 numbers, but most of them are osu!-specific and UNBEATABLE
                // only uses the first two
                var numbers = line.Split(',').ToList();
                long regionStart;
                double msPerBeat;
                try
                {
                    regionStart = long.Parse(numbers[0]);
                    msPerBeat = double.Parse(numbers[1]);
                }
                catch (Exception e)
                {
                    errors.Add($"[line {i}] Could not parse timing point \"{line}\": {e.Message}");
                    continue;
                }
                
                // the start time of the first region determines chart offset
                if (_bpmRegions.Count == 0)
                {
                    _metadata.ChartOffset = regionStart;
                }

                _bpmRegions.Add(new BpmRegion(regionStart - _metadata.ChartOffset,
                                              60000 / msPerBeat));

                if (_bpmRegions.Count > 1)
                {
                    _bpmRegions[^2].Next = _bpmRegions[^1];
                    _bpmRegions[^1].Previous = _bpmRegions[^2];
                }
            }
            else if (!line.StartsWith("//"))
            {
                errors.Add($"[line {i}] Could not parse timing point \"{line}\": invalid format");
            }
        }

        if (_bpmRegions.Count == 0)
        {
            errors.Add("Chart has no timing points.");
            return false;
        }
        
        Logger.Debug("Chart has {0} BPM regions/timing points.", _bpmRegions.Count);
        return true;
    }

    private static bool TryParseHitObjects(string[] lines, ref int i, ref List<string> errors)
    {
        ++i;
        for (; i < lines.Length; ++i)
        {
            if (lines[i] == "" || lines[i] == "\r" || lines[i] == "\n" ||
                lines[i] == "\r\n")
            {
                break;
            }

            if (lines[i].StartsWith("//"))
            {
                continue;
            }
            
            var note = NoteBase.FromHitObjectString(lines[i].Trim(), out var noteErrorMessage);
            if (note != null)
            {
                // merge stacked camera notes into a single note with both flags
                if (RealNotes.Count > 0 && note.Type == NoteType.CAMERA_ZOOM)
                {
                    var prevNote = RealNotes[^1];
                    if (prevNote.Type == NoteType.CAMERA_SWAP && prevNote.Time == note.Time - 1)
                    {
                        prevNote.Flags.C = true;
                        prevNote.Flags.W = true;
                    }
                    else
                    {
                        AddNote(note);
                    }
                }
                else
                {
                    AddNote(note);
                }
            }
            else if (noteErrorMessage != "marker")
            {
                // keep going to catch every bad note
                errors.Add($"[line {i}] Could not parse note: {noteErrorMessage}");
            }
        }

        if (errors.Count > 0)
        {
            return false;
        }
        
        Logger.Debug("Chart has {0} notes.", _notes.Count);
        return true;
    }
    
    private static async Task WriteGeneralChartData(TextWriter writer)
    {
        await writer.WriteLineAsync("[General]");
        await writer.WriteLineAsync($"AudioFilename: {AudioFileName}");
        await writer.WriteLineAsync($"PreviewTime: {_metadata.PreviewStartTime}");
    }
    
    private static async Task WriteOfficialEditorData(TextWriter writer)
    {
        await writer.WriteLineAsync("[Editor]");
        if (_labels.Count == 0)
        {
            return;
        }
        
        List<string> bookmarks = [];
        List<string> bookmarksPlus = [];
        foreach (var label in _labels)
        {
            bookmarks.Add(label.Time.ToString());
            bookmarksPlus.Add($"{label.Time}`{label.Text}");
        }
        await writer.WriteLineAsync($"Bookmarks: {string.Join(",", bookmarks)}");
        await writer.WriteLineAsync($"BookmarksPlus: {string.Join(",", bookmarksPlus)}");
    }

    private static async Task WriteUnbuggableData(TextWriter writer)
    {
        await writer.WriteLineAsync("[UNBUGGABLE]");
        await writer.WriteLineAsync(
            $"LastEditorState:{CurrentTime},{BeatSnap},{NoteViewer.CurrentZoom}," +
            $"{ChartBuilder.ChartBuilder.CopId}");
        
        List<string> markerStrings = [];
        foreach (var marker in MarkerNotes)
        {
            var m = (MarkerNote)marker;
            var colorStatesString = (m.Color1 ? "1" : "0") +
                                    (m.Color2 ? "1" : "0") +
                                    (m.Color3 ? "1" : "0");
            markerStrings.Add($"{m.Time}`{colorStatesString}");
        }
        
        await writer.WriteLineAsync("Markers:");
        
        // wrap every 20 markers to keep lines from being obnoxiously long
        for (var i = 0; i < markerStrings.Count; i += 20)
        {
            await writer.WriteLineAsync(
                $"{string.Join(",", markerStrings.GetRange(
                                   i, Math.Min(20, markerStrings.Count - i)))}");
        }
    }
    
    private static async Task WriteMetadata(TextWriter writer)
    {
        await writer.WriteLineAsync("[Metadata]");
        await writer.WriteLineAsync($"Title:{Metadata.SongName}");
        await writer.WriteLineAsync($"TitleUnicode:{Metadata.SongName}");
        await writer.WriteLineAsync($"Artist:{Metadata.ArtistName}");
        await writer.WriteLineAsync($"ArtistUnicode:{Metadata.ArtistName}");
        await writer.WriteLineAsync($"Creator:{Metadata.CharterName}");
        await writer.WriteLineAsync($"Version:{Metadata.DifficultyName}");
        
        var tags = new JsonObject
        {
            {"Level", Metadata.DifficultyLevel},
            // i can't use Regex.Escape here because that escapes whitespace and a ton of other
            // characters that don't need to be escaped here
            {"FlavorText", Utils.EscapeString(Metadata.FlavorText)},
            {"CoverArt", Utils.EscapeString(Metadata.CoverArtistName)},
            {"SongLength", Length / 1000}
        };
        // this has to use its own serializer options because chart files don't load if the tag json
        // is pretty printed
        await writer.WriteLineAsync(
            $"Tags:{JsonSerializer.Serialize(tags, MetadataJsonSerializerOptions)}");
    }

    private static async Task WriteEvents(TextWriter writer)
    {
        await writer.WriteLineAsync("[Events]");
        await writer.WriteLineAsync("UNANIMATED,0,Enable");

        if (Metadata.UnanimatedConfig.ShowBackgroundVideo)
        {
            await writer.WriteLineAsync("UNANIMATED,0,ShowBackgroundVideo");
        }

        if (Metadata.UnanimatedConfig.DefaultStage != Stage.RESET)
        {
            await writer.WriteLineAsync(
                $"UNANIMATED,0,DefaultStageScene:" +
                $"{Metadata.UnanimatedConfig.DefaultStage.InternalName()}");
        }
        
        var countdownConfig = Metadata.UnanimatedConfig.CountdownConfig;
        if (countdownConfig.CountdownMode == CountdownMode.NONE)
        {
            await writer.WriteLineAsync("UNANIMATED,0,DisableCountdown");
        }
        else if (countdownConfig.CountdownMode == CountdownMode.CUSTOM)
        {
            var numberFormat = new NumberFormatInfo
            {
                NumberDecimalSeparator = "."
            };
            var beatLength = countdownConfig.Bpm != 0 ? 60000 / countdownConfig.Bpm :
                _bpmRegions[0].MsPerBeat;
            List<string> chunks = [
                countdownConfig.EndTime.ToString(),
                countdownConfig.LeadInTime.ToString(),
                beatLength.ToString(numberFormat),
                string.Join('|', countdownConfig.BeatNumbers)
            ];
            await writer.WriteLineAsync($"UNANIMATED,0,CustomCountdown:{string.Join(':', chunks)}");
        }

        if (Metadata.UnanimatedConfig.DisableMouseMovement)
        {
            await writer.WriteLineAsync("UNANIMATED,0,DisableMouseMovement");
        }

        foreach (var eventNote in UnanimatedEvents)
        {
            if (((UnanimatedEventGroup)eventNote).Events.Count > 0)
            {
                var eventString = ((UnanimatedEventGroup)eventNote).ToEventString();
                // a couple event types will return empty strings if their settings would do nothing
                // in-game
                if (eventString != "")
                {
                    await writer.WriteLineAsync(eventString);
                }
            }
        }
    }
    
    private static async Task WriteTimingPoints(TextWriter writer)
    {
        await writer.WriteLineAsync("[TimingPoints]");
        var numberFormat = new NumberFormatInfo
        {
            NumberDecimalSeparator = ".",
            // why does this use 9 decimal places???
            NumberDecimalDigits = 9
        };
        var lines = new StringBuilder();
        var first = true;
        foreach (var bpmRegion in _bpmRegions)
        {
            var time = bpmRegion.StartTime + _metadata.ChartOffset;
            var line = $"{time},{bpmRegion.MsPerBeat.ToString(numberFormat)}";
            // more osu stuff, presumably
            line += ",4,2,0,100,1" + (first ? ",0" : ",8");
            first = false;
            lines.AppendLine(line);
        }
        await writer.WriteLineAsync(lines.ToString());
    }
    
    private static async Task WriteHitObjects(TextWriter writer, bool isStandardFile)
    {
        await writer.WriteLineAsync("[HitObjects]");
        var isFirst = true;
        foreach (var note in _notes)
        {
            var str = note.ToHitObjectString(isFirst, isStandardFile);
            if (str != "")
            {
                await writer.WriteLineAsync(str);
            }
            isFirst = false;
        }
    }
}