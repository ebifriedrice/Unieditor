using Avalonia.Input;
using Avalonia.Markup.Xaml;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// XAML markup extension that resolves a semantic cursor name through
/// <see cref="EditorCursors"/> at style load time, so the same style sheet produces platform
/// standard cursors by default and the opt-in Lucide artwork when
/// <see cref="EditorCursors.UseCustomCursors"/> is enabled before the sheet is loaded.
/// Accepts Hand/Pointer, IBeam/Text, Grab, Grabbing, ResizeHorizontal and Arrow/Default.
/// </summary>
public sealed class EditorCursorExtension : MarkupExtension
{
    public EditorCursorExtension()
    {
        Cursor = "Arrow";
    }

    public EditorCursorExtension(string cursor)
    {
        Cursor = cursor;
    }

    /// <summary>Semantic cursor name; unknown names resolve to the default arrow.</summary>
    public string Cursor { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        return Resolve(Cursor) ??
            (object)EditorCursors.CreateStandardCursor(StandardCursorType.Arrow)!;
    }

    /// <summary>Resolves a semantic cursor name using the current opt-in mode.</summary>
    public static Cursor? Resolve(string? cursor)
    {
        var normalized = cursor?.Trim().Replace("-", string.Empty).Replace("_", string.Empty);
        return normalized?.ToLowerInvariant() switch
        {
            "hand" or "pointer" => EditorCursors.Hand,
            "ibeam" or "text" or "textcursor" => EditorCursors.IBeam,
            "grab" or "openhand" => EditorCursors.Grab,
            "grabbing" or "closedhand" => EditorCursors.Grabbing,
            "resizehorizontal" or "horizontalresize" or "sizewesteast" or "colresize" =>
                EditorCursors.ResizeHorizontal,
            _ => EditorCursors.Arrow,
        };
    }
}
