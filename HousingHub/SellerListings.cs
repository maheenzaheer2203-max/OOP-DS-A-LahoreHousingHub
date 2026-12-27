using System.Globalization;

namespace HousingHub;

internal sealed partial class MainForm
{
    private TableLayoutPanel SellerCard(SellerListing p,bool compact=false)
    {
        var card=LuxuryTheme.Rows(compact?116:145,31,28,22,24,0);card.Dock=DockStyle.None;card.Width=330;card.Height=compact?282:305;card.BackColor=Color.White;card.Margin=new Padding(0,0,10,10);WorkspaceStyle.Round(card,8);
        var photo=LuxuryTheme.Photo(SellerPhoto(p));photo.Cursor=Cursors.Hand;photo.Click+=(_,_)=>ViewSellerListing(p);card.Controls.Add(photo,0,0);
        var tag=LightText(p.Status,9,true,false,p.Status switch{"Pending review"=>Color.FromArgb(147,95,17),"Archived"=>SearchMuted,"Reserved"=>Color.FromArgb(29,93,139),_=>SellerGreen});tag.Dock=DockStyle.None;tag.Size=new Size(126,26);tag.BackColor=Color.White;tag.Location=new Point(9,9);tag.TextAlign=ContentAlignment.MiddleCenter;photo.Controls.Add(tag);
        Label Info(string t,float f,bool strong=false,Color? color=null){var l=LightText(t,f,strong,false,color);l.Padding=new Padding(10,0,5,0);l.TextAlign=ContentAlignment.MiddleLeft;return l;}
        card.Controls.Add(Info(p.Price,16,true,SellerGreen),0,1);card.Controls.Add(Info(p.Title,11,true),0,2);card.Controls.Add(Info(p.Scheme+" / "+p.Block,10,false,SearchMuted),0,3);card.Controls.Add(Info($"{p.Area}  |  {p.Views:N0} views  |  {SellerLeadCount(p.Id)} inquiries",9,false,SearchMuted),0,4);
        var controls=LuxuryTheme.Columns(compact?2:3);controls.Padding=new Padding(7,1,4,4);card.Controls.Add(controls,0,5);
        void ButtonAt(string label,Action action,int i,bool primary=false){var b=LightButton(label,action,primary);b.Dock=DockStyle.Fill;b.AutoSize=false;b.MinimumSize=Size.Empty;b.Font=new Font("Segoe UI",9,FontStyle.Bold);b.Margin=new Padding(0,0,4,1);controls.Controls.Add(b,i,0);}
        ButtonAt("View",()=>ViewSellerListing(p),0,true);ButtonAt("Edit",()=>EditSellerListing(p),1);if(!compact)ButtonAt("Remove",()=>RemoveSellerListing(p),2);return card;
    }
    private void BuildSellerListings(Panel host)
    {
        var layout=LuxuryTheme.Rows(61,40,0);host.Controls.Add(layout);
        var filter=LuxuryTheme.Columns(4);filter.ColumnStyles[0].Width=13;filter.ColumnStyles[1].Width=45;filter.ColumnStyles[2].Width=24;filter.ColumnStyles[3].Width=18;filter.Padding=new Padding(5,8,5,8);filter.BackColor=Color.White;layout.Controls.Add(filter,0,0);
        var query=new TextBox{Dock=DockStyle.Fill,PlaceholderText="Search title, scheme or property type",Font=new Font("Segoe UI",11),Margin=new Padding(4,4,9,4)};var searchLabel=LightText("Search properties",10,true);searchLabel.TextAlign=ContentAlignment.MiddleLeft;searchLabel.Padding=new Padding(6,0,0,0);filter.Controls.Add(searchLabel,0,0);filter.Controls.Add(query,1,0);
        var state=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,Font=new Font("Segoe UI",11),Margin=new Padding(0,4,9,4)};state.Items.AddRange(new[]{"All statuses"}.Concat(SellerStatuses).Cast<object>().ToArray());state.SelectedIndex=0;filter.Controls.Add(state,2,0);
        var add=LightButton("+ Add property",()=>EditSellerListing(null),true);add.Dock=DockStyle.Fill;add.Margin=new Padding(1,4,1,4);filter.Controls.Add(add,3,0);
        var count=LightText("",15,true);count.Padding=new Padding(6,0,0,0);count.TextAlign=ContentAlignment.MiddleLeft;layout.Controls.Add(count,0,1);
        var grid=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,WrapContents=true,BackColor=CatalogSurface,Padding=new Padding(4,3,2,1)};layout.Controls.Add(grid,0,2);
        void Render(){BuyerClear(grid);var rows=seller.Listings.Where(p=>(state.SelectedIndex==0||p.Status==state.Text)&&(p.Title+" "+p.Scheme+" "+p.Type).Contains(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)).OrderByDescending(p=>p.Id).ToArray();count.Text=$"{rows.Length} of {seller.Listings.Count} properties";foreach(var p in rows)grid.Controls.Add(SellerCard(p));if(rows.Length==0){var empty=LightText("No listings match your filters.",12,false,false,SearchMuted);empty.Dock=DockStyle.None;empty.Size=new Size(450,50);grid.Controls.Add(empty);}}
        query.TextChanged+=(_,_)=>Render();state.SelectedIndexChanged+=(_,_)=>Render();Render();
    }

    private void EditSellerListing(SellerListing? existing)
    {
        using var dialog=new Form{Text=existing==null?"Add property":"Edit property",Size=new Size(780,730),MinimumSize=new Size(650,620),StartPosition=FormStartPosition.CenterParent,BackColor=Color.White,Font=Font,AutoScroll=true,MinimizeBox=false,MaximizeBox=false};
        var root=LuxuryTheme.Rows(46,42,42,42,42,42,42,42,42,78,47,52);root.Dock=DockStyle.Top;root.Height=619;root.Padding=new Padding(18,9,18,6);dialog.Controls.Add(root);
        root.Controls.Add(LightText(existing==null?"Create a property listing":"Edit your property listing",19,true),0,0);
        void Field(int row,string label,Control input){var r=LuxuryTheme.Columns(2);r.ColumnStyles[0].Width=32;r.ColumnStyles[1].Width=68;r.RowStyles.Add(new RowStyle(SizeType.Percent,100));r.Padding=new Padding(0,3,0,3);var l=LightText(label,11,true);l.TextAlign=ContentAlignment.MiddleLeft;r.Controls.Add(l,0,0);input.Dock=DockStyle.Fill;input.Margin=new Padding(0,1,2,1);r.Controls.Add(input,1,0);root.Controls.Add(r,0,row);}
        var title=new TextBox{Text=existing?.Title??"",MaxLength=100};Field(1,"Property title",title);
        ComboBox Choice(string[] options,string? value){var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};c.Items.AddRange(options.Cast<object>().ToArray());c.SelectedItem=value??options[0];if(c.SelectedIndex<0)c.SelectedIndex=0;return c;}
        var type=Choice(SellerTypes,existing?.Type);Field(2,"Property type",type);
        var scheme=Choice(BuyerNeighborhoods.Keys.OrderBy(s=>s).ToArray(),existing?.Scheme);Field(3,"Housing scheme",scheme);
        var block=new TextBox{Text=existing?.Block??"",MaxLength=75};Field(4,"Block / phase",block);
        var amount=new TextBox{Text=existing==null?"":(existing.Lac*100000m).ToString("0",CultureInfo.InvariantCulture),PlaceholderText="Enter PKR, e.g. 15000000 or 1.5 crore"};Field(5,"Asking price (PKR)",amount);
        var area=new NumericUpDown{Minimum=0.1m,Maximum=500,DecimalPlaces=1,Value=existing?.Marla??5,AccessibleName="Area in marla"};Field(6,"Area (marla)",area);
        var beds=new NumericUpDown{Minimum=0,Maximum=20,Value=existing?.Beds??0,AccessibleName="Bedrooms"};Field(7,"Bedrooms",beds);
        var state=Choice(SellerStatuses,existing?.Status??"Pending review");Field(8,"Listing status",state);
        var desc=new TextBox{Text=existing?.Description??"",Multiline=true,MaxLength=500,ScrollBars=ScrollBars.Vertical};Field(9,"Description",desc);
        string[] photos=existing?.Photos??[];
        var photoBar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};var photoCount=LightText($"{photos.Length} selected (up to 6)",10,false,false,SearchMuted);photoCount.Dock=DockStyle.None;photoCount.Size=new Size(250,34);photoCount.TextAlign=ContentAlignment.MiddleLeft;
        photoBar.Controls.Add(LightButton("Choose photos",()=>{using var picker=new OpenFileDialog{Title="Select property images",Filter="Images|*.jpg;*.jpeg;*.png;*.bmp",Multiselect=true};if(picker.ShowDialog(dialog)==DialogResult.OK){photos=picker.FileNames.Take(6).ToArray();photoCount.Text=$"{photos.Length} selected (up to 6)";}}));photoBar.Controls.Add(photoCount);Field(10,"Photos",photoBar);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(0,6,0,0)};root.Controls.Add(actions,0,11);
        actions.Controls.Add(LightButton("Save property",()=>{
            try{if(string.IsNullOrWhiteSpace(title.Text)||string.IsNullOrWhiteSpace(block.Text))throw new ArgumentException("Enter a property title and block.");decimal price=ParseBuyerBudget(amount.Text);if(price<=0)throw new ArgumentException("Enter a positive asking price.");var p=existing??new SellerListing{Id=seller.Listings.Select(x=>x.Id).DefaultIfEmpty(0).Max()+1};p.Title=title.Text.Trim();p.Type=type.Text;p.Scheme=scheme.Text;p.Block=block.Text.Trim();p.Marla=area.Value;p.Beds=(int)beds.Value;p.Lac=price;p.Status=state.Text;p.Description=desc.Text.Trim();p.Photos=photos;p.Asset=p.Type switch{"Plot"=>"reference-plot","Apartment"=>"reference-apartment","Commercial"=>"retail",_=>"reference-villa"};if(existing==null||p.SharedId>0)SubmitSellerListing(p);if(existing==null)seller.Listings.Add(p);SaveSeller();dialog.DialogResult=DialogResult.OK;dialog.Close();}catch(Exception ex)when(ex is ArgumentException or IOException or UnauthorizedAccessException){MessageBox.Show(dialog,ex.Message,"Property details");}
        },true));actions.Controls.Add(LightButton("Back",()=>dialog.Close()));if(dialog.ShowDialog(this)==DialogResult.OK)ChangeSellerTab("My listings");
    }
    private void ViewSellerListing(SellerListing p)
    {
        using var dialog=new Form{Text=p.Title,Size=new Size(1060,690),MinimumSize=new Size(850,560),StartPosition=FormStartPosition.CenterParent,BackColor=Color.White,Font=Font};
        var root=LuxuryTheme.Rows(60,0,50);root.Padding=new Padding(15);dialog.Controls.Add(root);root.Controls.Add(LightText(p.Title,19,true),0,0);
        var split=LuxuryTheme.Columns(2);split.ColumnStyles[0].Width=59;split.ColumnStyles[1].Width=41;root.Controls.Add(split,0,1);split.Controls.Add(LuxuryTheme.Photo(SellerPhoto(p)),0,0);
        var info=LuxuryTheme.Rows(53,38,35,35,0,40);info.Padding=new Padding(14,5,4,7);split.Controls.Add(info,1,0);info.Controls.Add(LightText(p.Price,22,true,false,SellerGreen),0,0);info.Controls.Add(LightText(p.Scheme+" / "+p.Block,12,true),0,1);info.Controls.Add(LightText(p.Area+" | "+p.Type+" | "+p.Status,11),0,2);info.Controls.Add(LightText($"{p.Views:N0} views  |  {SellerLeadCount(p.Id)} inquiries",11,false,false,SearchMuted),0,3);info.Controls.Add(LightText(p.Description,12),0,4);info.Controls.Add(LightText(p.Photos.Length>0?"Locally selected photo":"Reference photo • sample listing",9,false,false,SearchMuted),0,5);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(0,4,0,0)};root.Controls.Add(actions,0,2);actions.Controls.Add(LightButton("Back",()=>dialog.Close()));actions.Controls.Add(LightButton("Edit listing",()=>{dialog.Close();EditSellerListing(p);},true));actions.Controls.Add(LightButton("Open Google Maps",()=>OpenGoogleUrl("https://www.google.com/maps/search/?api=1&query="+Uri.EscapeDataString(p.Scheme+" "+p.Block+", Lahore, Pakistan"))));dialog.ShowDialog(this);
    }
    private void RemoveSellerListing(SellerListing p)
    {
        if(MessageBox.Show(this,"Remove this listing and its related inquiry/document records?","Remove property",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;if(p.SharedId>0){var shared=LocalMarketplace.Load();shared.Review(p.SharedId,"Archived");shared.Save();}seller.Listings.Remove(p);seller.Leads.RemoveAll(l=>l.ListingId==p.Id);seller.Documents.RemoveAll(d=>d.ListingId==p.Id);SaveSeller();ChangeSellerTab("My listings");
    }
}
