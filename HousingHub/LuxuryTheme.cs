using System.Drawing.Drawing2D;

namespace HousingHub;

internal static class LuxuryTheme
{
    public static readonly Color Midnight = Color.FromArgb(17,23,20), Forest = Color.FromArgb(16,45,38),
        Card = Color.FromArgb(30,39,34), Gold = Color.FromArgb(211,182,126), Ivory = Color.FromArgb(246,244,238),
        Muted = Color.FromArgb(166,181,171), Emerald = Color.FromArgb(8,122,91);
    public static Label Text(string text, float size = 11, Color? color = null, bool bold = false, bool serif = false)
        => new() { Text = text, UseMnemonic = false, Font = new Font(serif ? "Georgia" : "Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor = color ?? Ivory, BackColor = Color.Transparent, AutoSize = false, AutoEllipsis = true, Dock = DockStyle.Fill, Margin = Padding.Empty };
    public static Panel Panel(Color? color = null) => new() { BackColor = color ?? Card, Dock = DockStyle.Fill, Margin = Padding.Empty };
    public static TableLayoutPanel Columns(int count) {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = count, RowCount = 1, Margin = Padding.Empty };
        for (int i=0;i<count;i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f/count));
        return t;
    }
    public static TableLayoutPanel Rows(params int[] heights) {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount=1, RowCount=heights.Length, Margin=Padding.Empty };
        foreach(int h in heights) t.RowStyles.Add(new RowStyle(h == 0 ? SizeType.Percent : SizeType.Absolute, h == 0 ? 100 : h));
        return t;
    }
    public static Image? Asset(string name) {
        using var s = typeof(LuxuryTheme).Assembly.GetManifestResourceStream($"HousingHub.Assets.{name}.jpg");
        if (s is null) return null;
        using var img=Image.FromStream(s); return new Bitmap(img);
    }
    public static Panel Photo(Image? image, bool shade = false, bool vertical = false) {
        var panel=Panel(Forest);
        panel.Paint += (_, e) => {
            var b=panel.ClientRectangle;
            if(b.Width<=0 || b.Height<=0) return;
            if(image!=null){
                float scale=Math.Max((float)b.Width/image.Width,(float)b.Height/image.Height);
                float w=image.Width*scale,h=image.Height*scale;
                e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(image,(b.Width-w)/2,(b.Height-h)/2,w,h);
            }
            if(shade){
                using var brush=new LinearGradientBrush(b,Color.FromArgb(248,17,23,20),Color.FromArgb(20,17,23,20),vertical?LinearGradientMode.Vertical:LinearGradientMode.Horizontal);
                e.Graphics.FillRectangle(brush,b);
            }
        };
        if(image!=null) panel.Disposed += (_,_)=>image.Dispose();
        return panel;
    }
    public static Button Button(string title, string description) {
        var b=new Button { Text=title+"\n"+description, TextAlign=ContentAlignment.MiddleLeft, Dock=DockStyle.Fill,
            BackColor=Card, ForeColor=Ivory, FlatStyle=FlatStyle.Flat, Font=new Font("Segoe UI", 14, FontStyle.Regular),
            Cursor=Cursors.Hand, Padding=new Padding(17,6,10,6), Margin=new Padding(0,0,12,12) };
        b.FlatAppearance.BorderColor=Color.FromArgb(74,91,80); b.FlatAppearance.MouseOverBackColor=Forest;
        return b;
    }
}

internal sealed class PreviewLoginForm : Form
{
    public Role SelectedRole {get;private set;}
    public PreviewLoginForm(){
        Text="Lahore Housing Hub | Sign in & dashboard preview"; WindowState=FormWindowState.Maximized;
        MinimumSize=new Size(930,605); BackColor=LuxuryTheme.Midnight; Font=new Font("Segoe UI",11);
        var split=LuxuryTheme.Columns(2);
        split.ColumnStyles[0].Width=43; split.ColumnStyles[1].Width=57;
        Controls.Add(split);
        var hero=LuxuryTheme.Photo(LuxuryTheme.Asset("villa"),true);
        split.Controls.Add(hero,0,0);
        var copy=LuxuryTheme.Rows(60,142,90,0,52);
        copy.BackColor=Color.Transparent; copy.Padding=new Padding(36,38,24,24);
        copy.Controls.Add(LahoreBrand.Header(true),0,0);
        copy.Controls.Add(LuxuryTheme.Text("Property,\nreimagined.",34,LuxuryTheme.Ivory,false,true),0,1);
        copy.Controls.Add(LuxuryTheme.Text("Discover homes, residential land and investment opportunities across Lahore.",13,LuxuryTheme.Ivory),0,2);
        copy.Controls.Add(LuxuryTheme.Text("Architectural reference image",10,LuxuryTheme.Ivory),0,4);
        hero.Controls.Add(copy);
        var side=LuxuryTheme.Rows(36,64,48,0,44);
        side.BackColor=Color.White; side.Padding=new Padding(38,34,30,24);
        split.Controls.Add(side,1,0);
        side.Controls.Add(LuxuryTheme.Text("SIGN IN  /  DASHBOARD PREVIEW",11,Color.FromArgb(9,105,78),true),0,0);
        side.Controls.Add(LuxuryTheme.Text("Choose your dashboard",29,Color.FromArgb(16,45,38),false,true),0,1);
        side.Controls.Add(LuxuryTheme.Text("Explore any role without credentials in this local demo.",12,Color.FromArgb(83,112,98)),0,2);
        var choices=LuxuryTheme.Rows(0,0,0);
        choices.RowStyles[0].Height=33; choices.RowStyles[1].Height=33; choices.RowStyles[2].Height=34;
        var first=LuxuryTheme.Columns(2); var second=LuxuryTheme.Columns(2);
        choices.Controls.Add(first,0,0); choices.Controls.Add(second,0,1);
        void Add(TableLayoutPanel table,int col,Role role,string title,string detail){
            var b=LuxuryTheme.Button(title,detail);b.BackColor=Color.FromArgb(244,248,245);b.ForeColor=Color.FromArgb(16,45,38);b.FlatAppearance.BorderColor=Color.FromArgb(195,216,204);b.FlatAppearance.MouseOverBackColor=Color.FromArgb(228,240,231);
            b.Click+=(_,_)=>{SelectedRole=role;DialogResult=DialogResult.OK;};
            table.Controls.Add(b,col,0);
        }
        Add(first,0,Role.Buyer,"BUYER  →","Explore and shortlist properties");
        Add(first,1,Role.Agent,"SELLER  →","Manage listings and leads");
        Add(second,0,Role.Agency,"DEALER  →","Oversee agency portfolio and agents");
        Add(second,1,Role.SuperAdmin,"ADMIN  →","Monitor platform operations");
        Add(choices,0,Role.Moderator,"MODERATOR  →","Review listings and documents");
        // Move the fifth button to its own final row.
        var fifth=choices.Controls.OfType<Button>().Single();
        choices.SetRow(fifth,2);
        side.Controls.Add(choices,0,3);
        side.Controls.Add(LuxuryTheme.Text("Preview only • Fictional data • No database access",10,Color.FromArgb(83,112,98)),0,4);
    }
}


