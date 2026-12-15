using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Media.Fonts;

namespace UNBUGGABLE.Notes.UnanimatedEvents;

internal class FontAttribute : Attribute
{
    public string DisplayName { get; }
    public string InternalName { get; }
    
    internal FontAttribute(string displayName, string internalName)
    {
        InternalName = internalName;
        DisplayName = displayName != "" ? displayName : internalName;
    }
}

public static class Fonts
{
    public static string DisplayName(this Font s)
    {
        return GetAttr(s)?.DisplayName ?? Enum.GetName(s) ?? "";
    }
    
    public static string InternalName(this Font s)
    {
        return GetAttr(s)?.InternalName ?? Enum.GetName(s) ?? "";
    }
    
    private static FontAttribute? GetAttr(Font s)
    {
        var a = Attribute.GetCustomAttribute(ForValue(s),
                                             typeof(FontAttribute));
        return (FontAttribute?)a;
    }

    private static FieldInfo? ForValue(Font s)
    {
        return typeof(Font).GetField(Enum.GetName(typeof(Font), s));
    }
}

public enum Font
{
    [Font("Liberation Sans", "LiberationSans")] LIBERATION_SANS,
    [Font("Most Wasted", "Mostwasted")] MOST_WASTED,
    [Font("Permanent Marker", "PermanentMarker")] PERMANENT_MARKER,
    [Font("Londrina Solid", "LondrinaSolid")] LONDRINA_SOLID,
    [Font("Nikkyou Sans", "NikkyouSans")] NIKKYOU_SANS,
    [Font("Rubik Mono One", "RubikMonoOne")] RUBIK_MONO_ONE,
    [Font("ZCOOL KuaiLe", "ZCOOLKuaiLe")] ZCOOL_KUAI_LE,
    [Font("Mochiy Pop One", "MochiyPopOne")] MOCHIY_POP_ONE,
    [Font("Jua", "Jua")] JUA
}

public class FontSelectorBoxItem(Font font)
{
    public readonly Font Font = font;
    public string Name => Font.DisplayName();
}

public partial class CountdownFontEventDialog : UnanimatedEventBaseDialog
{
    // private static EmbeddedFontCollection _fontCollection
    
    public Font NewFont { get; private set; }
    
    private readonly ObservableCollection<FontSelectorBoxItem> _fontSelectors = [];
    
    public CountdownFontEventDialog(Font currentFont)
    {
        InitializeComponent();
        
        // var fc = new EmbeddedFontCollection(new Uri("fonts:App", UriKind.Absolute),
        //                                     new Uri("avares://AvaloniaApplication25/Assets",
        //                                             UriKind.Absolute));
        // FontManager.Current.AddFontCollection(fc);
        
        foreach (var font in Enum.GetValues<Font>())
        {
            _fontSelectors.Add(new FontSelectorBoxItem(font));
        }
        FontSelectorBox.ItemsSource = _fontSelectors;
        FontSelectorBox.SelectedIndex = (int)currentFont;
        NewFont = currentFont;
    }

    private void FontSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count == 0)
        {
            return;
        }

        NewFont = ((FontSelectorBoxItem)FontSelectorBox.SelectionBoxItem).Font;
    }
}

public class CountdownFontEvent : UnanimatedEventBase
{
    public Font Font { get; set; } = Font.MOST_WASTED;

    public override EventType EventType => EventType.COUNTDOWN_FONT;

    public override async Task<UnanimatedEventBase?> ShowEditDialog(bool isNew = false)
    {
        var editDialog = new CountdownFontEventDialog(Font);
        var result = await editDialog.ShowAsync();
        if (result is { HasValue: true, Value: true } && (editDialog.NewFont != Font || isNew))
        {
            return new CountdownFontEvent
            {
                Time = Time,
                Font = editDialog.NewFont
            };
        }
        return null;
    }

    public override string ToEventString()
    {
        return $"Countdown,{Time + Chart.Metadata.ChartOffset},Font:{Font.InternalName()}";
    }
    
    public override string ToCopyPasteString(long startTime)
    {
        List<string> chunks =
        [
            "cdf",
            $"{Time - startTime}",
            $"{(int)Font}"
        ];
        return string.Join(',', chunks);
    }

    protected override UnanimatedEventBase? FromEventStringChunks(string[] chunks, long startTime)
    {
        if (chunks is not ["Countdown", _, _])
        {
            return null;
        }
        
        var eventParams = chunks[2].Split(':');
        if (eventParams is not ["Font", _])
        {
            return null;
        }
        
        Font? font = null;
        foreach (var s in Enum.GetValues<Font>())
        {
            if (s.InternalName() == eventParams[1])
            {
                font = s;
                break;
            }
        }

        if (font == null)
        {
            return null;
        }

        return new CountdownFontEvent
        {
            Time = startTime,
            Font = font.Value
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
            var e = new CountdownFontEvent
            {
                Time = long.Parse(chunks[1]),
                Font = (Font)int.Parse(chunks[2])
            };
            return e;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}