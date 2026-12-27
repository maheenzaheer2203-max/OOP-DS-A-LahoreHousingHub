using System.Data;
using System.Text.Json;

namespace HousingHub;

internal sealed partial class MainForm
{
    // Independent local dealer demonstration state. Prices are stored in lakh PKR.
    private sealed class DealerClient
    {
        public int Id {get;set;}
        public string Name {get;set;}="";
        public string Role {get;set;}="Buyer";
        public string Scheme {get;set;}="Any scheme";
        public string Type {get;set;}="Any type";
        public decimal Budget {get;set;}
        public decimal Area {get;set;}
        public string Stage {get;set;}="New";
        public string Message {get;set;}="";
        public string Reply {get;set;}="";
    }
    private sealed class DealerListing
    {
        public int PropertyId {get;set;}
        public int OwnerId {get;set;}
        public string Agent {get;set;}="";
        public decimal Price {get;set;}
        public string Status {get;set;}="Active";
    }
    private sealed class DealerDeal
    {
        public int Id {get;set;}
        public int ClientId {get;set;}
        public int PropertyId {get;set;}
        public decimal Offer {get;set;}
        public decimal Rate {get;set;}=1;
        public string Stage {get;set;}="New lead";
        public string Agent {get;set;}="";
        public string Note {get;set;}="";
        public bool Paid {get;set;}
        public decimal Commission=>Offer*Rate/100m;
    }
    private sealed class DealerVisit
    {
        public int Id {get;set;}
        public int ClientId {get;set;}
        public int PropertyId {get;set;}
        public DateTime Date {get;set;}
        public string Time {get;set;}="11:00 AM";
        public string Status {get;set;}="Scheduled";
    }
    private sealed class DealerDocument
    {
        public int PropertyId {get;set;}
        public string Type {get;set;}="";
        public string Name {get;set;}="";
        public string Status {get;set;}="Pending review";
    }
    private sealed class DealerState
    {
        public List<DealerClient> Clients {get;set;}=[];
        public List<DealerListing> Listings {get;set;}=[];
        public List<DealerDeal> Deals {get;set;}=[];
        public List<DealerVisit> Visits {get;set;}=[];
        public List<DealerDocument> Documents {get;set;}=[];
    }
    private DealerState dealer=new();
    private Panel? dealerContent;
    private Action? refreshDealer;
    private string dealerTab="Overview";
    private string[] DealerAgents=>AppMode.Live?[user.Name]:["A. Hassan","S. Malik","U. Khan","H. Raza"];
    private static readonly string[] DealerStages=["New lead","Viewing","Negotiation","Reserved","Completed","Lost"];
    private static readonly string[] DealerClientStages=["New","Interested","Negotiating","Confirmed","Inactive"];
    private string DealerPath=>LocalAccountStore.ProfilePath(user,"dealer-preview-state.json");
    private static string DealerMoney(decimal lakh)=>lakh>=100?$"PKR {lakh/100:0.##} Crore":$"PKR {lakh:0.##} Lakh";
    private BuyerProperty DealerProperty(int id)=>BuyerInventory.FirstOrDefault(p=>p.Id==id)??new BuyerProperty(id,"Unavailable listing","Property","Unknown","",1,0,0,"","Unavailable","","",0,0);
    private string DealerClientName(int id)=>dealer.Clients.FirstOrDefault(c=>c.Id==id)?.Name??"Unknown client";
    private static IEnumerable<Choice> DealerChoices(IEnumerable<string> values)=>values.Select(x=>new Choice(x,x));
    private IEnumerable<Choice> DealerBuyers()=>dealer.Clients.Where(c=>c.Role=="Buyer").Select(c=>new Choice(c.Name,c.Id));
    private IEnumerable<Choice> DealerSellers()=>dealer.Clients.Where(c=>c.Role=="Seller").Select(c=>new Choice(c.Name,c.Id));
    private IEnumerable<Choice> DealerProperties()=>dealer.Listings.Select(l=>new Choice($"LH-{l.PropertyId:0000} | {DealerProperty(l.PropertyId).Title}",l.PropertyId));
    private void LoadDealer(){
        if(File.Exists(DealerPath))try{var data=JsonSerializer.Deserialize<DealerState>(File.ReadAllText(DealerPath));if(data!=null){dealer=data;return;}}catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){}
        if(AppMode.Live)return;
        string[] buyers=["M. Raza","A. Siddiqui","N. Malik","F. Ahmed","S. Farooq","H. Khan","A. Iqbal","Z. Ali","K. Sheikh","R. Hussain","I. Rehman","S. Aslam"];
        decimal[] budgets=[1100,220,400,1200,180,600,160,350,950,300,500,100];
        for(int i=0;i<buyers.Length;i++)dealer.Clients.Add(new DealerClient{Id=i+1,Name=buyers[i],Role="Buyer",Budget=budgets[i],Type=i%4==0?"House":i%4==1?"Plot":i%4==2?"Apartment":"Any type",Scheme=i%3==0?BuyerInventory[i].Scheme:"Any scheme",Area=i%3==0?5:0,Stage=DealerClientStages[i%4],Message=i%3==0?"Please shortlist properties within my budget.":i%3==1?"Can we arrange a viewing?":"Please share the payment and document details."});
        string[] owners=["A. Mir","T. Qureshi","M. Javed","S. Shah","R. Arshad","K. Nadeem","F. Hasan","B. Saleem"];
        for(int i=0;i<owners.Length;i++)dealer.Clients.Add(new DealerClient{Id=101+i,Name=owners[i],Role="Seller",Stage="Confirmed",Message="Please manage inquiries for my portfolio."});
        for(int i=0;i<30;i++){var p=BuyerInventory[i];dealer.Listings.Add(new DealerListing{PropertyId=p.Id,OwnerId=101+i%owners.Length,Agent=DealerAgents[i%4],Price=p.Lac,Status=i==8?"Sold":i==5?"Reserved":i==16?"Pending review":"Active"});}
        string[] stages=["Negotiation","Viewing","New lead","Reserved","Completed","Negotiation","Viewing","Completed","New lead","Lost"];
        for(int i=0;i<stages.Length;i++){var l=dealer.Listings[i];dealer.Deals.Add(new DealerDeal{Id=i+1,ClientId=i+1,PropertyId=l.PropertyId,Offer=decimal.Round(l.Price*.95m,2),Rate=i%2==0?1:1.5m,Stage=stages[i],Agent=l.Agent,Paid=i==4,Note=i==0?"Awaiting seller counteroffer.":"Client requirements recorded."});}
        for(int i=0;i<6;i++)dealer.Visits.Add(new DealerVisit{Id=i+1,ClientId=i+1,PropertyId=dealer.Listings[i].PropertyId,Date=DateTime.Today.AddDays(i%4),Time=i%2==0?"11:00 AM":"3:30 PM",Status=i==5?"Completed":"Scheduled"});
        dealer.Documents.Add(new DealerDocument{PropertyId=1,Type="Ownership document",Name="Sample title record"});dealer.Documents.Add(new DealerDocument{PropertyId=2,Type="Site plan",Name="Sample site plan"});dealer.Documents.Add(new DealerDocument{PropertyId=3,Type="Payment clearance",Name="Sample receipt"});
    }
    private void SaveDealer(){try{File.WriteAllText(DealerPath,JsonSerializer.Serialize(dealer));}catch(Exception e) when(e is IOException or UnauthorizedAccessException){status.Text="Dealer preview changes could not be saved.";}}
    private void ChangeDealerTab(string tab){dealerTab=tab;refreshDealer?.Invoke();}
    private void DealerChanged(string tab){SaveDealer();ChangeDealerTab(tab);}
    private Panel DealerWorkspace(){
        LoadSharedCatalogue();LoadDealer();if(!AppMode.Live)FormClosed+=(_,_)=>SaveDealer();var(page,_,oldGrid)=Page("Property dealer dashboard",false);var old=oldGrid.Parent!;page.Controls.Remove(old);old.Dispose();page.BackColor=CatalogSurface;page.Padding=new Padding(16,8,16,8);
        var root=LuxuryTheme.Rows(94,50,0);page.Controls.Add(root);var top=LuxuryTheme.Columns(2);top.ColumnStyles[0].Width=72;top.ColumnStyles[1].Width=28;
        var titleBox=LuxuryTheme.Rows(48,30);titleBox.Padding=new Padding(5,4,0,0);var title=LightText("Property dealer dashboard",21,true);title.TextAlign=ContentAlignment.MiddleLeft;titleBox.Controls.Add(title,0,0);var sub=LightText("Manage clients, property deals and agency operations.",11,false,false,SearchMuted);titleBox.Controls.Add(sub,0,1);top.Controls.Add(titleBox,0,0);
        var head=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(0,22,2,0),Margin=Padding.Empty};head.Controls.Add(LightButton("+ Add client",()=>EditDealerClient(null),true));head.Controls.Add(LightButton("+ New deal",()=>EditDealerDeal(null)));top.Controls.Add(head,1,0);root.Controls.Add(top,0,0);
        var nav=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true,BackColor=Color.White,Padding=new Padding(6,5,4,2),Margin=new Padding(0,0,0,5)};var buttons=new Dictionary<string,Button>();
        foreach(var name in new[]{"Overview","Portfolio","Service areas","Dealer inquiries","Clients & matching","Deal pipeline","Appointments","Commissions","Messages","Documents","Insights"}){string tab=name;var b=LightButton(tab,()=>ChangeDealerTab(tab));b.FlatAppearance.BorderSize=0;b.Padding=new Padding(11,0,11,0);buttons[tab]=b;nav.Controls.Add(b);}root.Controls.Add(nav,0,1);dealerContent=LuxuryTheme.Panel(CatalogSurface);root.Controls.Add(dealerContent,0,2);
        refreshDealer=()=>{if(dealerContent.IsDisposed)return;dealerContent.SuspendLayout();BuyerClear(dealerContent);title.Text=dealerTab=="Overview"?"Property dealer dashboard":dealerTab;sub.Text=dealerTab switch{"Portfolio"=>"Manage properties on behalf of multiple sellers.","Service areas"=>"Set the housing schemes and blocks you cover.","Dealer inquiries"=>"Reply to buyers asking about your assigned areas.","Clients & matching"=>"Match buyer requirements to available properties.","Deal pipeline"=>"Track offers, negotiations and completed deals.","Appointments"=>"Arrange and manage property visits.","Commissions"=>"Record calculated earnings and payment status.","Messages"=>"Manage buyer and seller correspondence.","Documents"=>"Track local document records for the agency.","Insights"=>"Explore portfolio and agent performance.",_=>"Manage clients, property deals and agency operations."};
            foreach(var item in buttons){bool active=item.Key==dealerTab;item.Value.BackColor=active?SellerGreen:Color.White;item.Value.ForeColor=active?Color.White:SearchInk;item.Value.FlatAppearance.MouseOverBackColor=active?Color.FromArgb(5,91,65):Color.FromArgb(229,238,228);}
            switch(dealerTab){case "Portfolio":BuildDealerPortfolio(dealerContent);break;case "Service areas":BuildDealerCoverage(dealerContent);break;case "Dealer inquiries":BuildDealerRequests(dealerContent);break;case "Clients & matching":BuildDealerClients(dealerContent);break;case "Deal pipeline":BuildDealerDeals(dealerContent);break;case "Appointments":BuildDealerVisits(dealerContent);break;case "Commissions":BuildDealerCommissions(dealerContent);break;case "Messages":BuildDealerMessages(dealerContent);break;case "Documents":BuildDealerDocuments(dealerContent);break;case "Insights":BuildDealerInsights(dealerContent);break;default:BuildDealerOverview(dealerContent);break;}dealerContent.ResumeLayout(true);};
        page.Tag=(Func<Task>)(()=>{refreshDealer();return Task.CompletedTask;});return page;
    }
    private TableLayoutPanel DealerMetrics(params (string Label,string Value,string Note)[] values){
        var metrics=LuxuryTheme.Columns(values.Length);for(int i=0;i<values.Length;i++){var v=values[i];var box=LuxuryTheme.Rows(28,40,24);box.Padding=new Padding(14,8,8,4);box.BackColor=Color.White;box.Margin=new Padding(0,0,i==values.Length-1?0:10,10);WorkspaceStyle.Round(box,8);box.Controls.Add(LightText(v.Label,11,true),0,0);box.Controls.Add(LightText(v.Value,20,true,false,SellerGreen),0,1);box.Controls.Add(LightText(v.Note,9,false,false,SearchMuted),0,2);metrics.Controls.Add(box,i,0);}return metrics;
    }
    private TableLayoutPanel DealerSummary()=>DealerMetrics(("Active properties",dealer.Listings.Count(l=>l.Status=="Active").ToString(),$"{dealer.Listings.Count} managed listings"),("Clients",dealer.Clients.Count.ToString(),$"{dealer.Clients.Count(c=>c.Role=="Buyer")} buyers · {dealer.Clients.Count(c=>c.Role=="Seller")} sellers"),("Open deals",dealer.Deals.Count(d=>d.Stage!="Completed"&&d.Stage!="Lost").ToString(),$"{dealer.Deals.Count(d=>d.Stage=="Completed")} completed"),("Pending inquiries",DealerDirectory.Load().Requests.Count(r=>r.DealerId==user.Id&&r.Reply.Length==0).ToString(),"Waiting for your response"));
    private void BuildDealerOverview(Panel host){
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=CatalogSurface};host.Controls.Add(scroll);var body=LuxuryTheme.Rows(112,212,40,282);body.Dock=DockStyle.Top;body.Height=646;body.Padding=new Padding(4,3,4,1);scroll.Controls.Add(body);body.Controls.Add(DealerSummary(),0,0);
        var middle=LuxuryTheme.Columns(2);middle.ColumnStyles[0].Width=51;middle.ColumnStyles[1].Width=49;body.Controls.Add(middle,0,1);var pipeline=SellerChart("Active deal pipeline",DealerStages.Take(4).Select(s=>(s,dealer.Deals.Count(d=>d.Stage==s))).ToArray());pipeline.Margin=new Padding(0,0,10,8);middle.Controls.Add(pipeline,0,0);
        var upcoming=LuxuryTheme.Rows(40,0,39);upcoming.BackColor=Color.White;upcoming.Padding=new Padding(13,8,10,7);upcoming.Margin=new Padding(0,0,0,8);middle.Controls.Add(upcoming,1,0);
        upcoming.Controls.Add(LightText("Recent buyer inquiries",14,true),0,0);
        var requests=DealerDirectory.Load().Requests.Where(r=>r.DealerId==user.Id).OrderByDescending(r=>r.Reply.Length==0).ThenByDescending(r=>r.Id).Take(3);
        upcoming.Controls.Add(DealerTable(["Buyer","Location","Status"],requests.Select(r=>new object[]{r.Buyer,r.Location,r.Reply.Length==0?"Awaiting reply":"Replied"})),0,1);
        upcoming.Controls.Add(LightButton("Open dealer inquiries",()=>ChangeDealerTab("Dealer inquiries"),true),0,2);
        var h=LuxuryTheme.Columns(2);h.ColumnStyles[0].Width=75;h.ColumnStyles[1].Width=25;h.Controls.Add(LightText("Featured agency properties",16,true),0,0);var btn=LightButton("View portfolio",()=>ChangeDealerTab("Portfolio"));btn.Anchor=AnchorStyles.Right;h.Controls.Add(btn,1,0);body.Controls.Add(h,0,2);
        var cards=LuxuryTheme.Columns(3);body.Controls.Add(cards,0,3);var featured=dealer.Listings.Where(l=>l.Status=="Active").Take(3).ToArray();for(int i=0;i<featured.Length;i++){var card=DealerPropertyCard(featured[i],true);card.Dock=DockStyle.Fill;cards.Controls.Add(card,i,0);}
    }
}
