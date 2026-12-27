using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace HousingHub;

internal static class OpeningVisuals
{
    public static void Cover(Graphics g,Image image,Rectangle bounds,float zoom=1f,float opacity=1f)
    {
        float scale=Math.Max((float)bounds.Width/image.Width,(float)bounds.Height/image.Height)*zoom;
        int w=(int)(image.Width*scale),h=(int)(image.Height*scale);
        var rect=new Rectangle(bounds.X+(bounds.Width-w)/2,bounds.Y+(bounds.Height-h)/2,w,h);
        using var attr=new ImageAttributes();var matrix=new ColorMatrix{Matrix33=opacity};attr.SetColorMatrix(matrix);
        g.DrawImage(image,rect,0,0,image.Width,image.Height,GraphicsUnit.Pixel,attr);
    }
    public static void CenterText(Graphics g,string text,Font font,Brush brush,RectangleF area)
    {
        using var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};g.DrawString(text,font,brush,area,format);
    }
}

// Short silent cinematic animation rendered directly in WinForms; no video decoder or media dependency.
internal sealed class HousingIntroForm : Form
{
    private readonly Image[] photos;
    private readonly Stopwatch clock=new();
    private readonly System.Windows.Forms.Timer animation=new(){Interval=33};
    private readonly Button skip=WorkspaceStyle.Button("Skip intro");
    internal double Progress => Math.Min(1,clock.Elapsed.TotalSeconds/5.2);
    public HousingIntroForm(bool animate=true)
    {
        Text="Lahore Housing Hub | Welcome";FormBorderStyle=FormBorderStyle.None;
        WindowState=FormWindowState.Maximized;BackColor=LuxuryTheme.Forest;DoubleBuffered=true;KeyPreview=true;
        photos=new[]{"villa","neighborhood","apartments"}.Select(LuxuryTheme.Asset).OfType<Image>().ToArray();
        skip.AutoSize=false;skip.Size=new Size(116,37);skip.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
        skip.Click+=(_,_)=>Close();Controls.Add(skip);Resize+=(_,_)=>skip.Location=new Point(ClientSize.Width-140,ClientSize.Height-60);
        Shown+=(_,_)=>{skip.Location=new Point(ClientSize.Width-140,ClientSize.Height-60);if(animate){clock.Start();animation.Start();}};
        KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Escape||e.KeyCode==Keys.Enter)Close();};
        animation.Tick+=(_,_)=>{if(Progress>=1)Close();else Invalidate();};
        FormClosed+=(_,_)=>{animation.Stop();clock.Stop();};
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);var g=e.Graphics;var bounds=ClientRectangle;if(bounds.Width<1||bounds.Height<1)return;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.SmoothingMode=SmoothingMode.AntiAlias;
        double time=clock.Elapsed.TotalSeconds;double slide=time/1.85;int index=Math.Min((int)slide,Math.Max(0,photos.Length-1));float phase=(float)(slide-Math.Floor(slide));
        if(photos.Length>0){OpeningVisuals.Cover(g,photos[index],bounds,1.02f+phase*.045f);if(index+1<photos.Length&&phase>.72f)OpeningVisuals.Cover(g,photos[index+1],bounds,1.02f,(phase-.72f)/.28f);}
        using(var shade=new LinearGradientBrush(bounds,Color.FromArgb(135,8,28,24),Color.FromArgb(228,8,28,24),90f))g.FillRectangle(shade,bounds);
        float scale=Math.Clamp(bounds.Width/1400f,.75f,1.45f);float cx=bounds.Width/2f,cy=bounds.Height/2f;
        float rise=(float)Math.Max(0,1-time/1.1)*19;
        LahoreBrandMark.DrawMark(g,new RectangleF(cx-52*scale,cy-160*scale+rise,104*scale,104*scale));
        using var title=new Font("Georgia",43*scale,FontStyle.Regular);using var tagline=new Font("Segoe UI",14*scale,FontStyle.Regular);using var gold=new SolidBrush(Color.FromArgb(231,205,147));using var white=new SolidBrush(Color.White);
        OpeningVisuals.CenterText(g,"Lahore Housing Hub",title,white,new RectangleF(0,cy-38*scale+rise,bounds.Width,85*scale));
        OpeningVisuals.CenterText(g,"Discover Lahore. Find your place.",tagline,gold,new RectangleF(0,cy+56*scale+rise,bounds.Width,38*scale));
        using var track=new SolidBrush(Color.FromArgb(85,255,255,255));using var fill=new SolidBrush(Color.FromArgb(225,194,130));float length=240*scale;
        g.FillRectangle(track,cx-length/2,cy+122*scale,length,3);g.FillRectangle(fill,cx-length/2,cy+122*scale,length*(float)Progress,3);
        using var caption=new Font("Segoe UI",9);g.DrawString("Illustrative property imagery",caption,white,24,bounds.Height-35);
    }
    protected override void Dispose(bool disposing){if(disposing){animation.Dispose();foreach(var image in photos)image.Dispose();}base.Dispose(disposing);}
}
