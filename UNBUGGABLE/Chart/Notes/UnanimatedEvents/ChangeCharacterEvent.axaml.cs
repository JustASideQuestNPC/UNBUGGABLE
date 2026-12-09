using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Data;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

internal class CharacterAttribute : Attribute
{
    public string Name { get; }
    public string RequiredDlc { get; }
    
    internal CharacterAttribute(string name, string requiredDlc = "")
    {
        Name = name;
        RequiredDlc = requiredDlc;
    }
}

public static class Characters
{
    public static string Name(this Character c)
    {
        return GetAttr(c)?.Name ?? Enum.GetName(c) ?? "";
    }
    
    public static string RequiredDlc(this Character c)
    {
        return GetAttr(c)?.RequiredDlc ?? "";
    }
    
    private static CharacterAttribute? GetAttr(Character c)
    {
        var a = Attribute.GetCustomAttribute(ForValue(c),
                                             typeof(CharacterAttribute));
        return (CharacterAttribute?)a;
    }

    private static FieldInfo? ForValue(Character c)
    {
        return typeof(Character).GetField(Enum.GetName(typeof(Character), c));
    }
}

public enum Character
{
    [Character("")] NONE,
    [Character("Beat")] BEAT,
    [Character("Beat (Hoodie)")] BEAT_HOODIE,
    [Character("Beat (Guitar)")] BEAT_GUITAR,
    [Character("Beat (Up)")] BEAT_UP,
    [Character("Beat (Nothing)")] BEAT_NOTHING,
    [Character("Clef")] CLEF,
    [Character("Quaver")] QUAVER,
    [Character("Quaver (Acoustic)")] QUAVER_ACOUSTIC,
    [Character("Quaver (CQC)")] QUAVER_CQC,
    [Character("Treble")] TREBLE,
    [Character("Rest")] REST,
    [Character("Rest (OMF)")] REST_OMF,
    [Character("Eve")] EVE,
    [Character("Grace")] GRACE,
    [Character("Crest", "Breakout Edition")] CREST,
    [Character("Crest (Maid)", "Breakout Edition")] CREST_MAID,
    [Character("DC", "Breakout Edition")] DC,
    [Character("Poco", "Breakout Edition")] POCO,
    [Character("Apoco", "Breakout Edition")] APOCO,
    [Character("Penny", "Breakout Edition")] PENNY,
    [Character("Sforzando", "Breakout Edition")] SFORZANDO,
    [Character("JamieP", "Jamie Paige")] JAMIE_P,
    [Character("Quaver (Shrimp)", "Jamie Paige")] QUAVER_SHRIMP
}

public class CharacterSelectorBoxItem(Character character)
{
    public readonly Character Character = character;
    public string Name => Character.Name();
}

public partial class ChangeCharacterEventDialog : UnanimatedEventBaseDialog
{
    public Character NewPrimary { get; private set; }
    public Character NewAssist { get; private set; }
    
    private ObservableCollection<CharacterSelectorBoxItem> _primarySelectors = [];
    private ObservableCollection<CharacterSelectorBoxItem> _assistSelectors = [];
    
    public ChangeCharacterEventDialog(Character primary, Character assist)
    {
        InitializeComponent();

        foreach (var c in Enum.GetValues<Character>())
        {
            // none is a dummy character used when the event is created
            if (c == Character.NONE)
            {
                continue;
            }
            
            _primarySelectors.Add(new CharacterSelectorBoxItem(c));
            _assistSelectors.Add(new CharacterSelectorBoxItem(c));
        }
        
        PrimarySelectorBox.ItemsSource = _primarySelectors;
        PrimarySelectorBox.SelectedIndex = Math.Min((int)primary - 1, 0);

        if (primary.RequiredDlc() != "")
        {
            PrimaryRequiresDlcAlertIcon.IsVisible = true;
            PrimaryRequiredDlcText.Text = $"Requires DLC: {primary.RequiredDlc()}";
        }
        
        AssistSelectorBox.ItemsSource = _assistSelectors;
        AssistSelectorBox.SelectedIndex = Math.Min((int)assist - 1, 0);
        
        if (assist.RequiredDlc() != "")
        {
            AssistRequiresDlcAlertIcon.IsVisible = true;
            AssistRequiredDlcText.Text = $"Requires DLC: {assist.RequiredDlc()}";
        }
    }

