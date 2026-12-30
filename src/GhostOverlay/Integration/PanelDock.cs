using System;
namespace GhostOverlay;

// All geometry is in screen physical pixels. null means default docking.
internal static class PanelDock
{
    internal readonly record struct Box(int X,int Y,int Width,int Height);
    internal readonly record struct Anchor(double U,double V);
    private static double Unit(double v) => Math.Clamp(v,0d,1d);
    // Call on an actual user drag only. Do not derive an Anchor on Show or layout.
    internal static Anchor Capture(Box client, Box panel)
    {
        if (client.Width <= panel.Width || client.Height <= panel.Height)
            throw new ArgumentOutOfRangeException(nameof(client));
        return new Anchor(Unit((panel.X-(double)client.X)/(client.Width-panel.Width)),
                          Unit((panel.Y-(double)client.Y)/(client.Height-panel.Height)));
    }
    internal static (Box Map, Box Query) Arrange(Box client, double scalePercent = 50,
        Anchor? map = null, Anchor? query = null)
    {
        if (client.Width < 4 || client.Height < 4 || !double.IsFinite(scalePercent))
            throw new ArgumentOutOfRangeException(nameof(client));
        double reference = Math.Min(client.Width / 1920d, client.Height / 1080d);
        int gap = (int)Math.Round(37 * reference);
        double scale = reference * Math.Clamp(scalePercent,40,120) / 50;
        scale = Math.Min(scale, Math.Min((client.Width - 3d*gap) / 780, (client.Height - 2d*gap) / 362));
        int width = Math.Max(1,(int)Math.Round(390*scale));
        int height = Math.Max(1,(int)Math.Round(362*scale));
        int dx=client.Width-width, dy=client.Height-height;
        Box Position(Anchor? pos, int x)
        {
            if (pos is Anchor p && double.IsFinite(p.U) && double.IsFinite(p.V))
                return new Box(client.X+(int)Math.Round(Unit(p.U)*dx),
                               client.Y+(int)Math.Round(Unit(p.V)*dy),width,height);
            return new Box(client.X+x, client.Y+dy/2, width,height);
        }
        return (Position(map,gap),Position(query,dx-gap));
    }
}
