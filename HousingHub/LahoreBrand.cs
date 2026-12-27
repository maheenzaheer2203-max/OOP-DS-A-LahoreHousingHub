using System.Drawing.Drawing2D;
namespace HousingHub;

/// <summary>Original Lahore-inspired brand mark. Native paths remain sharp at any display scale.</summary>
internal sealed class LahoreBrandMark : Control
{
    public LahoreBrandMark()
    {
        DoubleBuffered=true;Size=new Size(48,48);
        SetStyle(ControlStyles.SupportsTransparentBackColor|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);BackColor=Color.Transparent;
        AccessibleName="Lahore Housing Hub logo";
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);DrawMark(e.Graphics,new RectangleF(0,0,Width,Height));
    }
    internal static void DrawMark(Graphics g,RectangleF bounds){var saved=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
        float s=Math.Min(bounds.Width,bounds.Height)/48f;g.TranslateTransform(bounds.Left+(bounds.Width-48*s)/2,bounds.Top+(bounds.Height-48*s)/2);g.ScaleTransform(s,s);
        using var frame=new GraphicsPath();frame.AddArc(1,1,16,16,180,90);frame.AddArc(31,1,16,16,270,90);frame.AddArc(31,31,16,16,0,90);frame.AddArc(1,31,16,16,90,90);frame.CloseFigure();
        using var dark=new SolidBrush(Color.FromArgb(7,91,66));g.FillPath(dark,frame);
        using var gold=new Pen(Color.FromArgb(232,204,139),1.65f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
        using var white=new Pen(Color.FromArgb(251,252,247),1.75f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
        // Central Minar-e-Pakistan-inspired silhouette and two architectural rooflines.
        g.DrawLines(gold,new[]{new PointF(19,36),new PointF(21,27),new PointF(22,15),new PointF(21,12),new PointF(24,6),new PointF(27,12),new PointF(26,15),new PointF(27,27),new PointF(29,36)});
        g.DrawLine(gold,21.5f,17.5f,26.5f,17.5f);g.DrawLine(gold,21,24,27,24);g.DrawLine(gold,20,30,28,30);
        g.DrawLines(white,new[]{new PointF(7,36),new PointF(7,28),new PointF(13,22),new PointF(19,28)});
        g.DrawLines(white,new[]{new PointF(29,28),new PointF(35,22),new PointF(41,28),new PointF(41,36)});
        g.DrawLine(white,7,36,41,36);g.DrawLine(gold,14,40,34,40);g.Restore(saved);
    }
}
internal static class LahoreBrand
{
    public static Control Header(bool hero=false)=>new Wordmark(hero) { Dock=DockStyle.Fill,Margin=Padding.Empty };
    private sealed class Wordmark:Control
    {
        private readonly bool hero; public Wordmark(bool hero){this.hero=hero;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor,true);BackColor=Color.Transparent;Size=new Size(350,58);AccessibleName="Lahore Housing Hub";}
        public override Size GetPreferredSize(Size proposedSize)=>new Size(350,58);
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            float icon=Math.Min(48,Math.Max(25,Height-8));float y=(Height-icon)/2;
            LahoreBrandMark.DrawMark(g,new RectangleF(0,y,icon,icon));
            using var titleFont=new Font("Segoe UI Semibold",16,FontStyle.Bold);using var captionFont=new Font("Segoe UI",8.5f,FontStyle.Bold);
            int left=(int)icon+10;var titleArea=new Rectangle(left,(int)y-1,Math.Max(0,Width-left),33);
            TextRenderer.DrawText(g,"Lahore Housing Hub",titleFont,titleArea,hero?Color.FromArgb(248,250,245):Color.FromArgb(16,45,38),TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g,"PROPERTY MARKETPLACE",captionFont,new Rectangle(left,(int)y+31,Math.Max(0,Width-left),17),hero?Color.FromArgb(225,201,153):Color.FromArgb(83,112,98),TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
        }
    }
}