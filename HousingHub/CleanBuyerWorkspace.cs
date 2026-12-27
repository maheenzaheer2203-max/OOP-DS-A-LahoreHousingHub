namespace HousingHub;

internal sealed partial class MainForm
{
    private static readonly Color SearchSurface=Color.FromArgb(243,242,235);
    private static readonly Color SearchInk=Color.FromArgb(26,44,35);
    private static readonly Color SearchMuted=Color.FromArgb(98,113,104);

    private static Label LightText(string text,float size=11,bool bold=false,bool serif=false,Color? color=null)
        => LuxuryTheme.Text(text,size,color??SearchInk,bold,serif);

    private Button LightButton(string text,Action action,bool primary=false)
    {
        var b=new Button {Text=text,AutoSize=true,Height=35,MinimumSize=new Size(0,34),UseMnemonic=false,FlatStyle=FlatStyle.Flat,
            ForeColor=primary?Color.White:SearchInk,BackColor=primary?LuxuryTheme.Emerald:Color.White,Cursor=Cursors.Hand,Font=new Font("Segoe UI",10,FontStyle.Bold),
            Padding=new Padding(9,0,9,0),Margin=new Padding(0,0,6,0)};
        b.FlatAppearance.BorderColor=primary?LuxuryTheme.Emerald:Color.FromArgb(207,216,208);b.FlatAppearance.MouseOverBackColor=primary?LuxuryTheme.Forest:Color.FromArgb(229,238,228);
        b.Click+=(_,_)=>action();return b;
    }

