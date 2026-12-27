using System.Drawing.Drawing2D;

namespace HousingHub;

internal sealed partial class MainForm
{
    private static (double Lat,double Lon) DemoLocation(BuyerProperty p)
    {
        // Nearby synthetic points only. Al Kabir's approximate locality is opposite Lake City on Raiwind Road.
        var center=BuyerNeighborhoods.TryGetValue(p.Scheme,out var c)?c:(31.351,74.247);
        if(AppMode.Live)return center;var rng=new Random(p.Id*4171+31);
        return (center.Item1+(rng.NextDouble()-.5)*.009,center.Item2+(rng.NextDouble()-.5)*.009);
    }

    private void BuildPinMapPage(Panel host)
    {
        var listings=FilterBuyer(mapFromSaved).ToArray();var initial=selectedBuyerProperty;
        if(initial!=null&&!listings.Any(p=>p.Id==initial.Id))listings=listings.Append(initial).ToArray();
        var root=LuxuryTheme.Rows(56,0,43);root.BackColor=CatalogSurface;root.Padding=new Padding(6,4,6,4);host.Controls.Add(root);
        var top=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,120));top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,310));top.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.Controls.Add(top,0,0);
        var back=LightButton("Back",()=>ChangeBuyerTab(mapFromSaved?"Saved":"Explore"));back.Dock=DockStyle.None;back.Anchor=AnchorStyles.Left;back.Width=106;back.Margin=new Padding(2,0,10,0);top.Controls.Add(back,0,0);
        var chooser=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,Font=new Font("Segoe UI",11),Margin=new Padding(0,10,5,6),AccessibleName="Choose a property to locate"};chooser.Items.Add("All Lahore — choose a property to locate");chooser.Items.AddRange(listings.Select(p=>$"LH-{p.Id:0000}  |  {p.Scheme}  |  {p.Price}").Cast<object>().ToArray());chooser.SelectedIndex=0;top.Controls.Add(chooser,1,0);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(0,5,0,0),Margin=Padding.Empty};top.Controls.Add(actions,2,0);
        GoogleBuyerMapPanel? map=null;bool sync=false;
        var summary=LightText("Select a property to locate its approximate neighborhood location.",10,false,false,SearchMuted);summary.TextAlign=ContentAlignment.MiddleLeft;
        var view=LightButton("View property",()=>{if(selectedBuyerProperty!=null)OpenBuyerDetail(selectedBuyerProperty);},true);view.Enabled=false;actions.Controls.Add(view);
        actions.Controls.Add(LightButton("Full screen",()=>ShowFullscreenBuyerMap(listings,selectedBuyerProperty,p=>{if(p!=null)Select(p);})));
        void Select(BuyerProperty p){selectedBuyerProperty=p;summary.Text=$"{p.Location}  |  {p.Type}  |  {p.Area}  |  {p.Price}  ·  Approximate neighborhood location";view.Enabled=true;map!.FocusProperty(p);sync=true;chooser.SelectedIndex=1+Array.FindIndex(listings,x=>x.Id==p.Id);sync=false;}
        map=new GoogleBuyerMapPanel(listings,Select);root.Controls.Add(map,0,1);
        chooser.SelectionChangeCommitted+=(_,_)=>{if(sync)return;if(chooser.SelectedIndex>0)Select(listings[chooser.SelectedIndex-1]);else{selectedBuyerProperty=null;view.Enabled=false;summary.Text="Select a property to locate its approximate neighborhood location.";map.Reset();}};
        var footer=LuxuryTheme.Columns(2);footer.ColumnStyles[0].Width=33;footer.ColumnStyles[1].Width=67;root.Controls.Add(footer,0,2);
        var navigation=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(0,4,0,0),Margin=Padding.Empty};footer.Controls.Add(navigation,0,0);footer.Controls.Add(summary,1,0);
        
        navigation.Controls.Add(LightButton("Fit Lahore",()=>{chooser.SelectedIndex=0;selectedBuyerProperty=null;view.Enabled=false;summary.Text="Select a property to locate its approximate neighborhood location.";map.Reset();}));
        if(initial!=null)Select(initial);
    }

    private void ShowFullscreenBuyerMap(BuyerProperty[] listings,BuyerProperty? initial,Action<BuyerProperty?> onClose)
    {
        using var window=new Form {Text="Lahore Housing Hub — Live Google Maps",WindowState=FormWindowState.Maximized,StartPosition=FormStartPosition.CenterParent,BackColor=Color.White,MinimumSize=new Size(850,500),Font=new Font("Segoe UI",10)};
        var root=LuxuryTheme.Rows(64,0);window.Controls.Add(root);
        var top=LuxuryTheme.Columns(3);top.ColumnStyles[0].Width=25;top.ColumnStyles[1].Width=49;top.ColumnStyles[2].Width=26;root.Controls.Add(top,0,0);
        var title=LightText("Property map · Lahore",18,true);title.Padding=new Padding(12,0,0,0);title.TextAlign=ContentAlignment.MiddleLeft;top.Controls.Add(title,0,0);
        var choose=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,Margin=new Padding(5,8,5,7),Font=new Font("Segoe UI",11),AccessibleName="Locate a property"};choose.Items.Add("All Lahore");choose.Items.AddRange(listings.Select(p=>$"LH-{p.Id:0000}  |  {p.Scheme}  |  {p.Price}").Cast<object>().ToArray());choose.SelectedIndex=0;top.Controls.Add(choose,1,0);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(0,5,6,0)};top.Controls.Add(buttons,2,0);
        BuyerProperty? current=initial;bool viewAfter=false;GoogleBuyerMapPanel? map=null;
        buttons.Controls.Add(LightButton("Back",()=>window.Close()));
        var view=LightButton("View property",()=>{if(current!=null){viewAfter=true;window.Close();}},true);view.Enabled=current!=null;buttons.Controls.Add(view);
        void Select(BuyerProperty p){current=p;choose.SelectedIndex=Array.FindIndex(listings,x=>x.Id==p.Id)+1;view.Enabled=true;map!.FocusProperty(p);}
        map=new GoogleBuyerMapPanel(listings,Select);root.Controls.Add(map,0,1);
        choose.SelectionChangeCommitted+=(_,_)=>{if(choose.SelectedIndex>0)Select(listings[choose.SelectedIndex-1]);else{current=null;view.Enabled=false;map.Reset();}};
        if(initial!=null)Select(initial);
        window.ShowDialog(this);onClose(current);if(viewAfter&&current!=null)OpenBuyerDetail(current);
    }
    private sealed class OfflinePinMap:Panel
    {
        private readonly BuyerProperty[] properties;private readonly Action<BuyerProperty> select;
        private BuyerProperty? selected;
        private double centerLat=31.463,centerLon=74.32,zoom=1;private Point? down;private bool moved;
        private readonly List<(RectangleF Rect,BuyerProperty Property)> hits=new();
        // Approximate street reference aligned to the georeferenced city map using Ring Road landmarks.
        private const double North=31.784,South=31.207,West=73.899,East=74.752;
        public OfflinePinMap(BuyerProperty[] rows,Action<BuyerProperty> selection){properties=rows;select=selection;Dock=DockStyle.Fill;Margin=Padding.Empty;BackColor=Color.FromArgb(237,240,229);DoubleBuffered=true;Cursor=Cursors.Hand;AccessibleName="Interactive Lahore reference map with neighborhood markers";
            MouseDown+=(_,e)=>{down=e.Location;moved=false;};MouseMove+=(_,e)=>{if(down is Point d&&e.Button==MouseButtons.Left){int dx=e.X-d.X,dy=e.Y-d.Y;if(Math.Abs(dx)+Math.Abs(dy)>2){moved=true;double s=Scale();centerLon-=dx/s;centerLat+=dy/(s/.852);down=e.Location;Invalidate();}}};
            MouseUp+=(_,e)=>{down=null;if(!moved&&e.Button==MouseButtons.Left){foreach(var hit in hits.AsEnumerable().Reverse())if(hit.Rect.Contains(e.Location)){select(hit.Property);break;}}};MouseWheel+=(_,e)=>Zoom(e.Delta>0?1.25f:.8f);}
        private double Scale()=>Math.Min(Width/.50,Height/(.37/.852))*zoom;
        private PointF Pos(double lat,double lon){double s=Scale();return new((float)(Width/2+(lon-centerLon)*s),(float)(Height/2-(lat-centerLat)*s/.852));}
        public void FocusProperty(BuyerProperty p){selected=p;var c=DemoLocation(p);centerLat=c.Lat;centerLon=c.Lon;zoom=2.8;Invalidate();}
        public void Zoom(float amount){zoom=Math.Clamp(zoom*amount,.75,6);Invalidate();}
        public void Reset(){selected=null;centerLat=31.463;centerLon=74.32;zoom=1;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;hits.Clear();
                        var a=Pos(North,West);var b=Pos(South,East);var coverage=new RectangleF(a.X,a.Y,b.X-a.X,b.Y-a.Y);
            var ca=Pos(31.641,74.074);var cb=Pos(31.357,74.555);var detail=new RectangleF(ca.X,ca.Y,cb.X-ca.X,cb.Y-ca.Y);
            // Draw the regional geography outside the central city coverage, then the
            // more accurate georeferenced city geometry. No raster is scaled here.
            var old=g.Save();g.ExcludeClip(Rectangle.Round(detail));RegionalMapGeometry.Value.Draw(g,coverage);g.Restore(old);
            DetailedMapGeometry.Value.Draw(g,detail);
            using var note=new SolidBrush(Color.FromArgb(73,94,88));using var small=new Font("Segoe UI",9,FontStyle.Regular);
            using var landmarkFont=new Font("Segoe UI",10,FontStyle.Bold);
            foreach(var place in new[]{("LAHORE",31.557,74.34),("Ravi River",31.564,74.251),("Allama Iqbal Airport",31.5216,74.4036),("Raiwind Road",31.377,74.248),("Ring Road",31.606,74.367),("Thokar Niaz Baig",31.470,74.247)}){var at=Pos(place.Item2,place.Item3);if(at.X>15&&at.X<Width-100&&at.Y>68&&at.Y<Height-40){var size=g.MeasureString(place.Item1,landmarkFont);using var bg=new SolidBrush(Color.FromArgb(218,255,255,245));g.FillRectangle(bg,at.X-3,at.Y-2,size.Width+6,size.Height+4);g.DrawString(place.Item1,landmarkFont,note,at);}}            using var titleFont=new Font("Segoe UI",10,FontStyle.Bold);using var textFont=new Font("Segoe UI",9,FontStyle.Bold);using var white=new SolidBrush(Color.White);using var green=new SolidBrush(Color.FromArgb(9,108,76));using var forest=new SolidBrush(Color.FromArgb(20,59,46));using var gold=new SolidBrush(Color.FromArgb(220,155,54));using var border=new Pen(Color.White,2);
            // At city scale cluster listings by scheme; at closer zoom draw individually where they are distinguishable.
            IEnumerable<(BuyerProperty Property,int Count,double Lat,double Lon)> points;
            if(zoom<2.2)points=properties.GroupBy(p=>p.Scheme).Select(group=>{var p=group.First();var c=BuyerNeighborhoods.TryGetValue(p.Scheme,out var found)?found:DemoLocation(p);return(p,group.Count(),c.Item1,c.Item2);});
            else points=properties.Where(p=>selected==null||p.Id!=selected.Id).Select(p=>{var c=DemoLocation(p);return(p,1,c.Lat,c.Lon);});
            var occupied=new List<RectangleF>();
            foreach(var point in points){var pos=Pos(point.Lat,point.Lon);if(pos.X<-30||pos.X>Width+30||pos.Y<20||pos.Y>Height-30)continue;string label=point.Count>1?$"{point.Count}":$"{point.Property.Price}";float w=point.Count>1?35:Math.Max(53,g.MeasureString(label,textFont).Width+12);var r=new RectangleF(pos.X-w/2,pos.Y-14,w,28);if(occupied.Any(x=>x.IntersectsWith(r)))continue;occupied.Add(r);using var path=Rounded(r,12);g.FillPath(green,path);g.DrawPath(border,path);g.DrawString(label,textFont,white,r,new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center});hits.Add((r,point.Property));if(point.Count>1){string area=point.Property.Scheme;var size=g.MeasureString(area,small);var nameRect=new RectangleF(pos.X-size.Width/2,pos.Y+15,size.Width+5,17);g.FillRectangle(white,nameRect);g.DrawString(area,small,note,nameRect.Location);}}
            if(selected is not null){var c=DemoLocation(selected);var p=Pos(c.Lat,c.Lon);var ring=new RectangleF(p.X-19,p.Y-19,38,38);g.FillEllipse(gold,ring);g.DrawEllipse(border,ring);g.FillEllipse(forest,p.X-8,p.Y-8,16,16);var label=$"LH-{selected.Id:0000}  |  {selected.Price}";var size=g.MeasureString(label,titleFont);var r=new RectangleF(Math.Clamp(p.X-size.Width/2-14,5,Math.Max(5,Width-size.Width-28)),p.Y-64,size.Width+28,32);using var path=Rounded(r,8);g.FillPath(forest,path);g.DrawPath(border,path);g.DrawString(label,titleFont,white,r,new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center});hits.Add((r,selected));hits.Add((ring,selected));}
            var key=new RectangleF(12,12,220,54);using(var path=Rounded(key,8)){g.FillPath(white,path);g.DrawString("Lahore / Offline vector map",titleFont,forest,21,18);g.DrawString(zoom<2.2?"Green markers: listing counts":"Green markers: asking prices",small,note,21,39);}
                        // Screen-space scale and north indicator remain legible at every zoom.
            var north=new RectangleF(Width-62,12,48,58);using(var path=Rounded(north,8)){g.FillPath(white,path);g.DrawString("N",titleFont,forest,north.X+17,north.Y+4);g.FillPolygon(forest,new[]{new PointF(north.X+24,north.Y+23),new PointF(north.X+13,north.Y+47),new PointF(north.X+24,north.Y+41),new PointF(north.X+35,north.Y+47)});}
            double kmPerPixel=111.32*.852/Scale();double km=zoom>=3?1:zoom>=1.5?2:5;float px=(float)(km/kmPerPixel);
            var scaleRect=new RectangleF(12,Height-65,px+24,34);using(var path=Rounded(scaleRect,6)){g.FillPath(white,path);using var ruler=new Pen(Color.FromArgb(40,65,57),2);g.DrawLine(ruler,23,Height-42,23+px,Height-42);g.DrawLine(ruler,23,Height-47,23,Height-39);g.DrawLine(ruler,23+px,Height-47,23+px,Height-39);g.DrawString($"{km:0} km",small,note,23,Height-63);}
            g.FillRectangle(white,0,Height-24,Width,24);g.DrawString("© OpenStreetMap contributors / Justinkunimune (Wikimedia, 2025)  |  Approximate neighborhood markers",small,note,8,Height-20);
        }
        private static GraphicsPath Rounded(RectangleF r,float radius){var path=new GraphicsPath();float d=radius*2;path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;}
    }
}
