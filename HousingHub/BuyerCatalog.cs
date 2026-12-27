using System.Drawing.Drawing2D;

namespace HousingHub;

internal sealed partial class MainForm
{
    // Stable, deterministic demonstration data. The original 24 IDs remain unchanged.
    private static BuyerProperty[] ExpandBuyerInventory(BuyerProperty[] seed)
    {
        // Illustrative asking-price anchors, informed by public Lahore listing ranges (Dec 2026).
        // They are not live quotations or appraisals. Preserve all IDs and sample user state.
        decimal[] anchors=[950,210,340,450,108,270,2850,325,295,220,160,135,625,75,210,130,475,950,42,510,375,145,310,850];
        seed=seed.Select(p=>p with {Lac=anchors[p.Id-1]}).ToArray();
        var result=seed.ToList(); var rng=new Random(260126);
        string[] house=["Contemporary family home","Elegant double-storey residence","Designer residence with garden","Modern detached family house","Premium corner residence"];
        string[] plot=["Residential plot on paved street","Park-facing residential land","Corner residential plot","Residential development plot","Boulevard-facing residential land"];
        string[] apartment=["Bright apartment with balcony","Contemporary city apartment","Executive family apartment","Modern serviced residence","Premium apartment with city views"];
        string[] commercial=["High-street commercial space","Modern office suite","Commercial investment unit","Retail space with frontage","Business district commercial unit"];
        for(int id=25;id<=300;id++){
            var basis=seed[(id-25)%seed.Length]; var group=basis.Type switch{"House"=>house,"Plot"=>plot,"Apartment"=>apartment,_=>commercial};
            decimal[] sizes=basis.Type switch{
                "House" when basis.Scheme.StartsWith("DHA")=>[10,20,20,20,40],
                "House"=>[5,5,10,10,20],
                "Plot" when basis.Scheme=="Al Kabir Town"=>[3,3,5,5,7,8],
                "Plot" when basis.Scheme=="DHA Phase 9 Town"=>[5,5,5,8,10],
                "Plot" when basis.Scheme=="DHA Phase 9 Prism"=>[5,10,20,20,20],
                "Plot" when basis.Scheme=="Bahria Orchard"=>[3,5,5,10,20],
                "Plot"=>[5,5,10,10,20],
                "Apartment" when basis.Scheme=="Askari XI"=>[8,9,10,10],
                "Apartment"=>[3,4,5,6,7,8],
                _=>[2,3,4,4,6,8]};
            decimal size=sizes[rng.Next(sizes.Length)];
            int beds=basis.Type=="House"?Math.Clamp((int)(size/4)+2,3,6):basis.Type=="Apartment"?Math.Clamp((int)(size/2),1,4):0;
            string availability=basis.Type=="Plot"?(rng.Next(3)==0?"Installments available":"Possession available"):(rng.Next(4)==0?"Under construction":rng.Next(4)==0?"Installments available":"Ready to move");
            double variation=.88+rng.NextDouble()*.24;
            double sizeRatio=(double)(size/basis.Marla);
            // Normalize the unusually premium 2-kanal DHA 8 villa for smaller house sizes.
            decimal basePrice=basis.Id==7&&size<40?950m:basis.Lac;
            double ratio=basis.Id==7&&size<40?(double)(size/20m):sizeRatio;
            double exponent=basis.Type=="House"?1.05:basis.Type=="Plot"?0.95:0.92;
            decimal amount=basePrice*(decimal)Math.Pow(ratio,exponent)*(decimal)variation;
            if(availability=="Under construction")amount*=0.88m;
            else if(availability=="Installments available")amount*=0.94m;
            // Market listings normally quote sensible lakh increments, not random-looking precision.
            decimal step=amount>=1000?25:amount>=100?5:1;
            amount=Math.Max(25,Math.Round(amount/step,0,MidpointRounding.AwayFromZero)*step);
            string asset=basis.Type switch{"House"=>new[]{"villa","townhouse","reference-villa"}[rng.Next(3)],"Plot"=>new[]{"plot","garden-plot","reference-plot"}[rng.Next(3)],"Apartment"=>new[]{"apartments","reference-apartment"}[rng.Next(2)],_=>"retail"};
            result.Add(basis with {Id=id,Title=group[rng.Next(group.Length)],Marla=size,Beds=beds,Lac=amount,Asset=asset,Availability=availability});
        }
        return result.Select(p=>p with {Dealer=PropertyContact.SampleDesk(p.Scheme,p.Block)}).ToArray();
    }


