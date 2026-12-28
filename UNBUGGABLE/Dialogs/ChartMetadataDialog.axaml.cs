using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using AvaloniaDialogs.Views;
using UNBUGGABLE.ConfigParser;
using UNBUGGABLE.Notes.UnanimatedEvents;

namespace UNBUGGABLE.Dialogs;

public partial class ChartMetadataDialog : BaseDialog<Chart.MetadataContainer>
{
    private ObservableCollection<StageSelectorBoxItem> _stageSelectors = [];
    
    private DifficultySlot _difficultySlot;
    private double _initialOffset;
    private readonly long _previewTime; // can't be modified in the window; stored to not be reset
    
    public CountdownConfigEvent CountdownConfig { get; private set; }
    public bool CountdownConfigEdited { get; private set; } = false;
    
    public ChartMetadataDialog(Chart.MetadataContainer currentMetadata)
    {
        InitializeComponent();
        
        _previewTime = currentMetadata.PreviewStartTime;

        _initialOffset = currentMetadata.ChartOffset;
        SongNameBox.Text = currentMetadata.SongName;
        ArtistNameBox.Text = currentMetadata.ArtistName;
        CoverArtistNameBox.Text = currentMetadata.CoverArtistName;
        CharterNameBox.Text = currentMetadata.CharterName;
        _difficultySlot = currentMetadata.DifficultySlot;
        DifficultyNameBox.Text = currentMetadata.DifficultyName;
        DifficultyLevelBox.Value = currentMetadata.DifficultyLevel;
        OffsetBox.Text = currentMetadata.ChartOffset.ToString();
        
        FlavorTextBox.Text = currentMetadata.FlavorText;
        
        DifficultySlotBox.SelectedIndex = (int)_difficultySlot;
        
        if (_difficultySlot == DifficultySlot.STAR ||
            Config.Settings.AlwaysEnableCustomDifficultyName)
        {
            DifficultyNameBox.IsEnabled = true;
        }
        else
        {
            DifficultyNameBox.IsEnabled = false;
            DifficultyNameBox.Text =
                _difficultySlot == DifficultySlot.UNBEATABLE ? "UNBEATABLE" :
                    CultureInfo.CurrentCulture.TextInfo.ToTitleCase(
                        _difficultySlot.ToString().ToLower());
        }

        UnanimatedToggle.IsChecked = currentMetadata.UnanimatedConfig.Enabled;
        UnanimatedConfigContainer.IsEnabled = currentMetadata.UnanimatedConfig.Enabled;
        UnanimatedConfigContainer.IsVisible = currentMetadata.UnanimatedConfig.Enabled;

        UnanimatedShowBackgroundVideoToggle.IsChecked =
            currentMetadata.UnanimatedConfig.ShowBackgroundVideo;
        UnanimatedDisableMouseMovementToggle.IsChecked =
            currentMetadata.UnanimatedConfig.DisableMouseMovement;
        
        CountdownConfig = currentMetadata.UnanimatedConfig.CountdownConfig;
        
        foreach (var stage in Enum.GetValues<Stage>())
        {
            _stageSelectors.Add(new StageSelectorBoxItem(stage));
        }
        UnanimatedDefaultStageBox.ItemsSource = _stageSelectors;

        UnanimatedDefaultStageBox.SelectedIndex =
            (int)currentMetadata.UnanimatedConfig.DefaultStage;
        
        if (currentMetadata.UnanimatedConfig.DefaultStage.RequiredDlc() != "")
        {
            DefaultStageRequiresDlcAlertIcon.IsVisible = true;
            DefaultStageRequiredDlcText.Text =
                $"Requires DLC: {currentMetadata.UnanimatedConfig.DefaultStage.RequiredDlc()}";
        }
        else
        {
            DefaultStageRequiresDlcAlertIcon.IsVisible = false;
        }
    }
    
    public async Task<Optional<Chart.MetadataContainer>> ShowAsync()
    {
        ++App.NumDialogsOpen;
        var result = await base.ShowAsync();
        --App.NumDialogsOpen;
        if (result.HasValue)
        {
            result.Value.UnanimatedConfig.CountdownConfig = CountdownConfig;
        }
        return result;
    }

