using System.Windows;
using System.Windows.Media;

namespace SpotifyShell;

/// <summary>Vector glyphs for the taskbar thumbnail buttons (16x16 design grid).</summary>
internal static class Icons
{
    public static readonly ImageSource Prev = Make("M3,2 H5 V14 H3 Z M14,2 L6,8 L14,14 Z");
    public static readonly ImageSource Next = Make("M11,2 H13 V14 H11 Z M2,2 L10,8 L2,14 Z");
    public static readonly ImageSource Play = Make("M4,2 L14,8 L4,14 Z");
    public static readonly ImageSource Pause = Make("M3,2 H7 V14 H3 Z M9,2 H13 V14 H9 Z");

    private static ImageSource Make(string path)
    {
        var group = new DrawingGroup();
        // Transparent frame keeps every glyph on the same 16x16 box.
        group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 16, 16))));
        group.Children.Add(new GeometryDrawing(Brushes.White, null, Geometry.Parse(path)));
        var img = new DrawingImage(group);
        img.Freeze();
        return img;
    }
}
