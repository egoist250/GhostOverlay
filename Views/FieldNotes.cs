using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using GhostOverlay.Models;

namespace GhostOverlay.Views;

internal static class FieldNotes
{
    internal sealed record Note(string image,string sha256,string glyph,string title,string detail,double x,double y);
    private static readonly Note[] All = Load();
    private static Note[] Load()
    {
        using var input = typeof(FieldNotes).Assembly.GetManifestResourceStream("GhostOverlay.FieldNotes.json");
        return input is null ? [] : JsonSerializer.Deserialize<Note[]>(input) ?? [];
    }

    internal static IEnumerable<Note> For(MapFloorDefinition floor) =>
        All.Where(n => floor.ImageStatus == "available" &&
            floor.Image.Replace('\\','/').Equals("Assets/Atlas/" + n.image, StringComparison.OrdinalIgnoreCase)
            && n.sha256.Equals(floor.Sha256,StringComparison.OrdinalIgnoreCase));

    internal static void Draw(DrawingContext dc, MapFloorDefinition floor, FloorPlanSnapshot scene, double dpi)
    {
        var rect = scene.ImageRect;
        var used = new List<Point>();
        foreach (var note in For(floor))
        {
            var p = new Point(rect.Left+rect.Width*note.x,rect.Top+rect.Height*note.y);
            // Preserve the native numbered pin and its hit area at very small scales.
            var target = p;
            bool Clear(Point q) => scene.Pins.All(pin => (pin.BadgeCenter-q).Length >= 21)
                && used.All(other => (other-q).Length >= 22)
                && rect.Contains(new Rect(q.X-9,q.Y-9,18,18));
            for (int step=0; !Clear(p) && step<24; step++)
            {
                double angle = step * Math.PI / 4;
                p = target + new Vector(Math.Cos(angle), Math.Sin(angle)) * (22 + 12*(step/8));
            }
            if (!Clear(p)) continue;
            used.Add(p);
            if (target != p) dc.DrawLine(new Pen(Brushes.DarkSlateGray,1),target,p);
            var ink = note.glyph switch {
                "钥" => Color.FromRgb(119,68,10), "险" => Color.FromRgb(135,37,24),
                "藏" => Color.FromRgb(78,72,61), _ => Color.FromRgb(36,75,69) };
            var brush = new SolidColorBrush(ink);
            dc.DrawRoundedRectangle(brush,new Pen(Brushes.Wheat,1),new Rect(p.X-9,p.Y-9,18,18),3,3);
            var text = new FormattedText(note.glyph,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),
                12,Brushes.Cornsilk,dpi);
            dc.DrawText(text,new Point(p.X-text.Width/2,p.Y-text.Height/2));
        }
    }
}