    private void DifficultySlotChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e == null || e.AddedItems.Count == 0)
        {
            return;
        }
        
        var newSelection = ((ComboBoxItem)e.AddedItems[0])!.Content;
        _difficultySlot = newSelection switch
        {
            "Beginner"   => DifficultySlot.BEGINNER,
            "Normal"     => DifficultySlot.NORMAL,
            "Hard"       => DifficultySlot.HARD,
            "Expert"     => DifficultySlot.EXPERT,
            "UNBEATABLE" => DifficultySlot.UNBEATABLE,
            "Star"       => DifficultySlot.STAR,
            _ => _difficultySlot
        };
        
        if (DifficultyNameBox != null)
        {
            if (_difficultySlot == DifficultySlot.STAR ||
                Config.Settings.AlwaysEnableCustomDifficultyName)
            {
                DifficultyNameBox.IsEnabled = true;
            }
            else
            {
                DifficultyNameBox.IsEnabled = false;
                DifficultyNameBox.Text = 
                    _difficultySlot == DifficultySlot.UNBEATABLE ? "UNBEATABLE" :
                        CultureInfo.CurrentCulture.TextInfo.ToTitleCase(
                            _difficultySlot.ToString().ToLower());
            }
        }
    }

    private void ConfirmButtonClick(object? sender, RoutedEventArgs e)
    {
        var metadata = new Chart.MetadataContainer
        {
            SongName = SongNameBox.Text ?? "",
            ArtistName = ArtistNameBox.Text ?? "",
            CoverArtistName = CoverArtistNameBox.Text ?? "",
            CharterName = CharterNameBox.Text ?? "",
            FlavorText = FlavorTextBox.Text ?? "",
            DifficultySlot = _difficultySlot,
            DifficultyName = DifficultyNameBox.Text ?? "",
            DifficultyLevel = (int)(DifficultyLevelBox.Value ?? 0),
            ChartOffset = long.Parse(OffsetBox.Text ?? "0"),
            PreviewStartTime = _previewTime,
            UnanimatedConfig = new Chart.MetadataContainer.UnanimatedConfigContainer
            {
                Enabled = UnanimatedToggle.IsChecked ?? false,
                ShowBackgroundVideo = UnanimatedShowBackgroundVideoToggle.IsChecked ?? false,
                DefaultStage =
                    ((StageSelectorBoxItem?)UnanimatedDefaultStageBox.SelectedItem)?.Stage ??
                    Stage.RESET
            }
        };
        
        Close(metadata);
    }
    
    private void CancelButtonClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OffsetBoxLostFocus(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(OffsetBox.Text) || !long.TryParse(OffsetBox.Text, out _))
        {
            OffsetBox.Text = _initialOffset.ToString();
        }
    }

    private void UnanimatedToggleClicked(object? sender, RoutedEventArgs e)
    {
        UnanimatedConfigContainer.IsEnabled = UnanimatedToggle.IsChecked ?? false;
        UnanimatedConfigContainer.IsVisible = UnanimatedToggle.IsChecked ?? false;
    }

    private void DefaultStageChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e == null || e.AddedItems.Count == 0)
        {
            return;
        }

        var newStage = ((StageSelectorBoxItem)UnanimatedDefaultStageBox.SelectionBoxItem).Stage;
        if (newStage.RequiredDlc() != "")
        {
            DefaultStageRequiresDlcAlertIcon.IsVisible = true;
            DefaultStageRequiredDlcText.Text = $"Requires DLC: {newStage.RequiredDlc()}";
        }
        else
        {
            DefaultStageRequiresDlcAlertIcon.IsVisible = false;
        }
    }

    private async void CountdownConfigButtonClick(object? sender, RoutedEventArgs e)
    {
        var newConfig = await CountdownConfig.ShowEditDialog();
        if (newConfig != null)
        {
            CountdownConfig = (CountdownConfigEvent)newConfig;
            CountdownConfigEdited = true;
        }
    }
}