    private bool mapFromSaved;
    private static readonly Color CatalogSurface=Color.FromArgb(244,246,243);
    private void ShowCatalogPin(BuyerProperty p,bool saved=false){selectedBuyerProperty=p;mapFromSaved=saved;ChangeBuyerTab("Map");}

    // Internal asking prices use lakh for the original model; buyers enter PKR.
    private static decimal ParseBuyerBudget(string text)
    {
        string v=text.Trim().ToLowerInvariant().Replace("pkr","").Replace("rs.","").Replace("rs","").Replace(",","").Trim();
        if(v.Length==0)return 0;
        decimal scale=0.00001m;
        foreach(var suffix in new[]{("crore",100m),("cr",100m),("lakh",1m),("lac",1m),("million",10m),("m",10m)})
            if(v.EndsWith(suffix.Item1)){scale=suffix.Item2;v=v[..^suffix.Item1.Length].Trim();break;}
        if(!decimal.TryParse(v,System.Globalization.NumberStyles.Number,System.Globalization.CultureInfo.InvariantCulture,out decimal n)||n<0||n>10000000000000m)
            throw new ArgumentException("Enter a valid non-negative amount in PKR.");
        return n*scale;
    }
    private void BuildPropertyCatalog(Panel host,bool savedOnly)
    {
        const int rowHeight=341;
        var root=LuxuryTheme.Rows(137,42,0,46);root.BackColor=CatalogSurface;root.Padding=new Padding(5,7,5,6);host.Controls.Add(root);
        var filters=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=7,RowCount=4,BackColor=Color.White,Padding=new Padding(10,9,10,5),Margin=new Padding(0,0,0,9)};
        foreach(float w in new[]{22f,18f,13f,16f,16f,9f,6f})filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,w));
        filters.RowStyles.Add(new RowStyle(SizeType.Absolute,24));filters.RowStyles.Add(new RowStyle(SizeType.Absolute,31));filters.RowStyles.Add(new RowStyle(SizeType.Absolute,24));filters.RowStyles.Add(new RowStyle(SizeType.Absolute,31));WorkspaceStyle.Round(filters,8);root.Controls.Add(filters,0,0);
        void Caption(string t,int col,int row=0){var l=LightText(t,9,true,false,SearchMuted);l.Margin=new Padding(0,0,7,0);filters.Controls.Add(l,col,row);}
        TextBox Input(string label,int col,string value,string hint){Caption(label,col);var t=new TextBox{Text=value,PlaceholderText=hint,AccessibleName=label,BorderStyle=BorderStyle.FixedSingle,Font=new Font("Segoe UI",11),Dock=DockStyle.Fill,Margin=new Padding(0,0,9,0),ForeColor=SearchInk};filters.Controls.Add(t,col,1);return t;}
        ComboBox ChoiceBox(string label,int col,string value,IEnumerable<string> choices,int row=0){Caption(label,col,row);var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,Margin=new Padding(0,0,9,0),Font=new Font("Segoe UI",11),AccessibleName=label,ForeColor=SearchInk};c.Items.AddRange(choices.Cast<object>().ToArray());c.SelectedItem=value;if(c.SelectedIndex<0)c.SelectedIndex=0;filters.Controls.Add(c,col,row+1);return c;}
        var query=Input("Search properties",0,buyerQuery,"Scheme, block or listing");
        var scheme=ChoiceBox("Housing scheme",1,buyerScheme,new[]{"All schemes"}.Concat(BuyerInventory.Select(p=>p.Scheme).Distinct().Order()));
        var type=ChoiceBox("Property type",2,buyerType,new[]{"Any type","House","Plot","Apartment","Commercial"});
        var min=Input("Min price (Rs.)",3,buyerMin==0?"":(buyerMin*100000m).ToString("N0"),"No minimum");var max=Input("Max price (Rs.)",4,buyerMax==0?"":(buyerMax*100000m).ToString("N0"),"No maximum"); var status=ChoiceBox("Availability",0,buyerAvailability,new[]{"Any status"}.Concat(BuyerInventory.Select(p=>p.Availability).Distinct().Order()),2); string SizeLabel(decimal size)=>size==0?"Any size":size==20?"1 Kanal":size==40?"2 Kanal":size.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+" Marla"; var sizes=new decimal[]{0,2.5m,3,5,7,10,20,40}.Concat(BuyerInventory.Select(p=>p.Marla)).Append(buyerMarla).Distinct().Order().ToDictionary(SizeLabel); var area=ChoiceBox("Property size (exact)",1,SizeLabel(buyerMarla),sizes.Keys,2); var beds=ChoiceBox("Minimum bedrooms",2,buyerBeds==0?"Any":buyerBeds.ToString(),new[]{"Any","1","2","3","4","5","6"},2); var filterNote=LightText("Enter PKR (e.g. 5,000,000) or 50 lac.",9,false,false,SearchMuted);filters.Controls.Add(filterNote,3,3);filters.SetColumnSpan(filterNote,4);
        var toolbar=LuxuryTheme.Columns(2);toolbar.ColumnStyles[0].Width=57;toolbar.ColumnStyles[1].Width=43;toolbar.Margin=Padding.Empty;toolbar.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.Controls.Add(toolbar,0,1);
        buyerResultCount=LightText("",17,true,false);buyerResultCount.TextAlign=ContentAlignment.TopLeft;buyerResultCount.Padding=new Padding(4,8,0,0);toolbar.Controls.Add(buyerResultCount,0,0);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Margin=Padding.Empty,Padding=new Padding(0,4,0,0)};toolbar.Controls.Add(actions,1,0);
        var sort=new ComboBox{Width=185,DropDownStyle=ComboBoxStyle.DropDownList,Font=new Font("Segoe UI",10),Margin=new Padding(0,3,8,0),AccessibleName="Sort listings"};sort.Items.AddRange(new object[]{"Recommended","Price: low to high","Price: high to low","Largest area"});sort.SelectedItem=buyerSort;
        // One continuous catalogue; materialize only cards near the viewport so 300 photos
        // remain quick to browse without pages or loading hundreds of controls at startup.
        var grid=new Panel{AccessibleName="Property catalogue",Dock=DockStyle.Fill,AutoScroll=true,BackColor=CatalogSurface,Margin=Padding.Empty};
        root.Controls.Add(grid,0,2);
        var range=LightText("",10,false,false,SearchMuted);range.TextAlign=ContentAlignment.MiddleLeft;range.Padding=new Padding(8,0,0,0);root.Controls.Add(range,0,3);
        BuyerProperty[] list=[];
        var visibleCards=new Dictionary<int,TableLayoutPanel>();
        bool layingOut=false;
        void RenderWindow()
        {
            if(layingOut||grid.IsDisposed)return;
            layingOut=true;
            try{
                int cols=grid.ClientSize.Width>=1220?4:grid.ClientSize.Width>=900?3:2;
                int cardWidth=Math.Max(230,(grid.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-5)/cols-12);
                int totalRows=(list.Length+cols-1)/cols;
                var extent=new Size(0,totalRows*rowHeight+3);
                if(grid.AutoScrollMinSize!=extent)grid.AutoScrollMinSize=extent;
                var offset=grid.AutoScrollPosition;
                int top=Math.Max(0,-offset.Y);
                int first=Math.Max(0,(top/rowHeight-1)*cols);
                int last=Math.Min(list.Length,((top+Math.Max(1,grid.ClientSize.Height))/rowHeight+2)*cols);
                grid.SuspendLayout();
                foreach(int index in visibleCards.Keys.Where(i=>i<first||i>=last).ToArray()){visibleCards[index].Dispose();visibleCards.Remove(index);}
                for(int i=first;i<last;i++){
                    if(!visibleCards.TryGetValue(i,out var card)){
                        var p=list[i];
                        card=BuildCatalogCard(p,()=>{UpdateBuyerCounts();if(savedOnly&&!buyerSaved.Contains(p.Id))Render();},()=>ShowCatalogPin(p,savedOnly));
                        visibleCards.Add(i,card);grid.Controls.Add(card);
                    }
                    card.Width=cardWidth;
                    card.Location=new Point((i%cols)*(cardWidth+12)+offset.X,(i/cols)*rowHeight+2+offset.Y);
                }
                grid.ResumeLayout(false);
                range.Text=list.Length==0?"No matching listings":$"All {list.Length} matching listings  |  Scroll to explore";
            }finally{layingOut=false;}
        }
        grid.Resize+=(_,_)=>RenderWindow();
        grid.Scroll+=(_,_)=>RenderWindow();
        grid.MouseWheel+=(_,_)=>{if(grid.IsHandleCreated)grid.BeginInvoke((Action)RenderWindow);};
        void Render(){
            list=FilterBuyer(savedOnly).ToArray();
            buyerResultCount.Text=$"{list.Length} {(savedOnly?"saved listings":"properties found")}";
            layingOut=true;
            grid.SuspendLayout();BuyerClear(grid);visibleCards.Clear();grid.AutoScrollPosition=Point.Empty;grid.ResumeLayout(false);
            layingOut=false;
            if(list.Length==0){var empty=LightText("No properties match. Try adjusting your filters.",14);empty.Dock=DockStyle.None;empty.Size=new Size(420,70);grid.Controls.Add(empty);}
            RenderWindow();
        }
        bool suppress=false;
        var debounce=new System.Windows.Forms.Timer{Interval=350};
        root.Disposed+=(_,_)=>debounce.Dispose();
        decimal Read(TextBox t)=>ParseBuyerBudget(t.Text);
        bool Apply(){if(suppress)return false;debounce.Stop();try{var lo=Read(min);var hi=Read(max);if(max.Text.Trim().Length>0&&hi<lo)throw new ArgumentException("Maximum price must be at least the minimum.");buyerQuery=query.Text.Trim();buyerScheme=scheme.Text;buyerType=type.Text;buyerMin=lo;buyerMax=hi;buyerAvailability=status.Text;buyerMarla=sizes[area.Text];buyerBeds=beds.Text=="Any"?0:int.Parse(beds.Text);buyerSort=sort.Text;filterNote.ForeColor=SearchMuted;filterNote.Text="Filters update automatically. Prices in PKR.";Render();return true;}catch(ArgumentException e){filterNote.ForeColor=Color.Firebrick;filterNote.Text=e.Message;return false;}}
        debounce.Tick+=(_,_)=>Apply();
        Button search=LightButton("Search",()=>Apply(),true);search.Dock=DockStyle.Fill;search.Margin=new Padding(0,0,7,0);filters.Controls.Add(search,5,1);
        var reset=LightButton("Reset",()=>{suppress=true;query.Clear();min.Clear();max.Clear();scheme.SelectedIndex=type.SelectedIndex=sort.SelectedIndex=status.SelectedIndex=area.SelectedIndex=beds.SelectedIndex=0;suppress=false;Apply();});reset.Dock=DockStyle.Fill;reset.Padding=Padding.Empty;reset.Margin=Padding.Empty;filters.Controls.Add(reset,6,1);
        actions.Controls.Add(LightButton("Map view",()=>{if(Apply()){selectedBuyerProperty=null;mapFromSaved=savedOnly;ChangeBuyerTab("Map");}}));actions.Controls.Add(sort);
        foreach(var input in new[]{query,min,max}){input.TextChanged+=(_,_)=>{if(!suppress){debounce.Stop();debounce.Start();}};input.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Apply();}};}
        foreach(var box in new[]{sort,scheme,type,status,area,beds})box.SelectionChangeCommitted+=(_,_)=>Apply();
        Render();
    }
    private TableLayoutPanel BuildCatalogCard(BuyerProperty p,Action changed,Action map)
    {
        var card=LuxuryTheme.Rows(156,0);card.Dock=DockStyle.None;card.AccessibleName=$"Listing {p.Id}";card.Width=330;card.Height=328;card.BackColor=Color.White;card.Margin=new Padding(0,0,12,13);WorkspaceStyle.Round(card,10);
        var photo=LuxuryTheme.Photo(GalleryPhoto(p,0));photo.Cursor=Cursors.Hand;photo.Click+=(_,_)=>OpenBuyerDetail(p);card.Controls.Add(photo,0,0);
        var tag=LightText((p.IsSample?"SAMPLE  |  ":"")+p.Type.ToUpperInvariant(),9,true);tag.Dock=DockStyle.None;tag.BackColor=Color.White;tag.Size=new Size(p.IsSample?190:p.Type=="Commercial"?135:117,28);tag.Location=new Point(9,9);tag.TextAlign=ContentAlignment.MiddleCenter;photo.Controls.Add(tag);
        var body=LuxuryTheme.Rows(36,25,22,23,40);body.Padding=new Padding(12,5,8,5);body.BackColor=Color.White;card.Controls.Add(body,0,1);
        var price=LightText(p.Price,18,true,false,Color.FromArgb(14,100,72));price.TextAlign=ContentAlignment.MiddleLeft;price.Padding=Padding.Empty;body.Controls.Add(price,0,0);
        var title=LightText(p.Title,12,true);title.Cursor=Cursors.Hand;title.Click+=(_,_)=>OpenBuyerDetail(p);body.Controls.Add(title,0,1);
        body.Controls.Add(LightText(p.Location,10,false,false,SearchMuted),0,2);
        body.Controls.Add(LightText(p.Area+(p.Beds>0?$"  |  {p.Beds} beds":"")+"  |  "+p.Availability,9,false,false,SearchMuted),0,3);
        var buttons=LuxuryTheme.Columns(4);buttons.ColumnStyles[0].Width=26;buttons.ColumnStyles[1].Width=21;buttons.ColumnStyles[2].Width=31;buttons.ColumnStyles[3].Width=22;body.Controls.Add(buttons,0,4);
        void SetButton(Button b,int i){b.Dock=DockStyle.Fill;b.Padding=Padding.Empty;b.AutoSize=false;b.MinimumSize=Size.Empty;b.Font=new Font("Segoe UI",9,FontStyle.Bold);b.Margin=new Padding(0,0,3,4);buttons.Controls.Add(b,i,0);}
        SetButton(LightButton("View",()=>OpenBuyerDetail(p),true),0);Button? save=null,comp=null;
        save=LightButton(buyerSaved.Contains(p.Id)?"Saved":"Save",()=>{if(!buyerSaved.Add(p.Id))buyerSaved.Remove(p.Id);save!.Text=buyerSaved.Contains(p.Id)?"Saved":"Save";changed();});SetButton(save,1);
        comp=LightButton(buyerCompared.Contains(p.Id)?"Added":"Compare",()=>{ToggleCompare(p);comp!.Text=buyerCompared.Contains(p.Id)?"Added":"Compare";changed();});SetButton(comp,2);SetButton(LightButton("Map",map),3);
        return card;
    }

    private Control BuildPropertyPhotoGallery(BuyerProperty p)
    {
        var container=LuxuryTheme.Rows(0,102,36);container.BackColor=Color.White;var photoHost=LuxuryTheme.Panel(Color.White);container.Controls.Add(photoHost,0,0);
        int count=!p.IsSample?Math.Max(1,p.Photos.Length):6;var thumbs=LuxuryTheme.Columns(count);thumbs.Margin=new Padding(0,7,0,3);container.Controls.Add(thumbs,0,1);var bar=LuxuryTheme.Columns(3);bar.ColumnStyles[0].Width=27;bar.ColumnStyles[1].Width=46;bar.ColumnStyles[2].Width=27;container.Controls.Add(bar,0,2);
        int current=0;var images=new Image?[count];for(int i=0;i<count;i++)images[i]=GalleryPhoto(p,i);var counter=BuyerLabel("",10,SearchInk,true);counter.TextAlign=ContentAlignment.MiddleCenter;bar.Controls.Add(counter,1,0);
        void SelectPhoto(int i){current=(i+count)%count;BuyerClear(photoHost);var img=images[current];var photo=LuxuryTheme.Photo(img is null?null:new Bitmap(img));photoHost.Controls.Add(photo);counter.Text=!p.IsSample&&p.Photos.Length==0?"No photographs supplied":$"Photo {current+1} of {count}";for(int j=0;j<count;j++)thumbs.Controls[j].BackColor=j==current?Color.FromArgb(9,105,78):Color.White;}
        for(int i=0;i<count;i++){int idx=i;var border=new Panel{Dock=DockStyle.Fill,Padding=new Padding(3),BackColor=Color.White,Margin=new Padding(0,0,5,0)};var img=images[i];var thumbnail=LuxuryTheme.Photo(img is null?null:new Bitmap(img));thumbnail.Cursor=Cursors.Hand;thumbnail.AccessibleName=$"Show photo {i+1}";thumbnail.Click+=(_,_)=>SelectPhoto(idx);border.Controls.Add(thumbnail);thumbs.Controls.Add(border,i,0);}
        var prev=BuyerButton("Previous photo",()=>SelectPhoto(current-1));prev.Dock=DockStyle.Fill;bar.Controls.Add(prev,0,0);var next=BuyerButton("Next photo",()=>SelectPhoto(current+1));next.Dock=DockStyle.Fill;bar.Controls.Add(next,2,0);container.Disposed+=(_,_)=>{foreach(var img in images)img?.Dispose();};SelectPhoto(0);return container;
    }

    private static Image? GalleryPhoto(BuyerProperty p,int i)
    {
        if(!p.IsSample){if(i>=p.Photos.Length)return null;try{using var image=Image.FromFile(p.Photos[i]);return new Bitmap(image);}catch(Exception e)when(e is IOException or ArgumentException or UnauthorizedAccessException){return null;}}
        // A single contact sheet provides six distinct illustrative views for each property category.
        if(i==0)return MarketAsset(p.Asset);
        using var sheet=MarketAsset("gallery-contact-sheet");
        if(sheet is not null){int col=p.Type switch{"House"=>0,"Plot"=>1,"Apartment"=>2,_=>3};int[] rows=[0,227,425,619,805,952,1086];int x=col*sheet.Width/4+2,y=rows[i]*sheet.Height/1086+2;int w=(col+1)*sheet.Width/4-x-2,h=rows[i+1]*sheet.Height/1086-y-2;var cell=new Bitmap(w,h);using var g=Graphics.FromImage(cell);g.DrawImage(sheet,new Rectangle(0,0,w,h),new Rectangle(x,y,w,h),GraphicsUnit.Pixel);return cell;}
        string[] fallback=p.Type switch{"House"=>[p.Asset,"villa","townhouse","reference-villa","neighborhood","garden-plot"],"Plot"=>[p.Asset,"plot","garden-plot","reference-plot","neighborhood","townhouse"],"Apartment"=>[p.Asset,"apartments","reference-apartment","retail","neighborhood","villa"],_=>[p.Asset,"retail","apartments","reference-apartment","neighborhood","townhouse"]};return MarketAsset(fallback[i]);
    }
}
