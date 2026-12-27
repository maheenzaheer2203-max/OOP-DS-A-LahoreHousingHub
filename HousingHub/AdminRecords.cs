using System.Data;

namespace HousingHub;

internal sealed partial class MainForm
{
    private static string[] AdminColumns(string group) => group switch
    {
        "Users" => ["ID","User","Role","Email","Status"],
        "Properties" => ["ID","Property","Type","Scheme","Price","Status"],
        "Dealer verification" => ["ID","Agency","Registration","Status"],
        "Housing schemes" => ["ID","Scheme","Type","City","Status"],
        "Documents" => ["ID","Document","Property","Scheme","Status"],
        "Complaints" => ["ID","Report","Scheme","Reported by","Status"],
        "Transactions" => ["ID","Property","Stage","Buyer","Value","Review"],
        "Announcements" => ["ID","Announcement","Category","Audience","Status"],
        "Settings" => ["ID","Preference","Category","Status"],
        _ => ["ID","Record","Category","Owner","Status"]
    };
    private static object[] AdminRow(AdminRecord r) => r.Group switch
    {
        "Properties" => [r.Id,r.Title,r.Category,r.Owner,DealerMoney(r.Price),r.Status],
        "Transactions" => [r.Id,r.Title,r.Category,r.Owner,DealerMoney(r.Price),r.Status],
        "Dealer verification" => [r.Id,r.Title,r.Owner,r.Status],
        "Settings" => [r.Id,r.Title,r.Category,r.Status],
        _ => [r.Id,r.Title,r.Category,r.Owner,r.Status]
    };
    private static (string Label,string Status)[] AdminTransitions(string group) => group switch
    {
        "Users"=>[("Activate","Active"),("Suspend","Suspended")],
        "Properties"=>[("Approve listing","Published"),("Reject listing","Rejected"),("Archive listing","Archived"),("Return to review","Pending review")],
        "Dealer verification"=>[("Verify dealer","Verified"),("Reject registration","Rejected"),("Request review","Pending review")],
        "Housing schemes"=>[("Activate scheme","Active"),("Deactivate scheme","Inactive")],
        "Documents"=>[("Mark verified","Verified"),("Reject record","Rejected"),("Request review","Pending review")],
        "Complaints"=>[("Investigate","Investigating"),("Resolve complaint","Resolved"),("Reopen complaint","Open")],
        "Transactions"=>[("Flag for review","Flagged"),("Mark reviewed","Reviewed"),("Clear flag","Normal")],
        "Announcements"=>[("Publish notice","Published"),("Unpublish notice","Draft")],
        "Settings"=>[("Enable","Enabled"),("Disable","Disabled")],
        _=>[]
    };

    private IEnumerable<AdminRecord> FilterAdminRecords(string group,string query,string selectedStatus)
    {
        return admin.In(group).Where(r=>(selectedStatus=="All statuses"||r.Status==selectedStatus) &&
            (query.Length==0||$"{r.Title} {r.Category} {r.Owner} {r.Detail} {r.Status}".Contains(query,StringComparison.OrdinalIgnoreCase)));
    }

    private void BuildAdminRecords(Panel host,string group)
    {
        var root=LuxuryTheme.Rows(53,37,0);host.Controls.Add(root);
        var toolbar=DealerActions();toolbar.Padding=new Padding(7,7,5,0);root.Controls.Add(toolbar,0,0);
        var searchLabel=LightText("Search",10,true);searchLabel.Dock=DockStyle.None;searchLabel.Size=new Size(60,34);searchLabel.TextAlign=ContentAlignment.MiddleLeft;toolbar.Controls.Add(searchLabel);
        var search=new TextBox{Width=250,Height=34,Font=new Font("Segoe UI",11),PlaceholderText="Search records…",Margin=new Padding(0,3,9,0)};toolbar.Controls.Add(search);
        var statuses=DealerCombo(new[]{"All statuses"}.Concat(AdminTransitions(group).Select(t=>t.Status)).Concat(admin.In(group).Select(r=>r.Status)).Distinct());if(adminReviewFilter.Length>0 && statuses.Items.Contains(adminReviewFilter))statuses.SelectedItem=adminReviewFilter;adminReviewFilter="";statuses.Width=170;statuses.Margin=new Padding(0,3,9,0);toolbar.Controls.Add(statuses);
        var clear=LightButton("Reset",()=>{search.Clear();statuses.SelectedIndex=0;});toolbar.Controls.Add(clear);
        if(group=="Settings" && AppMode.Live && user.Role==Role.SuperAdmin)
        {
            var emailSetup=LightButton(EmailOtp.IsConfigured?"Email sender configured":"Configure email sender",async ()=>{
                try{
                    using var entry=new EntryForm("Administrator email sender","Test and save securely");
                    entry.TextField("Gmail sender address",Environment.GetEnvironmentVariable("HOUSINGHUB_SMTP_USER")??"",254);
                    entry.TextField("Google App Password",length:64,secret:true);
                    entry.Finish();
                    if(entry.ShowDialog(this)!=DialogResult.OK)return;
                    await EmailOtp.ConfigureGmailForSession(entry.Value("Gmail sender address"),entry.Password("Google App Password"),remember:true);
                    MessageBox.Show(this,"Email sender verified and saved securely for this Windows account.","Email verification",MessageBoxButtons.OK,MessageBoxIcon.Information);
                    if(!IsDisposed)ChangeAdminTab("Settings");
                }catch(Exception ex){MessageBox.Show(this,ex.Message,"Email verification");}
            },true);
            toolbar.Controls.Add(emailSetup);
        }
        bool canAdd=group is "Housing schemes" or "Announcements";
        if(canAdd)toolbar.Controls.Add(LightButton(group=="Housing schemes"?"+ Add scheme":"+ New announcement",()=>EditAdminRecord(group,null),true));
        var count=LightText("",11,true);count.Padding=new Padding(8,5,0,0);root.Controls.Add(count,0,1);
        var split=LuxuryTheme.Columns(2);split.ColumnStyles[0].Width=67;split.ColumnStyles[1].Width=33;root.Controls.Add(split,0,2);
        var grid=DealerTable(AdminColumns(group),Array.Empty<object[]>());grid.Margin=new Padding(0,0,10,0);split.Controls.Add(grid,0,0);
        var detailScroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.White,Padding=new Padding(12),Margin=Padding.Empty};split.Controls.Add(detailScroll,1,0);