    private void BuildCleanBuyerSearch(Panel host,bool savedOnly)
    {
        var root=LuxuryTheme.Rows(105,0);root.Margin=Padding.Empty;host.Controls.Add(root);
        var searchBar=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,AutoScroll=false,BackColor=LuxuryTheme.Card,Padding=new Padding(12,7,6,4),Margin=new Padding(0,0,0,12)};
        WorkspaceStyle.Round(searchBar,11);root.Controls.Add(searchBar,0,0);
        TableLayoutPanel Field(string label,int width){
            var field=LuxuryTheme.Rows(24,44);field.Dock=DockStyle.None;field.Width=width;field.Height=70;field.Margin=new Padding(0,0,10,0);field.BackColor=LuxuryTheme.Card;
            field.Controls.Add(BuyerLabel(label,10,LuxuryTheme.Muted,true),0,0);searchBar.Controls.Add(field);return field;
        }
        TextBox TextInput(string name,string value,string placeholder,int width){
            var field=Field(name,width);var input=new TextBox{Text=value,PlaceholderText=placeholder,AccessibleName=name,Dock=DockStyle.Fill,BackColor=LuxuryTheme.Midnight,ForeColor=LuxuryTheme.Ivory,BorderStyle=BorderStyle.FixedSingle,Font=new Font("Segoe UI",11)};field.Controls.Add(input,0,1);return input;
        }
        ComboBox Combo(string name,string value,IEnumerable<string> choices,int width){
            var field=Field(name,width);var combo=new ComboBox {Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=LuxuryTheme.Midnight,ForeColor=LuxuryTheme.Ivory,AccessibleName=name,Font=new Font("Segoe UI",11)};
            combo.Items.AddRange(choices.Cast<object>().ToArray());combo.SelectedItem=value;if(combo.SelectedIndex<0)combo.SelectedIndex=0;field.Controls.Add(combo,0,1);return combo;
        }
        var query=TextInput("Search",buyerQuery,"Scheme, block or property",260);
        var scheme=Combo("Location",buyerScheme,new[]{"All schemes"}.Concat(BuyerInventory.Select(p=>p.Scheme).Distinct().OrderBy(x=>x)),220);
        var kind=Combo("Property type",buyerType,["Any type","House","Plot","Apartment","Commercial"],156);
        var min=TextInput("Min (Lac)",buyerMin==0?"":buyerMin.ToString(),"Any",110);
        var max=TextInput("Max (Lac)",buyerMax==0?"":buyerMax.ToString(),"Any",110);
        var split=LuxuryTheme.Columns(2);split.ColumnStyles[0].Width=43;split.ColumnStyles[1].Width=57;root.Controls.Add(split,0,1);
        var galleryPanel=LuxuryTheme.Rows(54,0);galleryPanel.BackColor=SearchSurface;galleryPanel.Margin=new Padding(0,0,13,0);galleryPanel.Padding=new Padding(9,8,9,7);WorkspaceStyle.Round(galleryPanel,10);split.Controls.Add(galleryPanel,0,0);
        var head=LuxuryTheme.Columns(2);head.ColumnStyles[0].Width=70;head.ColumnStyles[1].Width=30;
        buyerResultCount=LightText("",18,false,true);head.Controls.Add(buyerResultCount,0,0);
        var sortText=LightText(buyerSort,10,false,false,SearchMuted);sortText.TextAlign=ContentAlignment.MiddleRight;head.Controls.Add(sortText,1,0);galleryPanel.Controls.Add(head,0,0);
        var gallery=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,WrapContents=false,FlowDirection=FlowDirection.TopDown,Margin=Padding.Empty,Padding=new Padding(0,0,1,0),BackColor=SearchSurface};galleryPanel.Controls.Add(gallery,0,1);
        var mapWrap=LuxuryTheme.Rows(0,52);mapWrap.BackColor=LuxuryTheme.Card;mapWrap.Padding=new Padding(8,7,8,5);WorkspaceStyle.Round(mapWrap,10);split.Controls.Add(mapWrap,1,0);
        var map=new GeographicMapPanel(FilterBuyer(savedOnly).ToArray(),p=>OpenBuyerDetail(p),OpenRealMap);mapWrap.Controls.Add(map,0,0);
        var mapActions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true,Padding=new Padding(0,4,0,0),Margin=Padding.Empty};
        mapActions.Controls.Add(BuyerButton("Full map",()=>ChangeBuyerTab("Map"),true));
        mapActions.Controls.Add(BuyerButton("Google Maps",()=>OpenRealMap(selectedBuyerProperty??FilterBuyer(savedOnly).FirstOrDefault()??BuyerInventory[0])));
        mapActions.Controls.Add(BuyerButton("+",()=>map.Zoom(1.25f)));mapActions.Controls.Add(BuyerButton("−",()=>map.Zoom(.8f)));mapActions.Controls.Add(BuyerButton("Reset",()=>map.Reset()));mapWrap.Controls.Add(mapActions,0,1);
        void SizeCards(){int width=Math.Max(260,gallery.ClientSize.Width-gallery.Padding.Horizontal-SystemInformation.VerticalScrollBarWidth-2);foreach(Control c in gallery.Controls)if(c is TableLayoutPanel)c.Width=width;}
        gallery.Resize+=(_,_)=>SizeCards();
        void Render(){
            var list=FilterBuyer(savedOnly).ToArray();BuyerClear(gallery);buyerResultCount.Text=$"{list.Length} {(savedOnly?"saved properties":"properties found")}";sortText.Text=buyerSort;
            gallery.SuspendLayout();if(list.Length==0){var empty=LightText("No matching properties. Try resetting filters.",13,false,false,SearchMuted);empty.Dock=DockStyle.None;empty.Size=new Size(280,75);gallery.Controls.Add(empty);}
            foreach(var p in list)gallery.Controls.Add(BuildListPropertyCard(p,()=>{UpdateBuyerCounts();if(savedOnly&&!buyerSaved.Contains(p.Id))Render();},()=>{selectedBuyerProperty=p;map.FocusProperty(p);}));
            SizeCards();gallery.ResumeLayout(true);gallery.AutoScrollPosition=Point.Empty; map.ChangeProperties(list);
        }
        bool Apply(){
            decimal Read(TextBox t){if(string.IsNullOrWhiteSpace(t.Text))return 0;if(!decimal.TryParse(t.Text,out decimal v)||v<0)throw new ArgumentException("Enter a valid non-negative budget in Lac.");return v;}
            try{var lo=Read(min);var hi=Read(max);if(hi>0&&hi<lo)throw new ArgumentException("Maximum budget must be at least the minimum.");
                buyerQuery=query.Text.Trim();buyerScheme=scheme.Text;buyerType=kind.Text;buyerMin=lo;buyerMax=hi;Render();return true;
            }catch(ArgumentException e){MessageBox.Show(this,e.Message,"Search filters");return false;}
        }
        var actions=Field("Search options",340);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=false,Margin=Padding.Empty};
        buttons.Controls.Add(BuyerButton("Search",()=>Apply(),true));
        buttons.Controls.Add(BuyerButton("More filters",()=>{
            using var entry=new EntryForm("Advanced property filters","Apply filters");
            entry.Choice("Exact area (marla)",new decimal[]{0,2.5m,5,10,20,40}.Select(v=>new Choice(v==0?"Any area":v.ToString("0.##"),v)),buyerMarla);
            entry.Choice("Minimum bedrooms",Enumerable.Range(0,7).Select(v=>new Choice(v==0?"Any bedrooms":v.ToString(),v)),buyerBeds);
            entry.Choice("Availability",new[]{"Any status","Ready to move","Possession available","Installments available","Under construction"}.Select(v=>new Choice(v,v)),buyerAvailability);
            entry.Choice("Sort by",new[]{"Recommended","Price: low to high","Price: high to low","Largest area"}.Select(v=>new Choice(v,v)),buyerSort);entry.Finish();
            if(entry.ShowDialog(this)!=DialogResult.OK)return;
            buyerMarla=(decimal)(entry.Selected("Exact area (marla)")??0m);buyerBeds=(int)(entry.Selected("Minimum bedrooms")??0);buyerAvailability=entry.Selected("Availability")?.ToString()??"Any status";buyerSort=entry.Selected("Sort by")?.ToString()??"Recommended";Apply();
        }));
        buttons.Controls.Add(BuyerButton("Reset",()=>{
            buyerQuery="";buyerScheme="All schemes";buyerType="Any type";buyerAvailability="Any status";buyerMin=buyerMax=buyerMarla=0;buyerBeds=0;buyerSort="Recommended";
            query.Clear();scheme.SelectedIndex=0;kind.SelectedIndex=0;min.Clear();max.Clear();Render();
        }));foreach(Button b in buttons.Controls){b.Margin=new Padding(0,0,5,0);b.AutoSize=false;b.Width=b.Text=="More filters"?135:82;b.Height=36;}actions.Controls.Add(buttons,0,1);
        query.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Apply();}};min.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Apply();}};max.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Apply();}};
        kind.SelectionChangeCommitted+=(_,_)=>Apply();scheme.SelectionChangeCommitted+=(_,_)=>Apply();Render();
    }

    private TableLayoutPanel BuildListPropertyCard(BuyerProperty p,Action changed,Action focusMap)
    {
        var card=LuxuryTheme.Columns(2);card.ColumnStyles[0].Width=38;card.ColumnStyles[1].Width=62;
        card.Dock=DockStyle.None;card.Width=520;card.Height=191;card.BackColor=Color.White;card.Margin=new Padding(0,0,0,10);WorkspaceStyle.Round(card,9);
        var photo=LuxuryTheme.Photo(MarketAsset(p.Asset));photo.Margin=new Padding(0);photo.Cursor=Cursors.Hand;photo.Click+=(_,_)=>OpenBuyerDetail(p);card.Controls.Add(photo,0,0);
        var info=LuxuryTheme.Rows(22,34,23,34,25,45);info.BackColor=Color.White;info.Padding=new Padding(11,6,8,3);card.Controls.Add(info,1,0);
        Label ClickText(string text,float size,bool bold=false,bool serif=false,Color? color=null){
            var l=LightText(text,size,bold,serif,color);l.Cursor=Cursors.Hand;l.Click+=(_,_)=>OpenBuyerDetail(p);return l;
        }
        info.Controls.Add(ClickText(p.Type.ToUpperInvariant()+"  •  "+p.Availability,9,true,false,Color.FromArgb(8,110,80)),0,0);
        info.Controls.Add(ClickText(p.Title,13,false,true),0,1);
        info.Controls.Add(ClickText(p.Location,10,false,false,SearchMuted),0,2);
        info.Controls.Add(ClickText(p.Price,19,true,false,Color.FromArgb(8,104,77)),0,3);
        info.Controls.Add(ClickText(p.Area+(p.Beds>0?$"  |  {p.Beds} beds":"")+"  |  Reference photo",9,false,false,SearchMuted),0,4);
        var commands=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=false,Margin=Padding.Empty};
        commands.Controls.Add(LightButton("View",()=>OpenBuyerDetail(p),true));Button? save=null;Button? comp=null;
        save=LightButton(buyerSaved.Contains(p.Id)?"Saved":"Save",()=>{if(!buyerSaved.Add(p.Id))buyerSaved.Remove(p.Id);save!.Text=buyerSaved.Contains(p.Id)?"Saved":"Save";changed();});
        comp=LightButton(buyerCompared.Contains(p.Id)?"Added":"Compare",()=>{ToggleCompare(p);comp!.Text=buyerCompared.Contains(p.Id)?"Added":"Compare";changed();});
        commands.Controls.Add(save);commands.Controls.Add(comp);commands.Controls.Add(LightButton("Map",focusMap));info.Controls.Add(commands,0,5);
        return card;
    }

    private void BuildGeographicMapPage(Panel host)
    {
        var layout=LuxuryTheme.Rows(48,0,50);host.Controls.Add(layout);
        layout.Controls.Add(BuyerLabel("Explore Lahore neighborhoods",20,LuxuryTheme.Ivory,false,true),0,0);
        var split=LuxuryTheme.Columns(2);split.ColumnStyles[0].Width=76;split.ColumnStyles[1].Width=24;layout.Controls.Add(split,0,1);
        var map=new GeographicMapPanel(BuyerInventory,p=>OpenBuyerDetail(p),OpenRealMap);split.Controls.Add(map,0,0);
        var side=LuxuryTheme.Rows(45,0);side.BackColor=SearchSurface;side.Margin=new Padding(10,0,0,0);side.Padding=new Padding(10,8,7,6);side.Controls.Add(LightText("Housing schemes",17,false,true),0,0);split.Controls.Add(side,1,0);
        var list=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,WrapContents=false,FlowDirection=FlowDirection.TopDown,BackColor=SearchSurface};side.Controls.Add(list,0,1);
        foreach(var g in BuyerInventory.GroupBy(p=>p.Scheme).OrderBy(x=>x.Key)){
            var p=g.First();var item=LuxuryTheme.Rows(27,23,37);item.Dock=DockStyle.None;item.Width=270;item.Height=94;item.Padding=new Padding(7,5,4,0);item.BackColor=Color.White;item.Margin=new Padding(0,0,0,7);
            item.Controls.Add(LightText(g.Key,12,true),0,0);item.Controls.Add(LightText($"{g.Count()} listings  •  From PKR {g.Min(x=>x.Lac):0.##} Lac",9,false,false,SearchMuted),0,1);
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};buttons.Controls.Add(LightButton("Locate",()=>{selectedBuyerProperty=p;map.FocusProperty(p);},true));buttons.Controls.Add(LightButton("Google Maps",()=>OpenRealMap(p)));item.Controls.Add(buttons,0,2);list.Controls.Add(item);
        }
        list.Resize+=(_,_)=>{foreach(Control c in list.Controls)c.Width=Math.Max(200,list.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-3);};
        var controls=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true};controls.Controls.Add(BuyerButton("Explore properties",()=>ChangeBuyerTab("Explore"),true));controls.Controls.Add(BuyerButton("Zoom +",()=>map.Zoom(1.25f)));controls.Controls.Add(BuyerButton("Zoom −",()=>map.Zoom(.8f)));controls.Controls.Add(BuyerButton("Reset view",()=>map.Reset()));controls.Controls.Add(BuyerButton("Open Google Maps",()=>OpenRealMap(selectedBuyerProperty??BuyerInventory[0])));layout.Controls.Add(controls,0,2);
    }
}
