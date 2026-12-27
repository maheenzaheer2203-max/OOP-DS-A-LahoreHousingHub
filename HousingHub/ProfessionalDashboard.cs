using System.Data;
using System.Drawing.Drawing2D;

namespace HousingHub;

internal sealed partial class MainForm
{
    private sealed record DemoProperty(string Asset,string Type,string Title,string Location,string Area,string Price,string Status);
    private static readonly DemoProperty[] ExampleProperties = [
        new("reference-villa","HOUSE","Contemporary family residence","DHA Phase 6 · Lahore","1 Kanal · 5 beds","PKR 8.45 Cr","Available"),
        new("reference-plot","PLOT","Premium residential plot","Bahria Town · Lahore","10 Marla · Corner","PKR 1.85 Cr","Available"),
        new("reference-apartment","APARTMENT","Skyline two-bedroom apartment","Gulberg III · Lahore","1,450 sq ft · 2 beds","PKR 2.40 Cr","Available"),
        new("townhouse","HOUSE","Modern garden home","Lake City · Lahore","10 Marla · 4 beds","PKR 4.20 Cr","Available"),
        new("garden-plot","PLOT","Park-facing residential plot","Park View City · Lahore","5 Marla · Park facing","PKR 79 Lac","Available"),
        new("retail","COMMERCIAL","Mixed-use commercial suite","Johar Town · Lahore","1,100 sq ft","PKR 2.75 Cr","Available")
    ];
    private Panel ProfessionalDashboard()
    {
        (string role, string title, string subtitle, string portfolio, string tableTitle, string chartTitle) = user.Role switch {
            Role.Buyer => ("BUYER","Find a place to call home","Explore Lahore's property market and manage your shortlist.","Featured properties","Your recent activity","Property inventory by type"),
            Role.Agent => ("SELLER","Make every listing count","Manage your inventory, track buyer interest and prioritize promising leads.","Your property portfolio","Recent buyer inquiries","Portfolio by property type"),
            Role.Agency => ("DEALER","Your agency at a glance","Oversee your agents, property portfolio and buyer pipeline.","Agency portfolio","Agent performance & roster","Agency inventory by type"),
            Role.SuperAdmin => ("ADMIN","Platform operations","Monitor active inventory, user accounts and outstanding reviews.","Platform property inventory","Document review queue","Platform inventory by type"),
            _ => ("MODERATOR","Review and trust center","Prioritize pending documents, identify issues and review advertised properties.","Properties for review","Pending document reviews","Inventory by property type")
        };
        var (page, _, oldGrid)=Page(role.ToLowerInvariant() + " dashboard",false);
        var old=oldGrid.Parent!; page.Controls.Remove(old); old.Dispose();
        page.BackColor=LuxuryTheme.Midnight; page.Padding=new Padding(22,15,22,12);
        var scroll=new Panel { Dock=DockStyle.Fill, AutoScroll=true, BackColor=LuxuryTheme.Midnight };
        page.Controls.Add(scroll);
        var body=offlineDashboardPreview ? LuxuryTheme.Rows(194,116,43,280,43,306,43,280,35) : LuxuryTheme.Rows(194,116,43,280,43,306,35);
        body.Dock=DockStyle.Top; body.Height=offlineDashboardPreview ? 1340 : 1017; body.Margin=Padding.Empty;
        scroll.Controls.Add(body);
        var hero=LuxuryTheme.Photo(MarketAsset(user.ReviewsDocuments?"neighborhood":"villa"),true);
        hero.Margin=new Padding(0,0,0,12);
        WorkspaceStyle.Round(hero,12);
        var heroCopy=LuxuryTheme.Rows(29,62,47,30,0);
        heroCopy.Padding=new Padding(24,16,18,8); heroCopy.BackColor=Color.Transparent;
        heroCopy.Controls.Add(LuxuryTheme.Text(role+" WORKSPACE   /   LAHORE",11,LuxuryTheme.Gold,true),0,0);
        heroCopy.Controls.Add(LuxuryTheme.Text(title,30,LuxuryTheme.Ivory,false,true),0,1);
        heroCopy.Controls.Add(LuxuryTheme.Text(subtitle,12,LuxuryTheme.Ivory),0,2);
        heroCopy.Controls.Add(LuxuryTheme.Text(offlineDashboardPreview?"Illustrative photos and fictional preview data":$"Welcome, {user.Name}",10,LuxuryTheme.Gold),0,3);
        hero.Controls.Add(heroCopy); body.Controls.Add(hero,0,0);
        var metrics=LuxuryTheme.Columns(4);
        var captions=new Label[4];var values=new Label[4];var notes=new Label[4];
        for(int i=0;i<4;i++){
            var metric=LuxuryTheme.Rows(24,43,25); metric.Padding=new Padding(15,10,9,5); metric.BackColor=LuxuryTheme.Card; metric.Margin=new Padding(0,0,i==3?0:12,10);
            captions[i]=LuxuryTheme.Text("",10,LuxuryTheme.Muted,true);
            values[i]=LuxuryTheme.Text("—",26,LuxuryTheme.Gold,false,true);
            notes[i]=LuxuryTheme.Text("",10,LuxuryTheme.Muted);
            metric.Controls.Add(captions[i],0,0); metric.Controls.Add(values[i],0,1);metric.Controls.Add(notes[i],0,2);
            WorkspaceStyle.Round(metric,9);metrics.Controls.Add(metric,i,0);
        }
        body.Controls.Add(metrics,0,1);
        void Metric(int i,string caption,string value,string note){captions[i].Text=caption;values[i].Text=value;notes[i].Text=note;}
        var section=LuxuryTheme.Columns(2);section.ColumnStyles[0].Width=68;section.ColumnStyles[1].Width=32;
        section.Controls.Add(LuxuryTheme.Text(portfolio,19,LuxuryTheme.Ivory,false,true),0,0);
        var sectionLabel=LuxuryTheme.Text(offlineDashboardPreview?"REFERENCE PHOTOS • NOT ACTUAL LISTINGS":"Latest inventory",10,LuxuryTheme.Muted);
        sectionLabel.TextAlign=ContentAlignment.MiddleRight; section.Controls.Add(sectionLabel,1,0);body.Controls.Add(section,0,2);
        var cards=LuxuryTheme.Columns(3);body.Controls.Add(cards,0,3);
        void AddCard(int i,Image? img,string type,string itemTitle,string place,string area,string price,string state,bool sample,DataRow? listing=null,TableLayoutPanel? destination=null){
            var card=LuxuryTheme.Rows(147,23,30,22,21,28);
            card.BackColor=LuxuryTheme.Card;card.Margin=new Padding(0,0,i==2?0:12,8);
            WorkspaceStyle.Round(card,11);
            var photo=LuxuryTheme.Photo(img);card.Controls.Add(photo,0,0);
            Label L(string text,float size,Color color,bool bold=false,bool serif=false){
                var label=LuxuryTheme.Text(text,size,color,bold,serif);label.Padding=new Padding(12,0,6,0);return label;
            }
            card.Controls.Add(L(type+"  ·  "+state+(sample?" · REFERENCE PHOTO":""),9,LuxuryTheme.Gold,true),0,1);
            card.Controls.Add(L(itemTitle,15,LuxuryTheme.Ivory,false,true),0,2);
            card.Controls.Add(L(place,10,LuxuryTheme.Muted),0,3);
            card.Controls.Add(L(area,10,LuxuryTheme.Ivory),0,4);
            card.Controls.Add(L(price,14,LuxuryTheme.Gold,true),0,5);
            if(listing!=null){card.Cursor=Cursors.Hand;foreach(Control c in card.Controls)c.Click+=async (_,_)=>await Run(()=>OpenMarketProperty(listing));}
            (destination ?? cards).Controls.Add(card,i,0);
        }
        body.Controls.Add(LuxuryTheme.Text("Market intelligence & operations",19,LuxuryTheme.Ivory,false,true),0,4);
        var analytics=LuxuryTheme.Columns(2);analytics.ColumnStyles[0].Width=32;analytics.ColumnStyles[1].Width=68;
        body.Controls.Add(analytics,0,5);
        var chart=LuxuryTheme.Rows(38,0,26);chart.BackColor=LuxuryTheme.Card;chart.Padding=new Padding(17,11,14,10);chart.Margin=new Padding(0,0,12,0);
        chart.Controls.Add(LuxuryTheme.Text(chartTitle,14,LuxuryTheme.Ivory,true),0,0);
        var bars=LuxuryTheme.Panel();chart.Controls.Add(bars,0,1);
        chart.Controls.Add(LuxuryTheme.Text(offlineDashboardPreview?"Illustrative distribution":"Current visible inventory",10,LuxuryTheme.Muted),0,2);
        analytics.Controls.Add(chart,0,0);
        var activity=LuxuryTheme.Rows(40,0);activity.BackColor=LuxuryTheme.Card;activity.Padding=new Padding(16,9,16,12);analytics.Controls.Add(activity,1,0);
        activity.Controls.Add(LuxuryTheme.Text(tableTitle,15,LuxuryTheme.Ivory,true),0,0);
        var grid=Grid(); grid.MultiSelect=false;grid.RowTemplate.Height=31;grid.ColumnHeadersHeight=34;
        grid.BackgroundColor=LuxuryTheme.Card;grid.GridColor=Color.FromArgb(53,69,59);
        grid.ColumnHeadersDefaultCellStyle.BackColor=LuxuryTheme.Forest;grid.ColumnHeadersDefaultCellStyle.ForeColor=LuxuryTheme.Gold;
        grid.DefaultCellStyle.BackColor=LuxuryTheme.Card;grid.DefaultCellStyle.ForeColor=LuxuryTheme.Ivory;
        grid.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(35,45,39);
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor=LuxuryTheme.Forest;grid.ColumnHeadersDefaultCellStyle.SelectionForeColor=LuxuryTheme.Gold;grid.DefaultCellStyle.SelectionBackColor=LuxuryTheme.Forest;grid.DefaultCellStyle.SelectionForeColor=LuxuryTheme.Ivory;
        activity.Controls.Add(grid,0,1);
        var more=LuxuryTheme.Columns(3);
        if(offlineDashboardPreview){body.Controls.Add(LuxuryTheme.Text("More sample properties",19,LuxuryTheme.Ivory,false,true),0,6);body.Controls.Add(more,0,7);}
        body.Controls.Add(LuxuryTheme.Text(offlineDashboardPreview?"LOCAL PREVIEW   •   Not live market data   •   Photos are illustrative":"Lahore Housing Hub   •   Administrative review is not proof of title",10,LuxuryTheme.Muted),0,offlineDashboardPreview?8:6);
        string[] types=["House","Plot","Apartment","Commercial"];
        int[] distribution=[0,0,0,0];
        bars.Paint += (_,e)=>{
            if(bars.Width<30||bars.Height<30)return;
            int max=Math.Max(1,distribution.Max());
            int h=Math.Max(36,bars.Height/4);
            using var f=new Font("Segoe UI",10);using var muted=new SolidBrush(LuxuryTheme.Muted);using var gold=new SolidBrush(LuxuryTheme.Gold);
            using var green=new SolidBrush(LuxuryTheme.Emerald);using var track=new SolidBrush(LuxuryTheme.Forest);
            for(int i=0;i<4;i++){
                int y=i*h;e.Graphics.DrawString(types[i],f,muted,0,y);
                var n=distribution[i].ToString("N0");var w=e.Graphics.MeasureString(n,f).Width;e.Graphics.DrawString(n,f,gold,bars.Width-w-1,y);
                e.Graphics.FillRectangle(track,0,y+23,bars.Width-2,9);
                if(distribution[i]>0)e.Graphics.FillRectangle(green,0,y+23,Math.Max(2,(bars.Width-2)*distribution[i]/max),9);
            }
        };
        DataTable Sample(string[] columns,params string[][] rows){var data=new DataTable();foreach(var c in columns)data.Columns.Add(c);foreach(var r in rows)data.Rows.Add(r);return data;}
        async Task Refresh(){
            foreach(Control c in cards.Controls.Cast<Control>().ToArray()) c.Dispose();
            if(offlineDashboardPreview){
                DataTable data;
                string[] states;
                switch(user.Role){
                    case Role.Buyer:
                        Metric(0,"AVAILABLE PROPERTIES","384","Across 12 housing schemes");Metric(1,"SAVED PROPERTIES","18","Your shortlist");Metric(2,"ACTIVE INQUIRIES","7","3 awaiting replies");Metric(3,"HOUSING SCHEMES","12","Browse by neighborhood");
                        distribution=[142,168,51,23];states=["For sale","For sale","For sale"];
                        data=Sample(["Property","Location","Price","Activity"],
                            ["Family residence","DHA Phase 6","PKR 8.45 Cr","Saved"],["Corner residential plot","Bahria Town","PKR 1.85 Cr","Inquiry sent"],["Skyline apartment","Gulberg III","PKR 2.40 Cr","Saved"],["Garden home","Lake City","PKR 4.20 Cr","Viewing requested"],["Park-facing plot","Park View City","PKR 79 Lac","Saved"],["Commercial suite","Johar Town","PKR 2.75 Cr","Recently viewed"]);break;
                    case Role.Agent:
                        Metric(0,"ACTIVE LISTINGS","42","Published inventory");Metric(1,"ARCHIVED","9","Off-market properties");Metric(2,"BUYER INQUIRIES","27","8 new inquiries");Metric(3,"PORTFOLIO VALUE","PKR 96 Cr","Illustrative asking value");
                        distribution=[19,13,7,3];states=["Published","Published","Published"];
                        data=Sample(["Property","Buyer","Request","Status"],["Family residence","A. Raza","Schedule viewing","New"],["Corner plot","M. Khan","Offer details","Replied"],["Skyline apartment","S. Ahmed","Payment plan","New"],["Garden home","H. Ali","Availability","Replied"],["Park-facing plot","N. Malik","Documents","New"],["Commercial suite","F. Shah","Price negotiation","New"]);break;
                    case Role.Agency:
                        Metric(0,"ACTIVE AGENTS","16","Across 3 teams");Metric(1,"ACTIVE LISTINGS","128","Agency inventory");Metric(2,"BUYER INQUIRIES","63","14 new leads");Metric(3,"PORTFOLIO VALUE","PKR 285 Cr","Illustrative asking value");
                        distribution=[46,52,21,9];states=["Agency listing","Agency listing","Agency listing"];
                        data=Sample(["Agent","Listings","Inquiries","Status"],["A. Khan","24","17","Active"],["S. Malik","21","12","Active"],["M. Raza","18","8","Active"],["H. Ahmad","17","9","Active"],["N. Shah","15","6","Active"],["F. Ali","11","4","Active"]);break;
                    case Role.SuperAdmin:
                        Metric(0,"ACTIVE LISTINGS","384","Published platform inventory");Metric(1,"PENDING REVIEWS","32","Document queue");Metric(2,"USER ACCOUNTS","1,248","Across all roles");Metric(3,"HOUSING SCHEMES","12","Platform directory");
                        distribution=[142,168,51,23];states=["Published","Published","Published"];
                        data=Sample(["Property","Document","Queue age","Status"],["Family residence","Ownership document","2 days","Pending"],["Corner plot","Sale agreement","1 day","Pending"],["Skyline apartment","Building approval","1 day","Pending"],["Garden home","Ownership document","Today","Pending"],["Park-facing plot","Transfer record","Today","Pending"],["Commercial suite","Approval document","Today","Pending"]);break;
                    default:
                        Metric(0,"PENDING DOCUMENTS","32","Awaiting manual review");Metric(1,"ACTIVE LISTINGS","384","Published inventory");Metric(2,"HOUSING SCHEMES","12","Reference records");Metric(3,"ARCHIVED LISTINGS","48","Off-market inventory");
                        distribution=[142,168,51,23];states=["Review queue","Review queue","Review queue"];
                        data=Sample(["Property","Document","Priority","Status"],["Family residence","Ownership document","High","Pending"],["Corner plot","Transfer record","High","Pending"],["Skyline apartment","Building approval","Normal","Pending"],["Garden home","Sale agreement","Normal","Pending"],["Park-facing plot","Ownership document","Normal","Pending"],["Commercial suite","Approval document","Normal","Pending"]);break;
                }
                for(int i=0;i<3;i++){var p=ExampleProperties[i];AddCard(i,MarketAsset(p.Asset),p.Type,p.Title,p.Location,p.Area,p.Price,states[i],true);}
                foreach(Control c in more.Controls.Cast<Control>().ToArray()) c.Dispose();
                for(int i=0;i<3;i++){var p=ExampleProperties[i+3];AddCard(i,MarketAsset(p.Asset),p.Type,p.Title,p.Location,p.Area,p.Price,states[i],true,destination:more);}
                Bind(grid,data);grid.ClearSelection();bars.Invalidate();return;
            }
            var listings=await store.Search(user,managed:user.ManagesListings);
            var active=listings.AsEnumerable().Where(r=>!r.Field<bool>("Archived")).ToArray();
            int schemes=active.Select(r=>r["Scheme"].ToString()).Distinct().Count();
            for(int i=0;i<types.Length;i++)distribution[i]=active.Count(r=>(r["Type"].ToString()??"").Contains(types[i],StringComparison.OrdinalIgnoreCase));
            bars.Invalidate();
            if(user.Role==Role.Buyer){
                var saved=await store.Search(user,favourites:true);var inquiries=await store.Inquiries(user);
                Metric(0,"AVAILABLE PROPERTIES",active.Length.ToString("N0"),"Published inventory");Metric(1,"SAVED PROPERTIES",saved.Rows.Count.ToString("N0"),"Your shortlist");Metric(2,"MY INQUIRIES",inquiries.Rows.Count.ToString("N0"),"Submitted requests");Metric(3,"HOUSING SCHEMES",schemes.ToString("N0"),"With active listings");
                Bind(grid,saved,"Id","BlockId","Archived","Description");
            }else if(user.Role==Role.Agent||user.Role==Role.Agency){
                var inquiries=await store.Inquiries(user);
                if(user.Role==Role.Agent){Metric(0,"ACTIVE LISTINGS",active.Length.ToString("N0"),"Published inventory");Metric(1,"ARCHIVED",(listings.Rows.Count-active.Length).ToString("N0"),"Off-market");Bind(grid,inquiries,"Id");}
                else{var accounts=await store.Users(user);Metric(0,"ACTIVE AGENTS",accounts.AsEnumerable().Count(r=>r.Field<bool>("Enabled")).ToString("N0"),"Enabled accounts");Metric(1,"ACTIVE LISTINGS",active.Length.ToString("N0"),"Agency inventory");Bind(grid,accounts,"Id","Role","Agency");}
                Metric(2,"BUYER INQUIRIES",inquiries.Rows.Count.ToString("N0"),"Received inquiries");Metric(3,"PORTFOLIO VALUE",$"PKR {active.Sum(r=>r.Field<decimal>("Price (PKR)"))/10000000m:0.##} Cr","Sum of asking prices");
            }else{
                var documents=await store.PendingDocuments(user);var directory=await store.Reference("Schemes");
                Metric(0,"ACTIVE LISTINGS",active.Length.ToString("N0"),"Published inventory");Metric(1,"PENDING REVIEWS",documents.Rows.Count.ToString("N0"),"Document queue");Metric(2,"HOUSING SCHEMES",directory.Rows.Count.ToString("N0"),"Reference directory");Metric(3,user.Role==Role.SuperAdmin?"USER ACCOUNTS":"ARCHIVED LISTINGS",user.Role==Role.SuperAdmin?(await store.Users(user)).Rows.Count.ToString("N0"):(listings.Rows.Count-active.Length).ToString("N0"),"Current records");Bind(grid,documents,"Id","PropertyId");
            }
            for(int i=0;i<Math.Min(3,active.Length);i++){
                var row=active[i];var (img,demo)=PropertyImage(row,await store.ListingPhoto(user,row.Field<int>("Id")));
                AddCard(i,img,row["Type"].ToString()??"",row["Title"].ToString()??"",row["Scheme"]+" · "+row["Block"],row["Marla"]+" Marla",$"PKR {row.Field<decimal>("Price (PKR)")/10000000m:0.##} Cr","Published",demo,row);
            }
            if(active.Length==0){var empty=LuxuryTheme.Text("No active properties yet. Use the navigation to explore or add listings.",14,LuxuryTheme.Muted);cards.Controls.Add(empty,0,0);cards.SetColumnSpan(empty,3);}
        }
        grid.CellDoubleClick += async (_,e)=>{
            if(offlineDashboardPreview||e.RowIndex<0)return;
            await Run(async ()=>{var row=Selected(grid);if(user.Role==Role.Buyer)await OpenMarketProperty(row);else if(user.Role==Role.Agent)MessageBox.Show(this,row.Field<string>("Message"),"Buyer inquiry");else if(user.ReviewsDocuments){await DocumentDialog(row.Field<int>("PropertyId"));await Refresh();}});
        };
        page.Tag=(Func<Task>)Refresh;return page;
    }
}


