using System.Data;
using System.Globalization;
using System.Text.Json;

namespace HousingHub;

internal sealed partial class MainForm
{
    private sealed class SellerListing
    {
        public int Id {get;set;}
        public int SharedId {get;set;}
        public string Title {get;set;}="";
        public string Type {get;set;}="House";
        public string Scheme {get;set;}="";
        public string Block {get;set;}="";
        public decimal Marla {get;set;}
        public int Beds {get;set;}
        public decimal Lac {get;set;}
        public string Status {get;set;}="Pending review";
        public string Asset {get;set;}="villa";
        public string Description {get;set;}="";
        public string[] Photos {get;set;}=[];
        public int Views {get;set;}
        public string Price=>Lac>=100?$"PKR {Lac/100:0.##} Crore":$"PKR {Lac:0.##} Lakh";
        public string Area=>Marla==20?"1 Kanal":Marla==40?"2 Kanal":$"{Marla:0.##} Marla";
    }
    private sealed class SellerLead
    {
        public int Id {get;set;}
        public int ListingId {get;set;}
        public int SharedInquiryId {get;set;}
        public string Buyer {get;set;}="";
        public string Message {get;set;}="";
        public string Status {get;set;}="New";
        public string Reply {get;set;}="";
    }
    private sealed class SellerDocument
    {
        public int ListingId {get;set;}
        public string Type {get;set;}="";
        public string FileName {get;set;}="";
        public int SharedDocumentId {get;set;}
        public string Status {get;set;}="Pending review";
    }
    private sealed class SellerState
    {
        public List<SellerListing> Listings {get;set;}=[];
        public List<SellerLead> Leads {get;set;}=[];
        public List<SellerDocument> Documents {get;set;}=[];
    }
    private SellerState seller=new();
    private Panel? sellerContent;
    private Action? refreshSeller;
    private string sellerTab="Overview";
    private string SellerPath=>LocalAccountStore.ProfilePath(user,"seller-preview-state.json");
    private static readonly string[] SellerStatuses=["Active","Pending review","Reserved","Sold","Archived"];
    private static readonly string[] SellerTypes=["House","Plot","Apartment","Commercial"];
    private static readonly Color SellerGreen=Color.FromArgb(9,105,78);