        // Use an autosized vertical panel so the actions remain reachable at small screen sizes.
        var detailFlow=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,BackColor=Color.White,FlowDirection=FlowDirection.TopDown,WrapContents=false,Margin=Padding.Empty};detailScroll.Controls.Add(detailFlow);

        AdminRecord? selected=null;bool binding=false;bool rendering=false;int detailWidth=0;
        void ShowRecord(AdminRecord? r)
        {
            if(rendering)return;rendering=true;detailFlow.SuspendLayout();
            try{selected=r;BuyerClear(detailFlow);int width=Math.Max(207,detailScroll.ClientSize.Width-31);detailWidth=detailScroll.ClientSize.Width;
            void LabelRow(string value,int height,float size,bool bold=false,Color? color=null)
            {
                var label=LightText(value,size,bold,false,color);label.Dock=DockStyle.None;label.Size=new Size(width,height);label.Margin=new Padding(0,0,0,5);label.AutoEllipsis=true;detailFlow.Controls.Add(label);
            }
            if(r==null){LabelRow("No matching records",45,15,true);return;}
            LabelRow("Record details",24,10,true,SearchMuted);LabelRow(r.Title,46,16,true);LabelRow(r.Status,27,12,true,SellerGreen);
            if(group=="Properties" && r.PropertyId>0){var p=DealerProperty(r.PropertyId);var photo=LuxuryTheme.Photo(GalleryPhoto(p,0));photo.Dock=DockStyle.None;photo.Size=new Size(width,125);photo.Margin=new Padding(0,0,0,9);detailFlow.Controls.Add(photo);}
            LabelRow(group is "Properties" or "Transactions"?DealerMoney(r.Price)+"  |  "+r.Category:r.Category,30,11,true);
            LabelRow(r.Owner,27,11,false,SearchMuted);
            var notes=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=SearchInk,Font=new Font("Segoe UI",10),Text=r.Detail.Replace("\r\n","\n").Replace("\n","\r\n"),Width=width,Height=group=="Properties"?72:100,Margin=new Padding(0,4,0,8)};detailFlow.Controls.Add(notes);
            int buttonWidth=width>=400?(width-8)/2:width;
            var actions=new FlowLayoutPanel{Width=width,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true,Margin=Padding.Empty};detailFlow.Controls.Add(actions);
            void AddAction(Button button){button.AutoSize=false;button.Size=new Size(buttonWidth,34);button.Margin=new Padding(0,0,buttonWidth==width?0:4,5);actions.Controls.Add(button);}
            foreach(var transition in AdminTransitions(group))
            {
                var pair=transition;var button=LightButton(pair.Label,()=>{
                    if(r.Status==pair.Status)return;
                    try{ApplySharedAdminChange(r,pair.Status);admin.UpdateStatus(r,pair.Status);SaveAdmin();RefreshRows(r.Id);}catch(Exception ex)when(ex is IOException or ArgumentException or UnauthorizedAccessException){MessageBox.Show(ex.Message,"Review");}
                },pair.Label is "Approve listing" or "Verify dealer" or "Mark verified" or "Resolve complaint" or "Activate" or "Publish notice");
                button.Enabled=r.Status!=pair.Status;if(!button.Enabled){button.BackColor=Color.FromArgb(232,238,233);button.ForeColor=SearchMuted;}AddAction(button);
            }
            if(r.SharedListingId==0 && group is ("Properties" or "Housing schemes" or "Announcements")){
                var edit=LightButton("Edit record",()=>EditAdminRecord(group,r));AddAction(edit);
            }
            if(r.SharedDocumentId>0){AddAction(LightButton("Open submitted file",()=>{try{var document=LocalMarketplace.Load().Documents.Single(d=>d.Id==r.SharedDocumentId);if(!File.Exists(document.FilePath))throw new FileNotFoundException("File unavailable.");System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(document.FilePath){UseShellExecute=true});}catch(Exception e){MessageBox.Show(this,e.Message,"Open document");}}));}
            if(r.PropertyId>0){var map=LightButton("Open Google Maps",()=>OpenRealMap(DealerProperty(r.PropertyId)));AddAction(map);}
            }finally{detailFlow.ResumeLayout(true);rendering=false;}
        }
        void SelectRecord()
        {
            if(binding||grid.CurrentRow==null||!grid.Columns.Contains("ID"))return;
            int id=DealerSelectedId(grid);ShowRecord(admin.Records.FirstOrDefault(r=>r.Id==id));
        }
        void RefreshRows(int keep=0)
        {
            binding=true;
            var records=FilterAdminRecords(group,search.Text.Trim(),statuses.Text).ToArray();
            var data=new DataTable();foreach(var col in AdminColumns(group))data.Columns.Add(col);foreach(var r in records)data.Rows.Add(AdminRow(r));Bind(grid,data,"ID");
            foreach(DataGridViewColumn col in grid.Columns){if(col.Name is "Property" or "Announcement" or "Email" or "Preference")col.FillWeight=160;else if(col.Name is "Status" or "Review" or "Role")col.FillWeight=90;}
            count.Text=$"{records.Length:N0} of {admin.Count(group):N0} records";
            int index=keep==0?0:Array.FindIndex(records,r=>r.Id==keep);index=Math.Max(0,index);
            if(records.Length>0 && grid.Rows.Count>index){var visible=grid.Columns.Cast<DataGridViewColumn>().First(c=>c.Visible);grid.CurrentCell=grid.Rows[index].Cells[visible.Index];}
            binding=false;ShowRecord(records.Length==0?null:records[index]);
        }
        grid.SelectionChanged+=(_,_)=>SelectRecord();grid.CellClick+=(_,_)=>SelectRecord();search.TextChanged+=(_,_)=>RefreshRows();statuses.SelectedIndexChanged+=(_,_)=>RefreshRows();
        detailScroll.Resize+=(_,_)=>{if(!rendering&&selected!=null&&detailWidth!=detailScroll.ClientSize.Width)ShowRecord(selected);};RefreshRows();
    }

    private void EditAdminRecord(string group,AdminRecord? r)
    {
        using var form=new EntryForm(r==null?"Add "+(group=="Announcements"?"announcement":"housing scheme"):"Edit "+r.Title);
        form.TextField("Title",r?.Title??"");
        if(group=="Properties")form.TextField("Price (lakh PKR)",r!.Price.ToString());
        else {
            form.TextField(group=="Announcements"?"Category":"Scheme type",r?.Category??(group=="Announcements"?"Platform notice":"Residential"));
            form.TextField(group=="Announcements"?"Audience":"City",r?.Owner??(group=="Announcements"?"All roles":"Lahore"));
        }
        form.TextField("Description",r?.Detail??"",600);
        form.ValidateEntries=()=>{form.Value("Title");form.Value("Description");if(group=="Properties"){if(form.Amount("Price (lakh PKR)")<=0)throw new ArgumentException("Enter a positive asking price.");}else{form.Value(group=="Announcements"?"Category":"Scheme type");form.Value(group=="Announcements"?"Audience":"City");}};
        form.Finish();if(form.ShowDialog(this)!=DialogResult.OK)return;
        if(r==null){r=admin.Add(group,form.Value("Title"),form.Value(group=="Announcements"?"Category":"Scheme type"),form.Value(group=="Announcements"?"Audience":"City"),group=="Announcements"?"Draft":"Active",form.Value("Description"));admin.Log("Created record",r);}
        else{r.Title=form.Value("Title");r.Detail=form.Value("Description");if(group=="Properties")r.Price=form.Amount("Price (lakh PKR)");else{r.Category=form.Value(group=="Announcements"?"Category":"Scheme type");r.Owner=form.Value(group=="Announcements"?"Audience":"City");}r.Date=DateTime.Now;admin.Log("Edited record",r);}
        SaveAdmin();ChangeAdminTab(group);
    }
}