    private void PrimarySelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e == null || e.AddedItems.Count == 0 || PrimarySelectorBox.SelectionBoxItem == null)
        {
            return;
        }

        NewPrimary = ((CharacterSelectorBoxItem)PrimarySelectorBox.SelectionBoxItem).Character;
        if (NewPrimary.RequiredDlc() != "")
        {
            PrimaryRequiresDlcAlertIcon.IsVisible = true;
            PrimaryRequiredDlcText.Text = $"Requires DLC: {NewPrimary.RequiredDlc()}";
        }
        else
        {
            PrimaryRequiresDlcAlertIcon.IsVisible = false;
        }
    }
    
    private void AssistSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e == null || e.AddedItems.Count == 0 || AssistSelectorBox.SelectionBoxItem == null)
        {
            return;
        }

        NewAssist = ((CharacterSelectorBoxItem)AssistSelectorBox.SelectionBoxItem).Character;
        if (NewAssist.RequiredDlc() != "")
        {
            AssistRequiresDlcAlertIcon.IsVisible = true;
            AssistRequiredDlcText.Text = $"Requires DLC: {NewAssist.RequiredDlc()}";
        }
        else
        {
            AssistRequiresDlcAlertIcon.IsVisible = false;
        }
    }
}

public class ChangeCharacterEvent : UnanimatedEventBase
{
    public Character PrimaryCharacter { get; set; } = Character.NONE;
    public Character AssistCharacter { get; set; } = Character.NONE;

    public override EventType EventType => EventType.CHARACTER_CHANGE;

    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new ChangeCharacterEventDialog(PrimaryCharacter, AssistCharacter);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } &&
            (editDialog.NewPrimary != PrimaryCharacter ||
             editDialog.NewAssist != AssistCharacter || isNew))
        {
            return new ChangeCharacterEvent
            {
                Time = Time,
                PrimaryCharacter = editDialog.NewPrimary,
                AssistCharacter = editDialog.NewAssist
            };
        }

        return null;
    }
    
    public override string ToEventString()
    {
        return $"Character,{Time + Chart.Metadata.ChartOffset}," +
               $"SetCharacter:{PrimaryCharacter.Name()}:{AssistCharacter.Name()}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "cch",
            $"{Time - startTime}",
            $"{(int)PrimaryCharacter}",
            $"{(int)AssistCharacter}"
        ];
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["Character", _, _])
        {
            return null;
        }
        
        var eventParams = chunks[2].Split(':');
        if (eventParams is not ["SetCharacter", _, _])
        {
            return null;
        }
        
        Character? primaryCharacter = null;
        Character? assistCharacter = null;
        foreach (var c in Enum.GetValues<Character>())
        {
            if (c.Name() == eventParams[1])
            {
                primaryCharacter = c;
            }

            if (c.Name() == eventParams[2])
            {
                assistCharacter = c;
            }
        }

        if (primaryCharacter == null || assistCharacter == null)
        {
            return null;
        }
        
        return new ChangeCharacterEvent
        {
            Time = startTime,
            PrimaryCharacter = primaryCharacter.Value,
            AssistCharacter = assistCharacter.Value
        };
    }

    public override UnanimatedEventBase? FromCopyPasteChunks(string[] chunks)
    {
        if (chunks.Length != 4)
        {
            return null;
        }

        try
        {
            var e = new ChangeCharacterEvent
            {
                Time = long.Parse(chunks[1]),
                PrimaryCharacter = (Character)int.Parse(chunks[2]),
                AssistCharacter = (Character)int.Parse(chunks[3])
            };
            if (chunks.Length == 5)
            {
                e.EndTime = long.Parse(chunks[4]);
            }
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}