    private void LoadSeller()
    {
        if(File.Exists(SellerPath))try{var data=JsonSerializer.Deserialize<SellerState>(File.ReadAllText(SellerPath));if(data!=null){seller=data;return;}}catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){}
        if(AppMode.Live)return;
        string[] states=["Active","Active","Active","Pending review","Active","Reserved","Sold","Active","Archived","Active"];
        int[] views=[842,636,472,120,315,290,560,415,95,328];
        for(int i=0;i<states.Length;i++){
            var p=BuyerInventory[i]; seller.Listings.Add(new SellerListing{Id=p.Id,Title=p.Title,Type=p.Type,Scheme=p.Scheme,Block=p.Block,Marla=p.Marla,Beds=p.Beds,Lac=p.Lac,Asset=p.Asset,Description=p.Feature,Status=states[i],Views=views[i]});
        }
        string[] names=["A. Raza","M. Khan","S. Ahmed","H. Ali","N. Malik","F. Shah","Z. Aslam","R. Ahmad"];
        string[] messages=["Can we schedule a property visit this weekend?","Is the asking price negotiable?","Please share the installment options.","Is the property still available?","Can I review the ownership documents?","What are the nearby facilities?","Please confirm the property dimensions.","Can you share more photos?"];
        for(int i=0;i<names.Length;i++)seller.Leads.Add(new SellerLead{Id=i+1,ListingId=seller.Listings[i].Id,Buyer=names[i],Message=messages[i],Status=i<5?"New":"Replied",Reply=i<5?"":"Thank you for your inquiry. I will share further details."});
        seller.Documents.Add(new SellerDocument{ListingId=1,Type="Ownership document",FileName="Sample title document"});
        seller.Documents.Add(new SellerDocument{ListingId=2,Type="Site plan",FileName="Sample site plan"});
        seller.Documents.Add(new SellerDocument{ListingId=3,Type="Identity document",FileName="Sample ID document"});
    }
    private void SaveSeller(){try{File.WriteAllText(SellerPath,JsonSerializer.Serialize(seller));}catch(Exception e) when(e is IOException or UnauthorizedAccessException){status.Text="Seller preview changes could not be saved.";}}
    private void ChangeSellerTab(string tab){sellerTab=tab;refreshSeller?.Invoke();}
    private string SellerTitle(int id)=>seller.Listings.FirstOrDefault(p=>p.Id==id)?.Title??"Removed listing";
    private int SellerLeadCount(int id)=>seller.Leads.Count(l=>l.ListingId==id);

    private Panel SellerWorkspace()
    {
        LoadSeller();SyncSellerMarketplace();if(!AppMode.Live)FormClosed+=(_,_)=>SaveSeller();
        var(page,_,oldGrid)=Page("Seller dashboard",false);var old=oldGrid.Parent!;page.Controls.Remove(old);old.Dispose();
        page.BackColor=CatalogSurface;page.Padding=new Padding(16,8,16,8);
        var root=LuxuryTheme.Rows(94,50,0);root.BackColor=CatalogSurface;page.Controls.Add(root);
        var top=LuxuryTheme.Columns(2);top.ColumnStyles[0].Width=75;top.ColumnStyles[1].Width=25;
        var headline=LuxuryTheme.Rows(48,30);headline.Padding=new Padding(5,4,0,0);
        var title=LightText("Seller dashboard",21,true);title.TextAlign=ContentAlignment.MiddleLeft;headline.Controls.Add(title,0,0);
        var sub=LightText("Manage your properties, track interest and respond to buyers.",11,false,false,SearchMuted);headline.Controls.Add(sub,0,1);top.Controls.Add(headline,0,0);
        var headActions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(0,22,2,0),Margin=Padding.Empty};top.Controls.Add(headActions,1,0);
        headActions.Controls.Add(LightButton("+ Add property",()=>EditSellerListing(null),true));root.Controls.Add(top,0,0);
        var nav=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true,BackColor=Color.White,Padding=new Padding(6,5,4,2),Margin=new Padding(0,0,0,5)};
        var buttons=new Dictionary<string,Button>();
        foreach(var name in new[]{"Overview","My listings","Buyer inquiries","Documents","Analytics"}){
            string tab=name;var b=LightButton(tab,()=>ChangeSellerTab(tab));b.FlatAppearance.BorderSize=0;b.Padding=new Padding(12,0,12,0);buttons[tab]=b;nav.Controls.Add(b);
        }
        root.Controls.Add(nav,0,1);sellerContent=LuxuryTheme.Panel(CatalogSurface);root.Controls.Add(sellerContent,0,2);
        refreshSeller=()=>{
            if(sellerContent.IsDisposed)return;sellerContent.SuspendLayout();BuyerClear(sellerContent);
            title.Text=sellerTab=="Overview"?"Seller dashboard":sellerTab;
            sub.Text=sellerTab switch{"My listings"=>"Create, edit and manage your own properties.","Buyer inquiries"=>"Review buyer messages and respond to inquiries.","Documents"=>"Manage document records for your listings.","Analytics"=>"Track your portfolio performance.",_=>"Manage your properties, track interest and respond to buyers."};
            foreach(var pair in buttons){bool active=pair.Key==sellerTab;pair.Value.BackColor=active?SellerGreen:Color.White;pair.Value.ForeColor=active?Color.White:SearchInk;pair.Value.FlatAppearance.MouseOverBackColor=active?Color.FromArgb(5,91,65):Color.FromArgb(229,238,228);}
            switch(sellerTab){case "My listings":BuildSellerListings(sellerContent);break;case "Buyer inquiries":BuildSellerInquiries(sellerContent);break;case "Documents":BuildSellerDocuments(sellerContent);break;case "Analytics":BuildSellerAnalytics(sellerContent);break;default:BuildSellerOverview(sellerContent);break;}
            sellerContent.ResumeLayout(true);
        };
        page.Tag=(Func<Task>)(()=>{refreshSeller();return Task.CompletedTask;});return page;
    }

    private TableLayoutPanel SellerMetrics()
    {
        var metrics=LuxuryTheme.Columns(4);
        var values=new[]{("Active listings",seller.Listings.Count(p=>p.Status=="Active").ToString(),$"{seller.Listings.Count} total properties"),("New inquiries",seller.Leads.Count(l=>l.Status=="New").ToString(),$"{seller.Leads.Count} total inquiries"),("Listing views",seller.Listings.Sum(p=>p.Views).ToString("N0"),"Recorded listing views"),("Sold properties",seller.Listings.Count(p=>p.Status=="Sold").ToString(),$"{seller.Listings.Count(p=>p.Status=="Reserved")} currently reserved")};
        for(int i=0;i<values.Length;i++){
            var v=values[i];var box=LuxuryTheme.Rows(28,40,24);box.Padding=new Padding(14,8,8,4);box.BackColor=Color.White;box.Margin=new Padding(0,0,i==3?0:10,10);WorkspaceStyle.Round(box,8);
            box.Controls.Add(LightText(v.Item1,11,true),0,0);box.Controls.Add(LightText(v.Item2,21,true,false,SellerGreen),0,1);box.Controls.Add(LightText(v.Item3,9,false,false,SearchMuted),0,2);metrics.Controls.Add(box,i,0);
        }return metrics;
    }
    private static Image? SellerPhoto(SellerListing p){foreach(string path in p.Photos){try{if(File.Exists(path)){using var img=Image.FromFile(path);return new Bitmap(img);}}catch(Exception e) when(e is IOException or ArgumentException or UnauthorizedAccessException){}}return AppMode.Live?null:MarketAsset(p.Asset);}
    private TableLayoutPanel SellerChart(string heading,(string Name,int Value)[] values)
    {
        var box=LuxuryTheme.Rows(36,0);box.BackColor=Color.White;box.Padding=new Padding(14,9,14,9);WorkspaceStyle.Round(box,8);box.Controls.Add(LightText(heading,14,true),0,0);
        var chart=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,Margin=Padding.Empty};box.Controls.Add(chart,0,1);
        chart.Paint+=(_,e)=>{if(values.Length==0)return;int line=Math.Max(28,chart.Height/values.Length),max=Math.Max(1,values.Max(x=>x.Value));using var font=new Font("Segoe UI",10);using var brush=new SolidBrush(SearchInk);using var green=new SolidBrush(SellerGreen);using var track=new SolidBrush(Color.FromArgb(232,239,234));
            for(int i=0;i<values.Length;i++){int y=i*line,w=Math.Max(1,chart.Width-10);e.Graphics.DrawString(values[i].Name,font,brush,0,y+1);string text=values[i].Value.ToString("N0");e.Graphics.DrawString(text,font,green,Math.Max(0,chart.Width-e.Graphics.MeasureString(text,font).Width-4),y+1);if(line>23){e.Graphics.FillRectangle(track,0,y+23,w,8);e.Graphics.FillRectangle(green,0,y+23,Math.Max(0,w*values[i].Value/max),8);}}
        };return box;
    }

    private void BuildSellerOverview(Panel host)
    {
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=CatalogSurface,Margin=Padding.Empty};host.Controls.Add(scroll);
        var body=LuxuryTheme.Rows(112,212,40,282);body.Dock=DockStyle.Top;body.Height=646;body.Padding=new Padding(4,3,4,1);scroll.Controls.Add(body);body.Controls.Add(SellerMetrics(),0,0);
        var middle=LuxuryTheme.Columns(2);middle.ColumnStyles[0].Width=53;middle.ColumnStyles[1].Width=47;body.Controls.Add(middle,0,1);
        var performance=SellerChart("Listing views",seller.Listings.OrderByDescending(p=>p.Views).Take(4).Select(p=>(p.Scheme,p.Views)).ToArray());performance.Margin=new Padding(0,0,10,8);middle.Controls.Add(performance,0,0);
        var inbox=LuxuryTheme.Rows(42,0,42);inbox.BackColor=Color.White;inbox.Padding=new Padding(13,8,10,7);inbox.Margin=new Padding(0,0,0,8);middle.Controls.Add(inbox,1,0);inbox.Controls.Add(LightText("Recent buyer inquiries",14,true),0,0);
        var recent=LuxuryTheme.Rows(0,0,0);foreach(RowStyle r in recent.RowStyles)r.Height=100f/3;inbox.Controls.Add(recent,0,1);
        var leads=seller.Leads.OrderBy(l=>l.Status=="New"?0:1).ThenByDescending(l=>l.Id).Take(3).ToArray();
        for(int i=0;i<leads.Length;i++){var lead=leads[i];var r=LuxuryTheme.Columns(2);r.ColumnStyles[0].Width=74;r.ColumnStyles[1].Width=26;r.BackColor=i%2==0?Color.FromArgb(245,248,246):Color.White;r.Padding=new Padding(5,2,5,0);var name=LightText(lead.Buyer+"  |  "+SellerTitle(lead.ListingId),10,true);name.TextAlign=ContentAlignment.MiddleLeft;r.Controls.Add(name,0,0);var l=LightText(lead.Status,10,true,false,SellerGreen);l.TextAlign=ContentAlignment.MiddleRight;r.Controls.Add(l,1,0);recent.Controls.Add(r,0,i);}
        inbox.Controls.Add(LightButton("View buyer inquiries",()=>ChangeSellerTab("Buyer inquiries")),0,2);
        var h=LuxuryTheme.Columns(2);h.ColumnStyles[0].Width=75;h.ColumnStyles[1].Width=25;h.Controls.Add(LightText("Your recent properties",16,true),0,0);var viewAll=LightButton("View all listings",()=>ChangeSellerTab("My listings"));viewAll.Anchor=AnchorStyles.Right;h.Controls.Add(viewAll,1,0);body.Controls.Add(h,0,2);
        var cards=LuxuryTheme.Columns(3);body.Controls.Add(cards,0,3);var items=seller.Listings.OrderByDescending(p=>p.Id).Take(3).ToArray();for(int i=0;i<items.Length;i++){var card=SellerCard(items[i],true);card.Dock=DockStyle.Fill;cards.Controls.Add(card,i,0);}
    }
}
