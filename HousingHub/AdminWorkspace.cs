namespace HousingHub;

internal sealed partial class MainForm
{
    private static readonly string[] AdminTabs = ["Overview", "Users", "Properties", "Dealer verification", "Buyer inquiries", "Housing schemes", "Documents", "Complaints", "Transactions", "Analytics", "Announcements", "Activity logs", "Settings"];
    private string adminTab = "Overview";
    private string adminReviewFilter = "";
    private void ReviewAdmin(string tab){adminReviewFilter=tab=="Complaints"?"Open":"Pending review";ChangeAdminTab(tab);}
    private Panel? adminContent;
    private Action? refreshAdmin;
    private void ChangeAdminTab(string tab) { adminTab = tab; refreshAdmin?.Invoke(); }

    private Panel AdminWorkspace()
    {
        LoadAdmin(); if(!AppMode.Live) FormClosed += (_, _) => SaveAdmin();
        var (page, _, oldGrid) = Page("Administration", false);
        var old = oldGrid.Parent!; page.Controls.Remove(old); old.Dispose();
        page.Padding = new Padding(0); page.BackColor = CatalogSurface;
        var split = LuxuryTheme.Columns(2);
        split.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, 238);
        split.ColumnStyles[1] = new ColumnStyle(SizeType.Percent, 100);
        page.Controls.Add(split);
        var sidebar = LuxuryTheme.Rows(86, 0, 50);
        sidebar.BackColor = Color.White; sidebar.Padding = new Padding(12, 12, 12, 8); sidebar.Margin = new Padding(0,0,1,0);
        split.Controls.Add(sidebar,0,0);
        var navHeader = LuxuryTheme.Rows(35,31);
        navHeader.Controls.Add(LightText("Administration", 15, true),0,0);
        navHeader.Controls.Add(LightText("Platform management", 10, false, false, SearchMuted),0,1);
        sidebar.Controls.Add(navHeader,0,0);
        var nav = new FlowLayoutPanel { Dock=DockStyle.Fill, FlowDirection=FlowDirection.TopDown, WrapContents=false, AutoScroll=true, BackColor=Color.White, Margin=Padding.Empty };
        sidebar.Controls.Add(nav,0,1);
        var buttons = new Dictionary<string,Button>();
        foreach(var tab in AdminTabs)
        {
            string target=tab;
            var b=LightButton(tab,()=>ChangeAdminTab(target));
            b.AutoSize=false; b.Width=204; b.Height=43; b.FlatAppearance.BorderSize=0; b.TextAlign=ContentAlignment.MiddleLeft;
            b.Padding=new Padding(11,0,3,0); b.Margin=new Padding(0,0,0,5); buttons[tab]=b; nav.Controls.Add(b);
        }
        sidebar.Controls.Add(LightText(AppMode.Live?"ADMINISTRATION":"LOCAL DEMO  •  ADMIN",9,true,false,SearchMuted),0,2);
        var workspace=LuxuryTheme.Rows(92,0);workspace.Padding=new Padding(18,8,16,10);split.Controls.Add(workspace,1,0);
        var header=LuxuryTheme.Columns(2);header.ColumnStyles[0].Width=72;header.ColumnStyles[1].Width=28;
        var heading=LuxuryTheme.Rows(48,30);heading.Controls.Add(LightText("Admin dashboard",23,true),0,0);
        var title=(Label)heading.GetControlFromPosition(0,0)!;title.TextAlign=ContentAlignment.MiddleLeft;
        var subtitle=LightText("Monitor and manage the Lahore Housing Hub platform.",11,false,false,SearchMuted);heading.Controls.Add(subtitle,0,1);header.Controls.Add(heading,0,0);
        var headActions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(0,14,0,0)};
        headActions.Controls.Add(LightButton("Review listings",()=>ReviewAdmin("Properties"),true));header.Controls.Add(headActions,1,0);workspace.Controls.Add(header,0,0);
        adminContent=LuxuryTheme.Panel(CatalogSurface);workspace.Controls.Add(adminContent,0,1);
        refreshAdmin=()=>{
            if(adminContent.IsDisposed)return;
            adminContent.SuspendLayout(); BuyerClear(adminContent);
            title.Text=adminTab=="Overview"?"Admin dashboard":adminTab;
            subtitle.Text=adminTab switch {
                "Users"=>"Review, activate and suspend registered accounts.","Properties"=>"Moderate submitted property listings.","Dealer verification"=>"Review agency registration records.","Buyer inquiries"=>"Reply to property inquiries from areas without an assigned dealer.","Housing schemes"=>"Maintain the Lahore housing society directory.","Documents"=>"Review document records; not legal verification.","Complaints"=>"Investigate and resolve reported issues.","Transactions"=>"Monitor deal stages and flag issues.","Analytics"=>"Explore the catalogue and platform activity.","Announcements"=>"Draft and publish local announcements.","Activity logs"=>"Review recorded moderation and management actions.","Settings"=>"Manage platform preferences.",_=>"Monitor and manage the Lahore Housing Hub platform."};
            foreach(var item in buttons){bool active=item.Key==adminTab;item.Value.BackColor=active?SellerGreen:Color.White;item.Value.ForeColor=active?Color.White:SearchInk;item.Value.FlatAppearance.MouseOverBackColor=active?LuxuryTheme.Forest:Color.FromArgb(229,238,228);}
            switch(adminTab){case "Overview":BuildAdminOverview(adminContent);break;case "Analytics":BuildAdminAnalytics(adminContent);break;case "Activity logs":BuildAdminActivity(adminContent);break;case "Buyer inquiries":BuildDealerRequests(adminContent);break;default:BuildAdminRecords(adminContent,adminTab);break;}
            adminContent.ResumeLayout(true);
        };
        page.Tag=(Func<Task>)(()=>{refreshAdmin();return Task.CompletedTask;});return page;
    }

    private int AdminPending => admin.Count("Properties","Pending review")+admin.Count("Dealer verification","Pending review")+admin.Count("Documents","Pending review");
    private IEnumerable<BuyerProperty> AdminCatalogue => BuyerInventory.Where(p=>p.IsSample || admin.In("Properties").Any(r=>r.SharedListingId==p.Id && r.Status=="Published"));
    private int AdminSupportPending => DealerDirectory.Load().Requests.Count(r=>r.DealerId==0 && string.IsNullOrWhiteSpace(r.Reply));
    private TableLayoutPanel AdminSummary()=>DealerMetrics(
        ("Managed users",admin.Count("Users").ToString("N0"),$"{admin.Count("Users","Active")} active accounts"),
        ("Property catalogue",AdminCatalogue.Count().ToString("N0"),$"{SeedInventory.Length} reference listings"),
        ("Pending approvals",AdminPending.ToString("N0"),"Listings, dealers & documents"),
        ("Buyer inquiries",DealerDirectory.Load().Requests.Count.ToString("N0"),$"{AdminSupportPending} awaiting admin reply"));

    private void BuildAdminOverview(Panel host)
    {
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=CatalogSurface};host.Controls.Add(scroll);
        var body=LuxuryTheme.Rows(112,280,270);body.Dock=DockStyle.Top;body.Height=662;scroll.Controls.Add(body);body.Controls.Add(AdminSummary(),0,0);
        var middle=LuxuryTheme.Columns(2);middle.ColumnStyles[0].Width=51;middle.ColumnStyles[1].Width=49;body.Controls.Add(middle,0,1);
        var queue=LuxuryTheme.Rows(39,0);queue.BackColor=Color.White;queue.Padding=new Padding(13,8,13,8);queue.Margin=new Padding(0,0,10,10);queue.Controls.Add(LightText("Review queue",15,true),0,0);middle.Controls.Add(queue,0,0);
        var tasks=LuxuryTheme.Rows(0,0,0,0,0);foreach(RowStyle r in tasks.RowStyles)r.Height=20;queue.Controls.Add(tasks,0,1);
        var categories=new[]{("Property approvals","Properties",admin.Count("Properties","Pending review")),("Dealer verification","Dealer verification",admin.Count("Dealer verification","Pending review")),("Document reviews","Documents",admin.Count("Documents","Pending review")),("Open complaints","Complaints",admin.Count("Complaints","Open")),("Support inquiries","Buyer inquiries",AdminSupportPending)};
        for(int i=0;i<categories.Length;i++){
            var item=categories[i];var row=LuxuryTheme.Columns(2);row.ColumnStyles[0].Width=68;row.ColumnStyles[1].Width=32;row.BackColor=i%2==0?Color.FromArgb(244,248,245):Color.White;row.Padding=new Padding(7,4,5,4);
            var label=LightText($"{item.Item1}   •   {item.Item3}",11,true);label.TextAlign=ContentAlignment.MiddleLeft;row.Controls.Add(label,0,0);var button=LightButton("Review",()=>{if(item.Item2=="Buyer inquiries")ChangeAdminTab(item.Item2);else ReviewAdmin(item.Item2);});button.Anchor=AnchorStyles.Right;row.Controls.Add(button,1,0);tasks.Controls.Add(row,0,i);
        }
        var chart=SellerChart("Catalogue by property type",AdminCatalogue.GroupBy(r=>r.Type).OrderByDescending(g=>g.Count()).Select(g=>(g.Key,g.Count())).ToArray());chart.Margin=new Padding(0,0,0,10);middle.Controls.Add(chart,1,0);
        var lower=LuxuryTheme.Columns(2);lower.ColumnStyles[0].Width=51;lower.ColumnStyles[1].Width=49;body.Controls.Add(lower,0,2);
        var areas=SellerChart("Top catalogue housing schemes",AdminCatalogue.GroupBy(r=>r.Scheme).OrderByDescending(g=>g.Count()).Take(5).Select(g=>(g.Key,g.Count())).ToArray());areas.Margin=new Padding(0,0,10,0);lower.Controls.Add(areas,0,0);
        var recent=LuxuryTheme.Rows(40,0,40);recent.BackColor=Color.White;recent.Padding=new Padding(12,7,12,7);recent.Controls.Add(LightText("Recent activity",15,true),0,0);lower.Controls.Add(recent,1,0);
        recent.Controls.Add(DealerTable(["Action","Module","Date"],admin.Activity.Take(5).Select(r=>new object[]{r.Title,r.Group,r.Date.ToString("dd MMM, HH:mm")})),0,1);recent.Controls.Add(LightButton("View activity logs",()=>ChangeAdminTab("Activity logs")),0,2);
    }

    private void BuildAdminAnalytics(Panel host)
    {
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=CatalogSurface};host.Controls.Add(scroll);var body=LuxuryTheme.Rows(112,280,280);body.Dock=DockStyle.Top;body.Height=672;scroll.Controls.Add(body);body.Controls.Add(AdminSummary(),0,0);
        var row=LuxuryTheme.Columns(2);body.Controls.Add(row,0,1);var row2=LuxuryTheme.Columns(2);body.Controls.Add(row2,0,2);
        void Chart(TableLayoutPanel layout,int col,string name,IEnumerable<(string,int)> values){var c=SellerChart(name,values.ToArray());c.Margin=new Padding(0,0,col==0?10:0,10);layout.Controls.Add(c,col,0);}
        Chart(row,0,"Accounts by role",admin.In("Users").GroupBy(r=>r.Category).Select(g=>(g.Key,g.Count())));
        Chart(row,1,"Property moderation status",admin.In("Properties").GroupBy(r=>r.Status).OrderByDescending(g=>g.Count()).Select(g=>(g.Key,g.Count())));
        Chart(row2,0,"Most listed locations",AdminCatalogue.GroupBy(r=>r.Scheme).OrderByDescending(g=>g.Count()).Take(5).Select(g=>(g.Key,g.Count())));
        Chart(row2,1,"Recorded deal stages (includes examples)",admin.In("Transactions").GroupBy(r=>r.Category).OrderByDescending(g=>g.Count()).Select(g=>(g.Key,g.Count())));
    }

    private void BuildAdminActivity(Panel host)
    {
        var root=LuxuryTheme.Rows(48,0);host.Controls.Add(root);root.Controls.Add(LightText($"{admin.Activity.Count} recorded actions",15,true),0,0);
        var grid=DealerTable(["Time","Admin","Module","Action","Record"],admin.Activity.Select(r=>new object[]{r.Date.ToString("dd MMM yyyy, HH:mm"),r.Owner,r.Group,r.Title,r.Category}));root.Controls.Add(grid,0,1);
    }
}
