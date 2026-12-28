using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Data;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

internal class StageAttribute : Attribute
{
    public string DisplayName { get; }
    public string InternalName { get; }
    public string RequiredDlc { get; }
    
    internal StageAttribute(string displayName, string internalName, string requiredDlc = "")
    {
        InternalName = internalName;
        DisplayName = displayName != "" ? displayName : internalName;
        RequiredDlc = requiredDlc;
    }
}

public static class Stages
{
    public static string DisplayName(this Stage s)
    {
        return GetAttr(s)?.DisplayName ?? Enum.GetName(s) ?? "";
    }
    
    public static string InternalName(this Stage s)
    {
        return GetAttr(s)?.InternalName ?? Enum.GetName(s) ?? "";
    }
    
    public static string RequiredDlc(this Stage s)
    {
        return GetAttr(s)?.RequiredDlc ?? "";
    }
    
    private static StageAttribute? GetAttr(Stage s)
    {
        var a = Attribute.GetCustomAttribute(ForValue(s),
                                             typeof(StageAttribute));
        return (StageAttribute?)a;
    }

    private static FieldInfo? ForValue(Stage s)
    {
        return typeof(Stage).GetField(Enum.GetName(typeof(Stage), s));
    }
}

public enum Stage
{
    [Stage("Reset", "Reset")] RESET,
    [Stage("Train Station", "TrainStationRhythm")] TRAIN_STATION,
    [Stage("Stadium (Past)", "StadiumPast")] STADIUM_PAST,
    [Stage("Stadium (Present)", "StadiumPresent")] STADIUM_PRESENT,
    [Stage("Dreamscape", "DreamReflection")] DREAM,
    [Stage("Prison Yard", "PrisonYard")] PRISON_YARD,
    [Stage("Train", "MovingTrain")] TRAIN,
    [Stage("Lighthouse Show", "Lighthouse")] LIGHTHOUSE,
    [Stage("City Hideout", "LoadingDockInterior")] LOADING_DOCK,
    [Stage("Recording Studio", "RecordingStudio")] RECORDING_STUDIO,
    [Stage("Overpass", "CityStreet")] CITY_STREET,
    [Stage("City Center", "CityCenter")] CITY_CENTER,
    [Stage("Underground Show", "RichPeopleConcert")] RICH_PEOPLE_CONCERT,
    [Stage("Alleyway Show", "AlleywayStage")] ALLEYWAY,
    [Stage("Warehouse Show", "WarehouseStage")] WAREHOUSE,
    [Stage("HARM HQ Lobby", "HARMLobby")] HARM_LOBBY,
    [Stage("Zero Moment Array", "HARMZeroMomentArray")] ZM_ARRAY,
    [Stage("Zero Moment Test Chamber", "HARMSforzandoArena")] ZM_TEST_CHAMBER,
    [Stage("Graveyard", "HARMGraveyard")] GRAVEYARD,
    // no straight roads collab
    [Stage("NSR", "NSR_Stage")] NSR,
    [Stage("Greenscreen", "GreenscreenRhythm")] GREENSCREEN,
    [Stage("Playback", "PlaybackStage")] PLAYBACK,
    // requires jamie paige dlc
    [Stage("Orchard", "BirdBrainRhythm", "Jamie Paige")] BIRDBRAIN,
    // also requires jamie page
    [Stage("Squared Circle", "WomenWrestlingRhythm", "Jamie Paige")] WOMEN_WRESTLING,
    // used by both noisz stages, enables fade-to-black and the alternate spike sprite
    [Stage("Noisz", "NOISZRhythm")] NOISZ,
    // used by proper rhythm (tutorial), black background and nothing else
    [Stage("Tutorial", "TutorialRhythm")] TUTORIAL,
    // used by waiting (lumena-tan remix), uses the train station stage and applies a filter
    [Stage("Train Station (Pixelated)", "TrainStationRhythmPixel")] TRAIN_STATION_PIXEL,
}

public class StageSelectorBoxItem(Stage stage)
{
    public readonly Stage Stage = stage;
    public string Name => stage.DisplayName();
}

public partial class ChangeStageEventDialog : UnanimatedEventBaseDialog
{
    public Stage NewStage { get; private set; }
    
    private readonly ObservableCollection<StageSelectorBoxItem> _stageSelectors = [];
    
    public ChangeStageEventDialog(Stage currentStage)
    {
        InitializeComponent();

        foreach (var stage in Enum.GetValues<Stage>())
        {
            if (stage == Stage.RESET)
            {
                continue;
            }
            
            _stageSelectors.Add(new StageSelectorBoxItem(stage));
        }
        StageSelectorBox.ItemsSource = _stageSelectors;
        StageSelectorBox.SelectedIndex = Math.Max((int)currentStage - 1, 0);
        if (currentStage.RequiredDlc() != "")
        {
            RequiresDlcAlertIcon.IsVisible = true;
            RequiredDlcText.Text = $"Requires DLC: {currentStage.RequiredDlc()}";
        }
        else
        {
            RequiresDlcAlertIcon.IsVisible = false;
        }
    }

    private void StageSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count == 0)
        {
            return;
        }

        NewStage = ((StageSelectorBoxItem)StageSelectorBox.SelectionBoxItem).Stage;
        if (NewStage.RequiredDlc() != "")
        {
            RequiresDlcAlertIcon.IsVisible = true;
            RequiredDlcText.Text = $"Requires DLC: {NewStage.RequiredDlc()}";
        }
        else
        {
            RequiresDlcAlertIcon.IsVisible = false;
        }
    }
}

public class ChangeStageEvent : UnanimatedEventBase
{
    public Stage Stage { get; set; } = Stage.RESET;

    public override EventType EventType => EventType.STAGE_CHANGE;

    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new ChangeStageEventDialog(Stage);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } && (editDialog.NewStage != Stage || isNew))
        {
            return new ChangeStageEvent
            {
                Time = Time,
                Stage = editDialog.NewStage
            };
        }
        return null;
    }

    public override string ToEventString()
    {
        return $"StageScene,{Time + Chart.Metadata.ChartOffset},{Stage.InternalName()}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "cst",
            $"{Time - startTime}",
            $"{(int)Stage}"
        ];
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["StageScene", _, _])
        {
            return null;
        }
        
        Stage? stage = null;
        foreach (var s in Enum.GetValues<Stage>())
        {
            if (s.InternalName() == chunks[2])
            {
                stage = s;
                break;
            }
        }

        if (stage == null)
        {
            return null;
        }

        return new ChangeStageEvent
        {
            Time = startTime,
            Stage = stage.Value
        };
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 3)
        {
            return null;
        }

        try
        {
            var e = new ChangeStageEvent
            {
                Time = long.Parse(chunks[1]),
                Stage = (Stage)int.Parse(chunks[2])
            };
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}