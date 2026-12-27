using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Data;
using System.Text.Json;

namespace HousingHub;

internal sealed partial class MainForm
{
    private sealed record BuyerProperty(int Id,string Title,string Type,string Scheme,string Block,decimal Marla,int Beds,
        decimal Lac,string Asset,string Availability,string Dealer,string Feature,int X,int Y)
    {
        public string[] Photos {get;init;}=[];
        public bool IsSample => Id <= 300;
        public string Price => "PKR " + (Lac>=100 ? (Lac/100m).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+" Crore" : Lac.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+" Lakh");
        public string Area => Marla==20?"1 Kanal":Marla==40?"2 Kanal":$"{Marla:0.##} Marla";
        public string Location => $"{Scheme} / {Block}";
    }
    private sealed record BuyerMessage(string From,string Text);
    private static readonly BuyerProperty[] BuyerSeed = [
        new(1,"Contemporary family residence","House","DHA Phase 6","Block J",20,5,845,"reference-villa","Ready to move","Hassan Estates","Corner residence",82,37),
        new(2,"Premium residential plot","Plot","Bahria Town","Sector C",10,0,185,"reference-plot","Possession available","Urban Key Realty","Wide road access",30,78),
        new(3,"Skyline two-bedroom apartment","Apartment","Gulberg III","Main Boulevard",5.8m,2,240,"reference-apartment","Ready to move","The Property Desk","City-facing balcony",52,24),
        new(4,"Modern garden home","House","Lake City","Sector M-7",10,4,420,"townhouse","Ready to move","Hassan Estates","Garden facing",43,85),
        new(5,"Park-facing residential plot","Plot","Park View City","Jasmine Block",5,0,79,"garden-plot","Installments available","Urban Key Realty","Park facing",29,55),
        new(6,"Mixed-use commercial suite","Commercial","Johar Town","Block G",4.4m,0,275,"retail","Ready to move","The Property Desk","High street frontage",38,49),
        new(7,"Architect-designed luxury villa","House","DHA Phase 8","Block U",40,6,1580,"villa","Ready to move","Hassan Estates","Private lawn",88,27),
        new(8,"Corner plot on 60 ft boulevard","Plot","DHA Phase 9 Prism","Block Q",20,0,295,"plot","Possession available","Urban Key Realty","Corner plot",79,69),
        new(9,"Executive apartment with balcony","Apartment","Askari XI","Sector B",8,3,385,"apartments","Ready to move","The Property Desk","Secure community",74,21),
        new(10,"Turnkey five-marla home","House","Bahria Town","Sector D",5,3,215,"townhouse","Ready to move","Hassan Estates","Furnished option",24,83),
        new(11,"Residential investment plot","Plot","LDA Avenue I","Block M",10,0,145,"reference-plot","Possession available","Urban Key Realty","Near main road",21,66),
        new(12,"Boutique studio apartment","Apartment","Gulberg III","MM Alam Road",2.5m,1,118,"apartments","Installments available","The Property Desk","Serviced amenities",55,22),
        new(13,"Commercial corner shop","Commercial","DHA Phase 6","Commercial Area",4,0,625,"retail","Ready to move","Hassan Estates","High visibility",85,41),
        new(14,"Five-marla residential land","Plot","Al Kabir Town","Phase II",5,0,63,"garden-plot","Installments available","Urban Key Realty","Near park",15,88),
        new(15,"Modern three-bedroom townhouse","House","Park View City","Tulip Block",5,3,198,"townhouse","Under construction","Hassan Estates","Community living",26,59),
        new(16,"Family apartment near amenities","Apartment","Johar Town","Block R",6,3,295,"reference-apartment","Ready to move","The Property Desk","Elevator access",41,52),
        new(17,"Residential plot in gated community","Plot","Lake City","Sector M-3",20,0,310,"plot","Possession available","Urban Key Realty","Green belt",46,82),
        new(18,"Luxury five-bedroom villa","House","DHA Phase 5","Block K",20,5,980,"villa","Ready to move","Hassan Estates","Double-height living",72,43),
        new(19,"Five-marla installment plot","Plot","Bahria Orchard","Phase IV",5,0,58,"garden-plot","Installments available","Urban Key Realty","Payment plan",19,91),
        new(20,"Premium office space","Commercial","Gulberg III","Business District",6,0,550,"retail","Ready to move","The Property Desk","Modern business suite",58,29),
        new(21,"Compact family home","House","Valencia Town","Block H",10,4,365,"townhouse","Ready to move","Hassan Estates","Near amenities",38,71),
        new(22,"New residential plot","Plot","DHA Phase 9 Town","Block C",5,0,165,"plot","Possession available","Urban Key Realty","Residential street",77,58),
        new(23,"Executive two-bedroom apartment","Apartment","DHA Phase 8","Commercial District",5,2,320,"apartments","Under construction","The Property Desk","Terrace",90,34),
        new(24,"Commercial boulevard plot","Commercial","Lake City","Main Boulevard",8,0,490,"reference-plot","Installments available","Urban Key Realty","Main boulevard",48,88)
    ];
    private static readonly BuyerProperty[] SeedInventory = ExpandBuyerInventory(BuyerSeed);
    private BuyerProperty[] BuyerInventory = SeedInventory;
    private readonly HashSet<int> buyerSaved = new() { 2,5,12 };
    private readonly HashSet<int> buyerCompared = new();
    private readonly HashSet<int> buyerConfirmed = new();
    private readonly HashSet<int> buyerDocsRequested = new();
    private readonly Dictionary<int,List<BuyerMessage>> buyerMessages = new();
    private readonly Dictionary<int,List<BuyerMessage>> assistantMessages = new();
    private Panel? buyerContent;
    private Label? buyerResultCount;
    private Label? buyerNavSummary,buyerSavedMetric,buyerCompareMetric;
    private Action? refreshBuyer;
    private BuyerProperty? selectedBuyerProperty;
    private string buyerTab="Explore";
    private string buyerQuery="";
    private string buyerType="Any type", buyerScheme="All schemes", buyerAvailability="Any status";
    private decimal buyerMin=0,buyerMax=0,buyerMarla=0;
    private int buyerBeds=0;
    private string buyerSort="Recommended";
    private sealed record PreviewState(int[] Saved,int[] Compared,int[] Confirmed,int[] DocumentRequests,Dictionary<int,List<BuyerMessage>> DealerMessages,Dictionary<int,List<BuyerMessage>> AssistantMessages);
    private string BuyerStatePath => LocalAccountStore.ProfilePath(user,"buyer-preview-state.json");
    private void LoadBuyerState(){
        try{
            if(!File.Exists(BuyerStatePath))return;
            var state=JsonSerializer.Deserialize<PreviewState>(File.ReadAllText(BuyerStatePath));
            if(state is null)return;
            buyerSaved.Clear();buyerSaved.UnionWith(state.Saved);
            buyerCompared.Clear();buyerCompared.UnionWith(state.Compared.Take(4));
            buyerConfirmed.Clear();buyerConfirmed.UnionWith(state.Confirmed);
            buyerDocsRequested.Clear();buyerDocsRequested.UnionWith(state.DocumentRequests);
            buyerMessages.Clear();foreach(var item in state.DealerMessages)buyerMessages[item.Key]=item.Value;
            assistantMessages.Clear();foreach(var item in state.AssistantMessages)assistantMessages[item.Key]=item.Value;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or NullReferenceException){ status.Text="Preview data could not be loaded; using initial sample data."; }
    }
    private void SaveBuyerState(){
        if(!offlineDashboardPreview||user.Role!=Role.Buyer)return;
        try{File.WriteAllText(BuyerStatePath,JsonSerializer.Serialize(new PreviewState(buyerSaved.ToArray(),buyerCompared.ToArray(),buyerConfirmed.ToArray(),buyerDocsRequested.ToArray(),buyerMessages,assistantMessages)));}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){status.Text="Preview state could not be saved.";}
    }

    private static Button BuyerButton(string text,Action action,bool primary=false)
    {
        var b=new Button { Text=text, UseMnemonic=false, AutoSize=true, Height=36, MinimumSize=new Size(0,35),
            FlatStyle=FlatStyle.Flat, Cursor=Cursors.Hand, ForeColor=primary?Color.White:SearchInk,
            BackColor=primary?LuxuryTheme.Emerald:Color.White, Font=new Font("Segoe UI",10,FontStyle.Bold), Margin=new Padding(0,0,7,6), Padding=new Padding(9,0,9,0) };
        b.FlatAppearance.BorderColor=primary?LuxuryTheme.Emerald:Color.FromArgb(197,215,205);
        b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(5,91,65):Color.FromArgb(229,239,232);
        b.Click+=(_,_)=>action(); return b;
    }
    private static Label BuyerLabel(string text,float size=11,Color? color=null,bool bold=false,bool serif=false)
        => LuxuryTheme.Text(text,size,color??SearchInk,bold,serif);
    private static void BuyerClear(Control c) { foreach(Control item in c.Controls.Cast<Control>().ToArray()) item.Dispose(); }
    private void UpdateBuyerCounts(){
        if(buyerNavSummary!=null)buyerNavSummary.Text=BuyerInventory.Length.ToString(); if(buyerSavedMetric!=null)buyerSavedMetric.Text=buyerSaved.Count.ToString(); if(buyerCompareMetric!=null)buyerCompareMetric.Text=buyerCompared.Count.ToString();
        SaveBuyerState();
    }
    private void ChangeBuyerTab(string tab) {buyerTab=tab; refreshBuyer?.Invoke();}
    internal void OpenBuyerMapPreview(){if(offlineDashboardPreview&&PreviewRole==Role.Buyer)buyerTab="Map";}
    internal void OpenBuyerDevelopmentPreview(){if(offlineDashboardPreview&&PreviewRole==Role.Buyer)buyerTab="Developments";}
    private Panel BuyerWorkspace()
    {
        LoadSharedCatalogue();if(AppMode.Live){buyerSaved.Clear();buyerCompared.Clear();} LoadBuyerState(); if(!AppMode.Live) FormClosed+=(_,_)=>SaveBuyerState();
        var (page,_,oldGrid)=Page("Buyer dashboard",false); var old=oldGrid.Parent!;page.Controls.Remove(old);old.Dispose();
        page.BackColor=CatalogSurface;page.Padding=new Padding(16,8,16,8);
        var root=LuxuryTheme.Rows(94,50,0);root.BackColor=CatalogSurface;page.Controls.Add(root);
        var titleRow=LuxuryTheme.Columns(2);titleRow.ColumnStyles[0].Width=54;titleRow.ColumnStyles[1].Width=46;
        var headlines=LuxuryTheme.Rows(48,30);headlines.Padding=new Padding(5,4,0,0);
        var pageTitle=LightText("Explore properties",21,true);pageTitle.TextAlign=ContentAlignment.MiddleLeft;headlines.Controls.Add(pageTitle,0,0);
        var pageSubtitle=LightText("Find your next home across Lahore.",11,false,false,SearchMuted);headlines.Controls.Add(pageSubtitle,0,1);titleRow.Controls.Add(headlines,0,0);
        var metrics=LuxuryTheme.Columns(3);metrics.Margin=new Padding(9,0,0,4);titleRow.Controls.Add(metrics,1,0);
        Label Metric(string caption,int col,Action? click=null){var c=LuxuryTheme.Rows(39,27);c.BackColor=Color.White;c.Padding=new Padding(11,4,7,3);c.Margin=new Padding(0,0,col==2?0:8,0);WorkspaceStyle.Round(c,7);var value=LightText("",16,true,false,Color.FromArgb(11,101,73));value.TextAlign=ContentAlignment.MiddleLeft;c.Controls.Add(value,0,0);var t=LightText(caption,9,false,false,SearchMuted);c.Controls.Add(t,0,1);metrics.Controls.Add(c,col,0);if(click!=null){c.Cursor=value.Cursor=t.Cursor=Cursors.Hand;c.Click+=(_,_)=>click();value.Click+=(_,_)=>click();t.Click+=(_,_)=>click();}return value;}
        buyerNavSummary=Metric("Properties",0,()=>ChangeBuyerTab("Explore"));buyerSavedMetric=Metric("Saved",1,()=>ChangeBuyerTab("Saved"));buyerCompareMetric=Metric("Comparing",2,()=>ChangeBuyerTab("Compare"));
        root.Controls.Add(titleRow,0,0);
        var tabs=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true,BackColor=Color.White,Padding=new Padding(6,5,4,2),Margin=new Padding(0,0,0,5)};
        var tabButtons=new Dictionary<string,Button>();
        foreach(var item in new[]{("Explore","Explore"),("Map","Map"),("Saved","Saved"),("Compare","Compare"),("Dealers","Dealers"),("Messages","Messages"),("Developments","Developments"),("Market insights","Market insights"),("Property assistant","Property assistant")}){
            string tab=item.Item1;var b=new Button{Text=item.Item2,AutoSize=true,Height=35,MinimumSize=new Size(72,35),UseMnemonic=false,FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=SearchInk,Font=new Font("Segoe UI",10,FontStyle.Bold),Cursor=Cursors.Hand,Margin=new Padding(0,0,5,0),Padding=new Padding(11,0,11,0)};
            b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(230,240,233);b.Click+=(_,_)=>{if(tab=="Map"){mapFromSaved=buyerTab=="Saved";selectedBuyerProperty=null;}ChangeBuyerTab(tab);};tabButtons.Add(tab,b);tabs.Controls.Add(b); 
        }
        root.Controls.Add(tabs,0,1);
        buyerContent=LuxuryTheme.Panel(CatalogSurface);root.Controls.Add(buyerContent,0,2);
        refreshBuyer=()=>{
            if(buyerContent.IsDisposed)return;
            buyerContent.SuspendLayout();BuyerClear(buyerContent);
            pageTitle.Text=buyerTab switch{"Explore"=>"Explore properties","Map"=>"Property map","Saved"=>"Saved properties","Compare"=>"Compare properties","Dealers"=>"Find property dealers","Messages"=>"Your messages","Developments"=>"Area developments","Market insights"=>"Market insights",_=>"Property assistant"};
            pageSubtitle.Text=buyerTab switch{"Explore"=>"Browse 300 sample properties and published seller listings.","Map"=>"Locate a listing and explore its real neighborhood.","Saved"=>"Your shortlist, ready whenever you need it.","Compare"=>"Review your shortlisted properties side by side.","Dealers"=>"Find the assigned desk or registered dealer by housing scheme and block.","Messages"=>"Manage your property conversations.","Developments"=>"Discover developments near selected properties.","Market insights"=>"Understand the published catalogue at a glance.",_=>"Ask about properties, payments, and documents."};
            buyerContent.BackColor=CatalogSurface;
            foreach(var item in tabButtons){bool active=item.Key==buyerTab;item.Value.BackColor=active?Color.FromArgb(7,111,80):Color.White;item.Value.ForeColor=active?Color.White:SearchInk;item.Value.FlatAppearance.MouseOverBackColor=active?Color.FromArgb(5,91,65):Color.FromArgb(230,240,233);}
            if(AppMode.Live&&BuyerInventory.Length==0&&buyerTab is ("Messages" or "Property assistant" or "Map")){var empty=LuxuryTheme.Rows(70,50,0);empty.Controls.Add(LightText("No properties have been published yet.",17,true),0,0);if(buyerTab=="Map")empty.Controls.Add(LightButton("Open Lahore in Google Maps",()=>OpenGoogleUrl("https://www.google.com/maps/search/?api=1&query=Lahore%2C+Pakistan"),true),0,1);buyerContent.Controls.Add(empty);}
            else switch(buyerTab){
                case "Explore":case "Saved":BuildPropertyCatalog(buyerContent,buyerTab=="Saved");break;
                case "Compare":BuildBuyerComparison(buyerContent);break;
                case "Dealers":BuildBuyerDealerDirectory(buyerContent);break;
                case "Map":BuildPinMapPage(buyerContent);break;
                case "Developments":BuildBuyerDevelopments(buyerContent);break;
                case "Market insights":BuildModernBuyerInsights(buyerContent);break;
                case "Messages":case "Property assistant":BuildBuyerMessages(buyerContent,buyerTab=="Property assistant");break;
            }
            UpdateBuyerCounts();buyerContent.ResumeLayout(true);
        };
        page.Tag=(Func<Task>)(()=>{refreshBuyer();return Task.CompletedTask;});return page;
    }

    private IEnumerable<BuyerProperty> FilterBuyer(bool savedOnly)
    {
        var rows=BuyerInventory.Where(p=>(!savedOnly||buyerSaved.Contains(p.Id))&&
            (buyerQuery.Length==0||buyerQuery.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).All(word=>($"LH-{p.Id:0000} {p.Title} {p.Scheme} {p.Block} {p.Type} {p.Feature} {p.Dealer}").Contains(word,StringComparison.OrdinalIgnoreCase)))&&
            (buyerType=="Any type"||p.Type==buyerType)&&(buyerScheme=="All schemes"||p.Scheme==buyerScheme)&&
            (buyerAvailability=="Any status"||p.Availability==buyerAvailability)&&p.Lac>=buyerMin&&(buyerMax<=0||p.Lac<=buyerMax)&&
            (buyerMarla==0||p.Marla==buyerMarla)&&p.Beds>=buyerBeds);
        return buyerSort switch {"Price: low to high"=>rows.OrderBy(p=>p.Lac),"Price: high to low"=>rows.OrderByDescending(p=>p.Lac),"Largest area"=>rows.OrderByDescending(p=>p.Marla),_=>rows};
    }
    private void BuildBuyerSearch(Panel host,bool savedOnly)
    {
        var layout=LuxuryTheme.Columns(3);layout.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,268);
        layout.ColumnStyles[1]=new ColumnStyle(SizeType.Percent,67);layout.ColumnStyles[2]=new ColumnStyle(SizeType.Percent,33);host.Controls.Add(layout);
        var filters=new FlowLayoutPanel { Dock=DockStyle.Fill,AutoScroll=true,WrapContents=false,FlowDirection=FlowDirection.TopDown,BackColor=Color.White,Padding=new Padding(13,12,9,10),Margin=new Padding(0,0,10,0) };
        layout.Controls.Add(filters,0,0);
        Label FLabel(string name,float size=10){var l=BuyerLabel(name,size,SearchMuted,true);l.Dock=DockStyle.None;l.Size=new Size(210,28);l.Margin=new Padding(0,5,0,0);filters.Controls.Add(l);return l;}
        TextBox Input(string name,string value,string hint){
            FLabel(name);var t=new TextBox { Text=value,PlaceholderText=hint,AccessibleName=name,Width=207,BackColor=CatalogSurface,ForeColor=SearchInk,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(0,0,0,2)};filters.Controls.Add(t);return t;
        }
        ComboBox ChoiceBox(string label,string value,IEnumerable<string> choices){
            FLabel(label);var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=207,AccessibleName=label,BackColor=CatalogSurface,ForeColor=SearchInk,FlatStyle=FlatStyle.Flat};c.Items.AddRange(choices.Cast<object>().ToArray());c.SelectedItem=value;if(c.SelectedIndex<0)c.SelectedIndex=0;filters.Controls.Add(c);return c;
        }
        FLabel(savedOnly?"Saved filters":"Filters",14).ForeColor=SearchInk;
        var search=Input("Keyword",buyerQuery,"Property, scheme, block");
        var type=ChoiceBox("Property type",buyerType,["Any type","House","Plot","Apartment","Commercial"]);
        var scheme=ChoiceBox("Housing scheme",buyerScheme,new[]{"All schemes"}.Concat(BuyerInventory.Select(p=>p.Scheme).Distinct().OrderBy(x=>x)));
        var min=Input("Min price (Lac)",buyerMin==0?"":buyerMin.ToString(),"No minimum");
        var max=Input("Max price (Lac)",buyerMax==0?"":buyerMax.ToString(),"No maximum");
        var area=ChoiceBox("Exact area (marla)",buyerMarla.ToString("0.##"),["0","2.5","5","10","20","40"]);
        var beds=ChoiceBox("Minimum bedrooms",buyerBeds.ToString(),["0","1","2","3","4","5","6"]);
        var availability=ChoiceBox("Property status",buyerAvailability,["Any status","Ready to move","Possession available","Installments available","Under construction"]);
        var sort=ChoiceBox("Sort by",buyerSort,["Recommended","Price: low to high","Price: high to low","Largest area"]);
        var results=LuxuryTheme.Rows(49,0);results.Margin=new Padding(0,0,10,0);layout.Controls.Add(results,1,0);
        var heading=LuxuryTheme.Columns(2);heading.ColumnStyles[0].Width=72;heading.ColumnStyles[1].Width=28;
        buyerResultCount=BuyerLabel("",16,SearchInk,false,true);heading.Controls.Add(buyerResultCount,0,0);
        var catalogLabel=BuyerLabel("SAMPLE CATALOGUE",9,SearchMuted,true);catalogLabel.TextAlign=ContentAlignment.MiddleRight;heading.Controls.Add(catalogLabel,1,0);
        results.Controls.Add(heading,0,0);
        var gallery=new FlowLayoutPanel { Dock=DockStyle.Fill,AutoScroll=true,WrapContents=true,FlowDirection=FlowDirection.LeftToRight,BackColor=CatalogSurface,Margin=Padding.Empty,Padding=new Padding(0,0,3,0)};results.Controls.Add(gallery,0,1);
        var mapSide=LuxuryTheme.Rows(36,0,41,42,42);mapSide.BackColor=Color.White;mapSide.Padding=new Padding(10,6,10,8);layout.Controls.Add(mapSide,2,0);
        mapSide.Controls.Add(BuyerLabel("Explore the map",15,SearchInk,false,true),0,0);
        BuyerMapCanvas map=new(FilterBuyer(savedOnly).ToArray(),p=>OpenBuyerDetail(p));
        mapSide.Controls.Add(map,0,1);
        var instructions=BuyerLabel("Select a numbered pin. Schematic locations, not surveyed boundaries.",9,SearchMuted);mapSide.Controls.Add(instructions,0,2);
        var full=BuyerButton("Open map workspace",()=>ChangeBuyerTab("Map"),true);full.Dock=DockStyle.Fill;mapSide.Controls.Add(full,0,3);
        var real=BuyerButton("Open real neighborhood map",()=>OpenRealMap(selectedBuyerProperty??FilterBuyer(savedOnly).FirstOrDefault()??BuyerInventory[0]));real.Dock=DockStyle.Fill;mapSide.Controls.Add(real,0,4);
        void Sizes(){int columns=gallery.ClientSize.Width>=560?2:1;int w=Math.Max(210,(gallery.ClientSize.Width-gallery.Padding.Horizontal-SystemInformation.VerticalScrollBarWidth)/columns-10);foreach(Control c in gallery.Controls)if(c is TableLayoutPanel)c.Width=w;}
        gallery.Resize+=(_,_)=>Sizes();
        void Render(){
            var list=FilterBuyer(savedOnly).ToArray();BuyerClear(gallery);buyerResultCount.Text=$"{list.Length} {(savedOnly?"saved":"matching")} properties";
            map.ChangeProperties(list);gallery.SuspendLayout();
            if(list.Length==0){var empty=BuyerLabel("No matching properties. Try clearing filters.",13,SearchMuted);empty.Dock=DockStyle.None;empty.Size=new Size(300,90);gallery.Controls.Add(empty);}
            foreach(var p in list)gallery.Controls.Add(CreateBuyerCard(p,()=>{UpdateBuyerCounts();if(savedOnly&&!buyerSaved.Contains(p.Id))Render();}));
            Sizes();gallery.ResumeLayout(true);gallery.AutoScrollPosition=Point.Empty;
        }
        void Apply(){
            decimal Read(TextBox t){if(string.IsNullOrWhiteSpace(t.Text))return 0;if(!decimal.TryParse(t.Text,out decimal v)||v<0)throw new ArgumentException("Enter non-negative price amounts in Lac.");return v;}
            try{var lo=Read(min);var hi=Read(max);if(hi>0&&hi<lo)throw new ArgumentException("Maximum price must be at least the minimum.");
                buyerMin=lo;buyerMax=hi;buyerQuery=search.Text.Trim();buyerType=type.Text;buyerScheme=scheme.Text;buyerAvailability=availability.Text;
                buyerMarla=decimal.Parse(area.Text);buyerBeds=int.Parse(beds.Text);buyerSort=sort.Text;Render();}
            catch(ArgumentException ex){MessageBox.Show(this,ex.Message,"Property filters");}
        }
        var apply=BuyerButton("Apply filters",Apply,true);apply.Width=207;apply.AutoSize=false;filters.Controls.Add(apply);
        var reset=BuyerButton("Reset filters",()=>{buyerQuery="";buyerType="Any type";buyerScheme="All schemes";buyerAvailability="Any status";buyerMin=buyerMax=buyerMarla=0;buyerBeds=0;buyerSort="Recommended";refreshBuyer?.Invoke();});reset.AutoSize=false;reset.Width=207;filters.Controls.Add(reset); filters.Controls.SetChildIndex(apply,filters.Controls.IndexOf(max)+1); filters.Controls.SetChildIndex(reset,filters.Controls.IndexOf(apply)+1);
        search.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Apply();}};
        type.SelectionChangeCommitted+=(_,_)=>Apply();scheme.SelectionChangeCommitted+=(_,_)=>Apply();area.SelectionChangeCommitted+=(_,_)=>Apply();beds.SelectionChangeCommitted+=(_,_)=>Apply();availability.SelectionChangeCommitted+=(_,_)=>Apply();sort.SelectionChangeCommitted+=(_,_)=>Apply();
        Render();
    }
    private TableLayoutPanel CreateBuyerCard(BuyerProperty p,Action changed)
    {
        var card=LuxuryTheme.Rows(145,24,30,23,24,38,45);
        card.Dock=DockStyle.None;card.Width=315;card.Height=329;card.BackColor=Color.White;card.Margin=new Padding(0,0,10,10);WorkspaceStyle.Round(card,9);
        var photo=LuxuryTheme.Photo(GalleryPhoto(p,0));photo.Cursor=Cursors.Hand;photo.Click+=(_,_)=>OpenBuyerDetail(p);card.Controls.Add(photo,0,0);
        Label Info(string text,float size,Color color,bool bold=false,bool serif=false){var l=BuyerLabel(text,size,color,bold,serif);l.Padding=new Padding(10,0,6,0);l.Cursor=Cursors.Hand;l.Click+=(_,_)=>OpenBuyerDetail(p);return l;}
        card.Controls.Add(Info(p.Type.ToUpperInvariant()+"  /  "+p.Availability+"  /  REF PHOTO",9,Color.FromArgb(9,105,78),true),0,1);
        card.Controls.Add(Info(p.Title,13,SearchInk,false,true),0,2);
        card.Controls.Add(Info(p.Location,10,SearchMuted),0,3);
        card.Controls.Add(Info(p.Area+(p.Beds>0?$"  |  {p.Beds} beds":"")+"  |  "+p.Feature,9,SearchMuted),0,4);
        card.Controls.Add(Info(p.Price,17,Color.FromArgb(9,105,78),true),0,5);
        var row=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(8,0,0,0),Margin=Padding.Empty};
        var open=BuyerButton("View",()=>OpenBuyerDetail(p),true);Button? save=null;Button? comp=null;
        save=BuyerButton(buyerSaved.Contains(p.Id)?"Saved":"Save",()=>{if(!buyerSaved.Add(p.Id))buyerSaved.Remove(p.Id);save!.Text=buyerSaved.Contains(p.Id)?"Saved":"Save";changed();});
        comp=BuyerButton(buyerCompared.Contains(p.Id)?"Added":"Compare",()=>{ToggleCompare(p);comp!.Text=buyerCompared.Contains(p.Id)?"Added":"Compare";changed();});
        row.Controls.Add(open);row.Controls.Add(save);row.Controls.Add(comp);card.Controls.Add(row,0,6);
        return card;
    }
    private void ToggleCompare(BuyerProperty p)
    {
        if(buyerCompared.Contains(p.Id))buyerCompared.Remove(p.Id);
        else if(buyerCompared.Count<4)buyerCompared.Add(p.Id);
        else MessageBox.Show(this,"Select up to four properties. Remove one from the comparison first.","Compare properties");
        UpdateBuyerCounts();
    }
    private static string GoogleNeighborhoodUrl(BuyerProperty p)
        => "https://www.google.com/maps/search/?api=1&query="+Uri.EscapeDataString(p.Scheme+" "+p.Block+", Lahore, Pakistan");

    private void OpenRealMap(BuyerProperty p)
    {
        // Open the real Google Maps in the user's default web browser, as in the original preview.
        OpenGoogleUrl(GoogleNeighborhoodUrl(p));
    }

    private void BuildBuyerComparison(Panel host)
    {
        var layout=LuxuryTheme.Rows(45,0,48);host.Controls.Add(layout);
        layout.Controls.Add(BuyerLabel("Compare your shortlisted properties",19,SearchInk,false,true),0,0);
        var rows=BuyerInventory.Where(p=>buyerCompared.Contains(p.Id)).ToArray();
        if(rows.Length==0){layout.Controls.Add(BuyerLabel("Add properties to Compare from the Explore cards. Compare up to four listings side by side.",14,SearchMuted),0,1);}
        else{
            var table=LuxuryTheme.Columns(rows.Length+1);table.ColumnStyles[0].Width=20;for(int i=1;i<=rows.Length;i++)table.ColumnStyles[i].Width=80f/rows.Length;
            var container=new Panel{Dock=DockStyle.Fill,AutoScroll=true};layout.Controls.Add(container,0,1);table.Dock=DockStyle.Top;table.Height=672;container.Controls.Add(table);
            var labels=LuxuryTheme.Rows(150,55,41,41,41,41,41,41,41,41,41,41,39);
            labels.BackColor=Color.White;labels.Margin=new Padding(0,0,7,0);labels.Padding=new Padding(10,4,4,4);
            foreach(var (label,index) in new[]{"PROPERTY","Listing","Asking price","Scheme / block","Type","Size","Bedrooms","Availability","Feature","Dealer","Price per Marla","20% down payment","36-month balance"}.Select((v,i)=>(v,i)))labels.Controls.Add(BuyerLabel(label,10,SearchMuted,true),0,index);
            table.Controls.Add(labels,0,0);
            for(int i=0;i<rows.Length;i++){
                var p=rows[i];var col=LuxuryTheme.Rows(150,55,41,41,41,41,41,41,41,41,41,41,39);col.BackColor=Color.White;col.Margin=new Padding(0,0,7,0);col.Controls.Add(LuxuryTheme.Photo(GalleryPhoto(p,0)),0,0);
                string[] vals=[p.Title,p.Price,p.Location,p.Type,p.Area,p.Beds.ToString(),p.Availability,p.Feature,p.Dealer,$"PKR {p.Lac/p.Marla:0.##} Lac",$"PKR {p.Lac*.2m:0.##} Lac",$"PKR {p.Lac*.8m/36:0.##} Lac/mo"];
                for(int j=0;j<vals.Length;j++){var l=BuyerLabel(vals[j],j==1?14:10,j==1?Color.FromArgb(9,105,78):SearchInk,j==1,j==0);l.Padding=new Padding(9,3,5,2);col.Controls.Add(l,0,j+1);}
                table.Controls.Add(col,i+1,0);
            }
        }
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true};buttons.Controls.Add(BuyerButton("Browse more",()=>ChangeBuyerTab("Explore"),true));
        buttons.Controls.Add(BuyerButton("Clear comparison",()=>{buyerCompared.Clear();refreshBuyer?.Invoke();}));
        foreach(var p in rows)buttons.Controls.Add(BuyerButton($"View #{p.Id}",()=>OpenBuyerDetail(p)));
        layout.Controls.Add(buttons,0,2);
    }
    private void BuildBuyerMapPage(Panel host){
        var layout=LuxuryTheme.Rows(43,0,50);host.Controls.Add(layout);
        layout.Controls.Add(BuyerLabel("Lahore property map  /  interactive preview",19,SearchInk,false,true),0,0);
        var split=LuxuryTheme.Columns(2);split.ColumnStyles[0].Width=72;split.ColumnStyles[1].Width=28;layout.Controls.Add(split,0,1);
        var map=new BuyerMapCanvas(BuyerInventory,p=>{selectedBuyerProperty=p;OpenBuyerDetail(p);});split.Controls.Add(map,0,0);
        var side=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,WrapContents=false,FlowDirection=FlowDirection.TopDown,BackColor=Color.White,Padding=new Padding(12),Margin=new Padding(10,0,0,0)};split.Controls.Add(side,1,0);
        foreach(var p in BuyerInventory){var b=BuyerButton($"#{p.Id}  {p.Scheme}  |  {p.Price}",()=>OpenBuyerDetail(p));b.AutoSize=false;b.Width=286;b.Height=38;side.Controls.Add(b);}
        var footer=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};footer.Controls.Add(BuyerButton("Zoom +",()=>map.Zoom(1.25f)));footer.Controls.Add(BuyerButton("Zoom -",()=>map.Zoom(.8f)));footer.Controls.Add(BuyerButton("Reset view",()=>map.Reset()));
        footer.Controls.Add(BuyerButton("Open real neighborhood map",()=>OpenRealMap(selectedBuyerProperty??BuyerInventory[0]),true));
        var note=BuyerLabel("  Neighborhood reference | pins are not exact locations",10,SearchMuted);note.Dock=DockStyle.None;note.Size=new Size(330,34);footer.Controls.Add(note);layout.Controls.Add(footer,0,2);
    }
    private sealed class BuyerMapCanvas:Panel
    {
        private BuyerProperty[] properties;
        private readonly Action<BuyerProperty> open;
        private float scale=1,ox=0,oy=0;
        private Point? dragStart;
        private bool moved;
        public BuyerMapCanvas(BuyerProperty[] list,Action<BuyerProperty> action){properties=list;open=action;Dock=DockStyle.Fill;BackColor=Color.FromArgb(230,233,219);DoubleBuffered=true;Cursor=Cursors.Hand;Margin=Padding.Empty;AccessibleName="Interactive schematic property location map";
            MouseDown+=(_,e)=>{dragStart=e.Location;moved=false;};
            MouseMove+=(_,e)=>{if(dragStart is Point start&&e.Button==MouseButtons.Left){var dx=e.X-start.X;var dy=e.Y-start.Y;if(Math.Abs(dx)+Math.Abs(dy)>2){ox+=dx;oy+=dy;dragStart=e.Location;moved=true;Invalidate();}}};
            MouseUp+=(_,e)=>{dragStart=null;if(moved)return;var closest=properties.Select(p=>(p,d:Distance(Position(p),e.Location))).OrderBy(x=>x.d).FirstOrDefault();if(closest.p!=null&&closest.d<25)open(closest.p);};
            MouseWheel+=(_,e)=>Zoom(e.Delta>0?1.15f:.87f);}
        public void ChangeProperties(BuyerProperty[] p){properties=p;Invalidate();}
        public void Zoom(float factor){scale=Math.Clamp(scale*factor,.75f,3f);Invalidate();}
        public void Reset(){scale=1;ox=oy=0;Invalidate();}
        private PointF Pos(float x,float y)=>new(Width/2f+(x/100f-.5f)*Width*scale+ox,Height/2f+(y/100f-.5f)*Height*scale+oy);
        private PointF Position(BuyerProperty p)=>Pos(p.X,p.Y);
        private static float Distance(PointF a,Point b)=>MathF.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y));
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(BackColor);
            using var green=new SolidBrush(Color.FromArgb(202,220,191));using var urban=new SolidBrush(Color.FromArgb(215,218,203));
            for(int i=0;i<11;i++)for(int j=0;j<12;j++){var a=Pos(i*10-4,j*9-2);var b=Pos(i*10+4,j*9+5);g.FillRectangle((i+j)%5==0?green:urban,a.X,a.Y,b.X-a.X,b.Y-a.Y);}
            using var white=new Pen(Color.FromArgb(252,251,245),Math.Max(2,5*scale));
            for(int i=0;i<11;i++){g.DrawLine(white,Pos(i*10-2,-15),Pos(i*10+8,115));g.DrawLine(white,Pos(-10,i*10+3),Pos(110,i*10-3));}
            using var water=new Pen(Color.FromArgb(125,183,184),Math.Max(3,7*scale));g.DrawCurve(water,[Pos(-5,16),Pos(22,21),Pos(42,37),Pos(56,51),Pos(74,75),Pos(90,105)]);
            using var road=new Pen(Color.FromArgb(202,153,86),Math.Max(3,4*scale));g.DrawLines(road,[Pos(3,49),Pos(17,31),Pos(45,14),Pos(76,16),Pos(98,49),Pos(84,82),Pos(47,95),Pos(12,81),Pos(3,49)]);
            using var font=new Font("Segoe UI",Math.Clamp(9*scale,8,13),FontStyle.Bold);using var dark=new SolidBrush(Color.FromArgb(59,80,66));
            foreach(var item in new[]{("GULBERG",51f,12f),("JOHAR TOWN",19f,43f),("DHA",80f,9f),("BAHRIA",7f,74f),("LAKE CITY",45f,96f),("CANAL",48f,40f)}){var pt=Pos(item.Item2,item.Item3);g.DrawString(item.Item1,font,dark,pt);}
            using var pin=new SolidBrush(Color.FromArgb(9,105,78));using var gold=new Pen(Color.FromArgb(9,105,78),1.5f);using var text=new SolidBrush(Color.White);using var pinFont=new Font("Segoe UI",9,FontStyle.Bold);using var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
            foreach(var p in properties){PointF pt=Position(p);float r=12;var rect=new RectangleF(pt.X-r,pt.Y-r,2*r,2*r);g.FillEllipse(pin,rect);g.DrawEllipse(gold,rect);g.DrawString(p.Id.ToString(),pinFont,text,rect,sf);}
            using var badge=new SolidBrush(Color.FromArgb(240,246,244,238));g.FillRectangle(badge,8,8,145,28);using var badgeFont=new Font("Segoe UI",10,FontStyle.Bold);g.DrawString("SCHEMATIC MAP",badgeFont,dark,14,13);
        }
    }
    private void OpenBuyerDetail(BuyerProperty p)
    {
        selectedBuyerProperty=p;
        using var dialog=new Form{ Text=p.Title+" | Property details",StartPosition=FormStartPosition.CenterParent,
            WindowState=FormWindowState.Maximized,Size=new Size(1450,860),MinimumSize=new Size(850,600),BackColor=CatalogSurface,ForeColor=SearchInk,Font=Font};
        var root=LuxuryTheme.Rows(92,48,0,30);root.Padding=new Padding(17,13,17,5);dialog.Controls.Add(root);
        var header=LuxuryTheme.Columns(2);header.ColumnStyles[0].Width=73;header.ColumnStyles[1].Width=27;
        var title=LuxuryTheme.Rows(49,32);title.Controls.Add(BuyerLabel(p.Title,21,SearchInk,false,true),0,0);
        title.Controls.Add(BuyerLabel(p.Location+"    |    "+p.Type+"    |    "+p.Area+"    |    "+p.Availability,11,SearchMuted),0,1);header.Controls.Add(title,0,0);
        var price=BuyerLabel(p.Price,22,Color.FromArgb(9,105,78),false,true);price.TextAlign=ContentAlignment.MiddleRight;header.Controls.Add(price,1,0);root.Controls.Add(header,0,0);
        var nav=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true,Margin=Padding.Empty};root.Controls.Add(nav,0,1);
        var content=LuxuryTheme.Panel(CatalogSurface);root.Controls.Add(content,0,2);
        var bottom=BuyerLabel(!p.IsSample?"SELLER-SUBMITTED LISTING | Verify ownership and terms independently":"FICTIONAL LISTING  |  REFERENCE PHOTOGRAPHS  |  NO REAL TRANSACTION",9,SearchMuted);root.Controls.Add(bottom,0,3);
        var buttons=new Dictionary<string,Button>();
        void View(string stage){
            BuyerClear(content);foreach(var item in buttons){item.Value.BackColor=item.Key==stage?LuxuryTheme.Emerald:Color.White;item.Value.ForeColor=item.Key==stage?Color.White:SearchInk;}
            switch(stage){
                case "Overview":BuildBuyerOverview(content,p,View,dialog);break;
                case "Installments":BuildBuyerPayment(content,p);break;
                case "Documents":BuildBuyerDocuments(content,p,View);break;
                case "Map & location":BuildBuyerDetailMap(content,p);break;
                case "Developments":BuildBuyerDevelopmentDetails(content,p);break;
                case "Dealer chat":BuildConversation(content,p,false);break;
                case "Property assistant":BuildConversation(content,p,true);break;
            }
        }
        foreach(var name in new[]{"Overview","Installments","Documents","Map & location","Developments","Dealer chat","Property assistant"}){var stage=name;var b=BuyerButton(name,()=>View(stage));buttons[name]=b;nav.Controls.Add(b);}
        nav.Controls.Add(BuyerButton("Back",()=>dialog.Close()));nav.Controls.SetChildIndex(nav.Controls[nav.Controls.Count-1],0);
        View("Overview");dialog.ShowDialog(this);UpdateBuyerCounts();refreshBuyer?.Invoke();
    }

    private void BuildBuyerOverview(Panel host,BuyerProperty p,Action<string> view,Form owner)
    {
        var split=LuxuryTheme.Columns(2);split.ColumnStyles[0].Width=58;split.ColumnStyles[1].Width=42;host.Controls.Add(split);
        var visual=LuxuryTheme.Rows(0,38,82);visual.Margin=new Padding(0,0,12,0);visual.BackColor=Color.White;
        visual.Controls.Add(BuildPropertyPhotoGallery(p),0,0);
        visual.Controls.Add(BuyerLabel(!p.IsSample?($"{p.Photos.Length} seller-supplied photos"):"Six illustrative reference images  |  Not verified listing photographs",10,SearchMuted),0,1);
        var facts=LuxuryTheme.Columns(3);foreach(var (value,i) in new[]{(p.Area,0),(p.Beds>0?$"{p.Beds} bedrooms":"Land / commercial",1),(p.Feature,2)}){var box=LuxuryTheme.Rows(22,0);box.Padding=new Padding(10);box.BackColor=Color.FromArgb(229,239,232);box.Margin=new Padding(0,0,5,0);box.Controls.Add(BuyerLabel(new[]{"AREA","LAYOUT","HIGHLIGHT"}[i],9,Color.FromArgb(9,105,78),true),0,0);box.Controls.Add(BuyerLabel(value,12,SearchInk,true),0,1);facts.Controls.Add(box,i,0);}
        visual.Controls.Add(facts,0,2);split.Controls.Add(visual,0,0);
        var right=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.White};split.Controls.Add(right,1,0);
        var info=LuxuryTheme.Rows(30,74,62,65,50,33,89,50,65,29,56);info.Dock=DockStyle.Top;info.Height=625;info.Padding=new Padding(15,12,12,8);right.Controls.Add(info);
        info.Controls.Add(BuyerLabel("LISTING #LH-"+p.Id.ToString("0000"),10,Color.FromArgb(9,105,78),true),0,0);
        info.Controls.Add(BuyerLabel($"{p.Title} in {p.Scheme}. {p.Feature}. "+(!p.IsSample?"":"This is a reference listing; confirm actual availability with Housing Hub.")+"",13,SearchInk),0,1);
        info.Controls.Add(BuyerLabel($"Asking price: {p.Price}\nPrice per marla: PKR {p.Lac/p.Marla:0.##} Lac",12,Color.FromArgb(9,105,78),true),0,2);
        info.Controls.Add(BuyerLabel($"Property status: {p.Availability}\nDocuments: request records from the owner",11,SearchMuted),0,3);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true};Button? save=null;Button? compare=null;
        save=BuyerButton(buyerSaved.Contains(p.Id)?"Saved":"Save property",()=>{if(!buyerSaved.Add(p.Id))buyerSaved.Remove(p.Id);save!.Text=buyerSaved.Contains(p.Id)?"Saved":"Save property";UpdateBuyerCounts();});compare=BuyerButton(buyerCompared.Contains(p.Id)?"Added to compare":"Compare",()=>{ToggleCompare(p);compare!.Text=buyerCompared.Contains(p.Id)?"Added to compare":"Compare";});
        actions.Controls.Add(save);actions.Controls.Add(compare);info.Controls.Add(actions,0,4);
        info.Controls.Add(BuyerLabel(!p.IsSample?"LISTING OWNER":"PROPERTY DEALER",10,Color.FromArgb(9,105,78),true),0,5);
        info.Controls.Add(BuyerLabel((p.IsSample?AreaDealerName(p):p.Dealer)+(!p.IsSample?"\nListing owner • Message via Housing Hub":"\nLahore  |  Housing Hub / area inquiry service\nReplies are provided by staff or registered dealers."),13,SearchInk),0,6);
        var contact=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true};
        contact.Controls.Add(BuyerButton("Chat",()=>view("Dealer chat"),true));
        contact.Controls.Add(BuyerButton("WhatsApp",()=>OpenWhatsApp(p)));
        contact.Controls.Add(BuyerButton("Call",()=>CallHousingHub()));contact.Controls.Add(BuyerButton("Area dealer",()=>AskAssignedDealer(p)));info.Controls.Add(contact,0,7);
        info.Controls.Add(BuyerLabel("Area dealer: "+AreaDealerName(p)+" | Shared WhatsApp / call: "+PropertyContact.Phone,11,SearchMuted),0,8);
        info.Controls.Add(BuyerLabel("NEXT STEP",10,Color.FromArgb(9,105,78),true),0,9);
        var confirm=BuyerButton(buyerConfirmed.Contains(p.Id)?"Interest confirmed • View documents":"Confirm interest & review documents",()=>{buyerConfirmed.Add(p.Id);buyerSaved.Add(p.Id);UpdateBuyerCounts();view("Documents");},true);
        confirm.Dock=DockStyle.Fill;info.Controls.Add(confirm,0,10);
    }
    private void BuildBuyerPayment(Panel host,BuyerProperty p)
    {
        var split=LuxuryTheme.Columns(2);split.ColumnStyles[0].Width=43;split.ColumnStyles[1].Width=57;host.Controls.Add(split);
        var left=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,BackColor=Color.White,Padding=new Padding(18,14,12,12),Margin=new Padding(0,0,10,0)};split.Controls.Add(left,0,0);
        void L(string s,float f=11,Color? c=null){var l=BuyerLabel(s,f,c??SearchMuted,true);l.Dock=DockStyle.None;l.Size=new Size(410,f>=18?46:35);left.Controls.Add(l);}
        L("Installment calculator",18,SearchInk);L(p.Price,21,Color.FromArgb(9,105,78));
        NumericUpDown Field(string name,decimal initial,decimal max,decimal increment=1){
            L(name);var input=new NumericUpDown{Width=295,Minimum=0,Maximum=max,DecimalPlaces=2,Increment=increment,Value=initial,BackColor=CatalogSurface,ForeColor=SearchInk,AccessibleName=name};left.Controls.Add(input);return input;
        }
        var down=Field("Down payment (%)",20,100,5);var months=Field("Installments (months)",36,120,6);months.Minimum=1;months.DecimalPlaces=0;
        var charges=Field("Additional charges (PKR)",0,100000000,10000);charges.DecimalPlaces=0;charges.ThousandsSeparator=true;
        L("Change the assumptions to calculate an estimate.",10);
        var result=LuxuryTheme.Rows(40,80,80,80,80,0);result.Padding=new Padding(16,12,16,8);result.BackColor=Color.White;split.Controls.Add(result,1,0);
        result.Controls.Add(BuyerLabel("Your estimated payment schedule",17,SearchInk,false,true),0,0);
        var labels=new Label[4];foreach(var (caption,i) in new[]{("Total cost",0),("Down payment",1),("Remaining balance",2),("Monthly installment",3)}){
            var row=LuxuryTheme.Rows(24,48);row.BackColor=Color.FromArgb(229,239,232);row.Margin=new Padding(0,0,0,6);row.Padding=new Padding(12,5,5,0);row.Controls.Add(BuyerLabel(caption,10,SearchMuted,true),0,0);
            labels[i]=BuyerLabel("",21,Color.FromArgb(9,105,78),false,true);row.Controls.Add(labels[i],0,1);result.Controls.Add(row,0,i+1);
        }
        var note=BuyerLabel("",11,SearchMuted);note.Padding=new Padding(2,9,0,0);result.Controls.Add(note,0,5);
        void Calc(){decimal baseAmount=p.Lac*100000;decimal downAmount=decimal.Round(baseAmount*down.Value/100,2);var estimate=Estimate.Calculate(baseAmount,charges.Value,downAmount,(int)months.Value);
            labels[0].Text=$"PKR {estimate.Total:N0}";labels[1].Text=$"PKR {estimate.DownPayment:N0}";labels[2].Text=$"PKR {estimate.Balance:N0}";labels[3].Text=$"PKR {estimate.RegularInstallment:N2}";
            note.Text=$"Final installment: PKR {estimate.FinalInstallment:N2}.\nIllustrative estimate only. The developer or dealer must confirm the actual plan, taxes and fees.";}
        down.ValueChanged+=(_,_)=>Calc();months.ValueChanged+=(_,_)=>Calc();charges.ValueChanged+=(_,_)=>Calc();Calc();
        left.Controls.Add(BuyerButton("Ask about this plan",()=>{
            try{var message=$"Please confirm a {months.Value:0}-month plan with {down.Value:0.##}% down payment.";
                if(p.IsSample)SendAreaInquiry(p,message);else{var market=LocalMarketplace.Load();market.Send(p.Id,user,message);market.Save();}
                MessageBox.Show(this,"Your inquiry was submitted. Look for a response in Messages.","Installment plan");
            }catch(Exception ex)when(ex is ArgumentException or IOException or UnauthorizedAccessException){MessageBox.Show(this,ex.Message,"Installment plan");}
        },true));
    }
    private void BuildBuyerDocuments(Panel host,BuyerProperty p,Action<string> view)
    {
        var layout=LuxuryTheme.Rows(45,62,0,48);host.Controls.Add(layout);
        layout.Controls.Add(BuyerLabel("Property document center",19,SearchInk,false,true),0,0);
        if(!p.IsSample){
            layout.Controls.Add(BuyerLabel("Submitted document review statuses. Independent legal verification is required.",12,SearchMuted),0,1);
            var market=LocalMarketplace.Load();var table=new DataTable();
            table.Columns.Add("Document");table.Columns.Add("File name");table.Columns.Add("Review status");
            foreach(var d in market.Documents.Where(d=>d.PropertyId==p.Id))table.Rows.Add(d.Type,d.FileName,d.Status);
            var actualGrid=Grid();Bind(actualGrid,table);layout.Controls.Add(actualGrid,0,2);
            var request=BuyerButton("Request documents from owner",()=>{var m=LocalMarketplace.Load();m.Send(p.Id,user,"Please provide ownership records, approvals and the site plan.");m.Save();view("Dealer chat");},true);layout.Controls.Add(request,0,3);return;
        }
        layout.Controls.Add(BuyerLabel(buyerConfirmed.Contains(p.Id)?"Interest confirmed. The following checklist shows documents to request and inspect. It is not proof of ownership or legal approval.":"First confirm your interest in this property to add it to your shortlist and unlock the due-diligence checklist. This does not purchase or reserve anything.",12,SearchMuted),0,1);
        if(!buyerConfirmed.Contains(p.Id)){
            var confirm=BuyerButton("Confirm interest",()=>{buyerConfirmed.Add(p.Id);buyerSaved.Add(p.Id);UpdateBuyerCounts();view("Documents");},true);confirm.Dock=DockStyle.Top;layout.Controls.Add(confirm,0,2);return;
        }
        var requested=buyerDocsRequested.Contains(p.Id);
        var documents=new[]{("Ownership / title record","Request original and independent verification","Not verified"),
            ("Sale agreement / allotment letter","Check seller's name, plot details and terms",requested?"Requested":"Not supplied"),
            ("Housing scheme approval / NOC","Check approval with relevant authority","Not verified"),
            ("Transfer / possession letter","Check plot number and possession details",requested?"Requested":"Not supplied"),
            ("Payment and dues clearance","Check outstanding development charges","Not verified"),
            ("Survey / approved site plan","Cross-check size, boundaries and access","Not verified")};
        var grid=Grid();grid.RowTemplate.Height=47;grid.BackgroundColor=Color.White;grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(229,239,232);grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.FromArgb(9,105,78);grid.DefaultCellStyle.BackColor=Color.White;grid.DefaultCellStyle.ForeColor=SearchInk;grid.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(229,239,232);
        var data=new DataTable();data.Columns.Add("Document");data.Columns.Add("What to check");data.Columns.Add("Status");foreach(var d in documents)data.Rows.Add(d.Item1,d.Item2,d.Item3);Bind(grid,data);layout.Controls.Add(grid,0,2);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill};buttons.Controls.Add(BuyerButton("View checklist item",()=>{if(grid.CurrentRow?.DataBoundItem is DataRowView selected)MessageBox.Show(this,"SAMPLE CHECKLIST ONLY\n\n"+selected.Row[0]+"\n\n"+selected.Row[1]+"\nStatus: "+selected.Row[2]+"\n\nNo authentic document was supplied.","Document information");},true));
        buttons.Controls.Add(BuyerButton("Request documents from dealer",()=>{try{SendAreaInquiry(p,"Please provide the property title, NOC, payment clearance and site plan.");buyerDocsRequested.Add(p.Id);UpdateBuyerCounts();view("Dealer chat");}catch(Exception ex)when(ex is ArgumentException or IOException or UnauthorizedAccessException){MessageBox.Show(this,ex.Message,"Documents");}}));
        layout.Controls.Add(buttons,0,3);
    }
    private void BuildBuyerDetailMap(Panel host,BuyerProperty p)
    {
        var layout=LuxuryTheme.Rows(45,0,50,35);host.Controls.Add(layout);layout.Controls.Add(BuyerLabel(p.Location+"  |  Neighborhood map",17,SearchInk,false,true),0,0);
        var map=new GoogleBuyerMapPanel([p],_=>OpenGoogleUrl(GooglePinUrl(p)));layout.Controls.Add(map,0,1);map.FocusProperty(p);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill};actions.Controls.Add(BuyerButton("Zoom +",()=>map.Zoom(1.25f)));actions.Controls.Add(BuyerButton("Zoom -",()=>map.Zoom(.8f)));actions.Controls.Add(BuyerButton("Reset",()=>map.Reset()));actions.Controls.Add(BuyerButton("Open Google Maps neighborhood",()=>OpenRealMap(p),true));layout.Controls.Add(actions,0,2);
        layout.Controls.Add(BuyerLabel("The map identifies the named neighborhood, not an authenticated plot boundary.",10,SearchMuted),0,3);
    }
    private void BuildBuyerDevelopments(Panel host)
    {
        var layout=LuxuryTheme.Rows(45,41,0);host.Controls.Add(layout);
        layout.Controls.Add(BuyerLabel("Development activity around a property",19,SearchInk,false,true),0,0);
        var selector=new ComboBox {Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Color.White,ForeColor=SearchInk,AccessibleName="Select a listing to inspect development"};selector.Items.AddRange(BuyerInventory.Select(p=>$"#{p.Id}  {p.Title} — {p.Scheme}").Cast<object>().ToArray());
        selector.SelectedIndex=Array.IndexOf(BuyerInventory,selectedBuyerProperty??BuyerInventory[0]);if(selector.SelectedIndex<0)selector.SelectedIndex=0;layout.Controls.Add(selector,0,1);
        var body=LuxuryTheme.Panel(CatalogSurface);layout.Controls.Add(body,0,2);
        void Render(){BuyerClear(body);selectedBuyerProperty=BuyerInventory[selector.SelectedIndex];BuildBuyerDevelopmentDetails(body,selectedBuyerProperty);}
        selector.SelectedIndexChanged+=(_,_)=>Render();Render();
    }
    private void BuildBuyerDevelopmentDetails(Panel host,BuyerProperty p)
    {
        var layout=LuxuryTheme.Rows(48,44,0,48);host.Controls.Add(layout);
        layout.Controls.Add(LightText(p.Scheme+" / Nearby developments",17,true),0,0);
        layout.Controls.Add(LightText("No verified development updates are available for "+p.Block+".",11,false,false,SearchMuted),0,1);
        layout.Controls.Add(LightText("Explore the area on Google Maps or send Housing Hub an inquiry for current development information.",13,false,false,SearchMuted),0,2);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill};layout.Controls.Add(actions,0,3);
        actions.Controls.Add(LightButton("Open neighborhood map",()=>OpenRealMap(p),true));actions.Controls.Add(LightButton("Ask area dealer",()=>AskAssignedDealer(p)));
    }
    private List<BuyerMessage> GetBuyerLog(BuyerProperty p,bool bot)
    {
        var source=bot?assistantMessages:buyerMessages;
        if(!source.TryGetValue(p.Id,out var log)){
            log=new();source[p.Id]=log;
            if(bot)log.Add(new("Property assistant",$"Ask me about {p.Title}, its price, area, payment estimate, documents or location. I use the listing details shown in the catalogue."));
        }
        return log;
    }
    private void BuildBuyerMessages(Panel host,bool bot)
    {
        var split=LuxuryTheme.Columns(2);split.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,300);split.ColumnStyles[1]=new ColumnStyle(SizeType.Percent,100);host.Controls.Add(split);
        var side=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,WrapContents=false,FlowDirection=FlowDirection.TopDown,Padding=new Padding(9),BackColor=Color.White,Margin=new Padding(0,0,10,0)};split.Controls.Add(side,0,0);
        var label=BuyerLabel(bot?"Ask about a property":"Property conversations",14,SearchInk,true);label.Dock=DockStyle.None;label.Size=new Size(275,36);side.Controls.Add(label);
        var main=LuxuryTheme.Panel(CatalogSurface);split.Controls.Add(main,1,0);
        void Show(BuyerProperty p){selectedBuyerProperty=p;BuyerClear(main);BuildConversation(main,p,bot);}
        var requests=bot?Array.Empty<DealerRequest>():DealerDirectory.Load().Requests.Where(r=>r.BuyerId==user.Id).ToArray();
        var ownerRequests=bot?Array.Empty<SharedInquiry>():LocalMarketplace.Load().Inquiries.Where(r=>r.BuyerId==user.Id).ToArray();
        var activeIds=requests.Select(r=>r.PropertyId).Concat(ownerRequests.Select(r=>r.PropertyId)).ToHashSet();
        foreach(var p in BuyerInventory.OrderByDescending(p=>bot?assistantMessages.ContainsKey(p.Id):activeIds.Contains(p.Id)).ThenBy(p=>p.Id)){
            int pending=requests.Count(r=>r.PropertyId==p.Id&&r.Reply.Length==0)+ownerRequests.Count(r=>r.PropertyId==p.Id&&r.Reply.Length==0);int replied=requests.Count(r=>r.PropertyId==p.Id&&r.Reply.Length>0)+ownerRequests.Count(r=>r.PropertyId==p.Id&&r.Reply.Length>0);var suffix=bot?"":pending>0?$" | {pending} awaiting":replied>0?$" | {replied} replied":"";var b=BuyerButton($"#{p.Id}  {p.Title}"+suffix,()=>Show(p));b.AutoSize=false;b.Width=275;b.Height=44;side.Controls.Add(b);
        }
        Show(selectedBuyerProperty??BuyerInventory.FirstOrDefault(p=>activeIds.Contains(p.Id))??BuyerInventory[0]);
    }
    private string BuyerResponse(BuyerProperty p,string message)
    {
        var q=message.ToLowerInvariant();
        if(!p.IsSample){if(q.Contains("price")||q.Contains("budget"))return $"The asking price entered by the seller is {p.Price}.";if(q.Contains("location")||q.Contains("map"))return $"The seller entered {p.Location}, Lahore.";if(q.Contains("area")||q.Contains("size")||q.Contains("bed"))return $"The listing specifies {p.Area} and {p.Beds} bedrooms.";if(q.Contains("install"))return "Use the installment calculator for an estimate; confirm the actual payment terms with the owner.";return "I can explain the listing price, area, location and the installment calculator. Send the owner a message for viewing, availability and documents.";}
        if(q.Contains("price")||q.Contains("budget")||q.Contains("offer")||q.Contains("nego"))return $"{p.Title} has a fictional asking price of {p.Price}, or PKR {p.Lac/p.Marla:0.##} Lac per marla. A real dealer must confirm negotiations.";
        if(q.Contains("install")||q.Contains("payment")||q.Contains("down"))return $"For illustration, 20% down is PKR {p.Lac*.2m:0.##} Lac. With 36 monthly installments and no additional charges, the remaining balance is about PKR {p.Lac*.8m/36:0.##} Lac per month. Confirm real terms separately.";
        if(q.Contains("document")||q.Contains("noc")||q.Contains("title")||q.Contains("verify"))return "Request ownership records, relevant approvals/NOC, transfer papers, dues clearance and the survey plan. No supplied document has been independently verified.";
        if(q.Contains("map")||q.Contains("locat")||q.Contains("where")||q.Contains("develop"))return $"The example neighborhood is {p.Location}, Lahore. Use Map & location for the real neighborhood search. Map markers are approximate neighborhoods, not verified plot boundaries.";
        if(q.Contains("size")||q.Contains("area")||q.Contains("bed"))return $"This example is a {p.Type.ToLowerInvariant()} of {p.Area}"+(p.Beds>0?$" with {p.Beds} bedrooms":"")+$". Feature: {p.Feature}.";
        if(q.Contains("visit")||q.Contains("view")||q.Contains("call")||q.Contains("whatsapp"))return "For a viewing, open Dealer chat and request available timings. Your inquiry will go to the area dealer or Housing Hub support.";
        if(q.Contains("available")||q.Contains("status"))return $"The fictional listing status is {p.Availability}. Actual availability must be confirmed with the seller.";
        return "I can help with the listing price, area, location, payment estimate and document checklist.";
    }
    private void BuildConversation(Panel host,BuyerProperty p,bool bot)
    {
        bool ownerChat=!bot&&!p.IsSample;
        var log=bot?GetBuyerLog(p,true):new List<BuyerMessage>();
        var layout=LuxuryTheme.Rows(44,38,0,42,55);layout.Padding=new Padding(15,10,15,9);layout.BackColor=Color.White;host.Controls.Add(layout);
        layout.Controls.Add(BuyerLabel(bot?"Property assistant":ownerChat?p.Dealer+" / property owner":AreaDealerName(p)+" / property inquiry",18,SearchInk,false,true),0,0);
        layout.Controls.Add(BuyerLabel(p.Title+"  |  "+p.Price+"  |  "+(bot?"Rule-based listing assistant":"Replies from registered users or Housing Hub support"),10,Color.FromArgb(9,105,78)),0,1);
        var transcript=new RichTextBox{Dock=DockStyle.Fill,BackColor=CatalogSurface,ForeColor=SearchInk,BorderStyle=BorderStyle.None,ReadOnly=true,Font=new Font("Segoe UI",11),Margin=new Padding(0,0,0,8),DetectUrls=false};layout.Controls.Add(transcript,0,2);
        void Reload(){
            if(bot)return;log.Clear();
            log.Add(new("Housing Hub",ownerChat?"Send an inquiry to the listing owner. Replies appear here once received.":"Send an inquiry to the registered area dealer or Housing Hub support. Replies appear here once received."));
            if(p.IsSample)log.Add(new("Housing Hub","This reference listing is not confirmed for sale. Ask for current availability."));
            if(ownerChat)foreach(var inquiry in LocalMarketplace.Load().Inquiries.Where(x=>x.PropertyId==p.Id&&x.BuyerId==user.Id)){log.Add(new("You",inquiry.Message));log.Add(new(inquiry.Reply.Length==0?"Status":"Seller",inquiry.Reply.Length==0?"Awaiting reply":inquiry.Reply));}
            foreach(var inquiry in DealerDirectory.Load().Requests.Where(x=>x.PropertyId==p.Id&&x.BuyerId==user.Id)){log.Add(new("You",inquiry.Message));log.Add(new(inquiry.Reply.Length==0?"Status":inquiry.DealerId==0?"Housing Hub support":"Area dealer",inquiry.Reply.Length==0?"Awaiting reply":inquiry.Reply));}
        }
        void Render(){Reload();transcript.Clear();foreach(var msg in log){transcript.SelectionColor=msg.From=="You"?Color.FromArgb(9,105,78):Color.FromArgb(23,113,84);transcript.AppendText(msg.From+"\n");transcript.SelectionColor=SearchInk;transcript.AppendText(msg.Text+"\n\n");}transcript.SelectionStart=transcript.TextLength;transcript.ScrollToCaret();}
        void Send(string text){if(string.IsNullOrWhiteSpace(text))return;try{
            if(bot){log.Add(new("You",text.Trim()));log.Add(new("Property assistant",BuyerResponse(p,text)));}
            else if(ownerChat){var shared=LocalMarketplace.Load();shared.Send(p.Id,user,text.Trim());shared.Save();}
            else SendAreaInquiry(p,text.Trim());
            Render();UpdateBuyerCounts();
        }catch(Exception ex)when(ex is IOException or ArgumentException or UnauthorizedAccessException){MessageBox.Show(ex.Message,"Message");}}
        var promptRow=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true};
        foreach(var question in new[]{"Price?","Installments?","Documents?","Location?","Schedule visit?"})promptRow.Controls.Add(BuyerButton(question,()=>Send(question)));if(!bot)promptRow.Controls.Add(BuyerButton("Refresh replies",Render));layout.Controls.Add(promptRow,0,3);
        var compose=LuxuryTheme.Columns(2);compose.ColumnStyles[0].Width=85;compose.ColumnStyles[1].Width=15;var input=new TextBox{Dock=DockStyle.Fill,PlaceholderText="Type your message...",AccessibleName="Compose message",BackColor=CatalogSurface,ForeColor=SearchInk,Font=new Font("Segoe UI",12),Multiline=true,MaxLength=1000,Margin=new Padding(0,0,8,0)};
        compose.Controls.Add(input,0,0);var send=BuyerButton("Send",()=>{Send(input.Text);input.Clear();},true);send.Dock=DockStyle.Fill;compose.Controls.Add(send,1,0);layout.Controls.Add(compose,0,4);input.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter&&!e.Shift){e.SuppressKeyPress=true;Send(input.Text);input.Clear();}};Render();
    }
    private void BuildBuyerInsights(Panel host)
    {
        var layout=LuxuryTheme.Rows(47,86,0,35);host.Controls.Add(layout);
        layout.Controls.Add(BuyerLabel("Market intelligence / sample catalogue",19,SearchInk,false,true),0,0);
        var metrics=LuxuryTheme.Columns(4);layout.Controls.Add(metrics,0,1);
        var values=new[]{("MEDIAN ASKING PRICE",$"PKR {(BuyerInventory.OrderBy(p=>p.Lac).ElementAt(11).Lac+BuyerInventory.OrderBy(p=>p.Lac).ElementAt(12).Lac)/2:0.##} Lac"),
            ("LOWEST ASKING PRICE",$"PKR {BuyerInventory.Min(p=>p.Lac):0.##} Lac"),("SCHEMES",BuyerInventory.Select(p=>p.Scheme).Distinct().Count().ToString()),("INSTALLMENT LISTINGS",BuyerInventory.Count(p=>p.Availability=="Installments available").ToString())};
        for(int i=0;i<values.Length;i++){var item=values[i];var c=LuxuryTheme.Rows(24,0);c.BackColor=Color.White;c.Padding=new Padding(12,5,8,5);c.Margin=new Padding(0,0,8,10);c.Controls.Add(BuyerLabel(item.Item1,10,SearchMuted,true),0,0);c.Controls.Add(BuyerLabel(item.Item2,18,Color.FromArgb(9,105,78),false,true),0,1);metrics.Controls.Add(c,i,0);}
        var split=LuxuryTheme.Columns(2);split.ColumnStyles[0].Width=40;split.ColumnStyles[1].Width=60;layout.Controls.Add(split,0,2);
        var chart=LuxuryTheme.Rows(40,0);chart.Padding=new Padding(14,8,10,6);chart.BackColor=Color.White;chart.Margin=new Padding(0,0,10,0);chart.Controls.Add(BuyerLabel("Catalogue breakdown",15,SearchInk,true),0,0);var bars=LuxuryTheme.Panel(Color.White);chart.Controls.Add(bars,0,1);split.Controls.Add(chart,0,0);
        bars.Paint+=(_,e)=>{
            var types=new[]{"House","Plot","Apartment","Commercial"};int max=types.Max(t=>BuyerInventory.Count(p=>p.Type==t));int h=Math.Max(44,bars.Height/4);
            using var f=new Font("Segoe UI",12);using var muted=new SolidBrush(SearchInk);using var gold=new SolidBrush(Color.FromArgb(9,105,78));using var green=new SolidBrush(LuxuryTheme.Emerald);using var track=new SolidBrush(Color.FromArgb(229,239,232));
            for(int i=0;i<4;i++){int count=BuyerInventory.Count(p=>p.Type==types[i]);e.Graphics.DrawString(types[i],f,muted,0,i*h);e.Graphics.DrawString(count.ToString(),f,gold,Math.Max(0,bars.Width-30),i*h);e.Graphics.FillRectangle(track,0,i*h+29,Math.Max(0,bars.Width-4),15);e.Graphics.FillRectangle(green,0,i*h+29,Math.Max(0,(bars.Width-4)*count/max),15);}
        };
        var info=LuxuryTheme.Rows(40,0);info.BackColor=Color.White;info.Padding=new Padding(12,8,12,8);info.Controls.Add(BuyerLabel("Asking price by housing scheme",15,SearchInk,true),0,0);split.Controls.Add(info,1,0);
        var data=new DataTable();data.Columns.Add("Housing scheme");data.Columns.Add("Listings");data.Columns.Add("Min (Lac)");data.Columns.Add("Max (Lac)");data.Columns.Add("Average / Marla (Lac)");
        foreach(var group in BuyerInventory.GroupBy(p=>p.Scheme).OrderBy(g=>g.Key))data.Rows.Add(group.Key,group.Count(),group.Min(p=>p.Lac).ToString("0.##"),group.Max(p=>p.Lac).ToString("0.##"),group.Average(p=>p.Lac/p.Marla).ToString("0.##"));
        var grid=Grid();grid.BackgroundColor=Color.White;grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(229,239,232);grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.FromArgb(9,105,78);grid.DefaultCellStyle.BackColor=Color.White;grid.DefaultCellStyle.ForeColor=SearchInk;grid.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(229,239,232);grid.RowTemplate.Height=34;Bind(grid,data);info.Controls.Add(grid,0,1);
        layout.Controls.Add(BuyerLabel("Computed from the 24 fictional properties, not market valuations or forecasts.",10,SearchMuted),0,3);
    }
}


