using System.Data;

namespace HousingHub;

internal sealed partial class MainForm
{
    private void BuildSellerInquiries(Panel host)
    {
        var root=LuxuryTheme.Rows(45,0);host.Controls.Add(root);root.Controls.Add(LightText($"{seller.Leads.Count(l=>l.Status=="New")} new inquiries  |  {seller.Leads.Count} total buyer messages",15,true),0,0);
        var split=LuxuryTheme.Columns(2);split.ColumnStyles[0].Width=57;split.ColumnStyles[1].Width=43;root.Controls.Add(split,0,1);
        var grid=Grid();grid.Margin=new Padding(0,0,10,0);grid.RowTemplate.Height=51;grid.MultiSelect=false;split.Controls.Add(grid,0,0);
        var data=new DataTable();foreach(var col in new[]{"ID","Buyer","Property","Status"})data.Columns.Add(col);foreach(var l in seller.Leads)data.Rows.Add(l.Id,l.Buyer,SellerTitle(l.ListingId),l.Status);Bind(grid,data);grid.Columns["ID"]!.Visible=false;
        var detail=LuxuryTheme.Rows(44,40,0,40,120,48);detail.BackColor=Color.White;detail.Padding=new Padding(14,10,12,7);split.Controls.Add(detail,1,0);
        var heading=LightText("Select an inquiry",16,true);var listing=LightText("",10,false,false,SearchMuted);var transcript=new RichTextBox{Dock=DockStyle.Fill,ReadOnly=true,BackColor=Color.White,BorderStyle=BorderStyle.FixedSingle,Font=new Font("Segoe UI",11)};var reply=new TextBox{Dock=DockStyle.Fill,Multiline=true,PlaceholderText="Write a reply...",Font=new Font("Segoe UI",11),MaxLength=1000};detail.Controls.Add(heading,0,0);detail.Controls.Add(listing,0,1);detail.Controls.Add(transcript,0,2);detail.Controls.Add(LightText("Your reply",11,true),0,3);detail.Controls.Add(reply,0,4);
        SellerLead? selected=null;
        void Display(SellerLead? lead){selected=lead;if(selected==null)return;heading.Text=selected.Buyer;listing.Text=SellerTitle(selected.ListingId)+" | "+selected.Status;transcript.Text="Buyer: "+selected.Message+(selected.Reply.Length>0?"\n\nYou: "+selected.Reply:"");reply.Text="";}
        void Select(){if(grid.CurrentRow==null)return;if(!int.TryParse(Convert.ToString(grid.CurrentRow.Cells["ID"].Value),out int id))return;Display(seller.Leads.FirstOrDefault(l=>l.Id==id));}
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(0,4,0,0)};detail.Controls.Add(buttons,0,5);
        buttons.Controls.Add(LightButton("Send reply",()=>{if(selected==null||string.IsNullOrWhiteSpace(reply.Text))return;selected.Reply=reply.Text.Trim();selected.Status="Replied";ReplyShared(selected);SaveSeller();ChangeSellerTab("Buyer inquiries");},true));
        buttons.Controls.Add(LightButton("Mark resolved",()=>{if(selected==null)return;selected.Status="Resolved";ReplyShared(selected);SaveSeller();ChangeSellerTab("Buyer inquiries");}));grid.SelectionChanged+=(_,_)=>Select();grid.CellClick+=(_,_)=>Select();Display(seller.Leads.FirstOrDefault());
    }

    private void BuildSellerDocuments(Panel host)
    {
        var root=LuxuryTheme.Rows(56,50,0);host.Controls.Add(root);
        var heading=LuxuryTheme.Columns(2);heading.ColumnStyles[0].Width=70;heading.ColumnStyles[1].Width=30;root.Controls.Add(heading,0,0);heading.Controls.Add(LightText($"{seller.Documents.Count} document records",16,true),0,0);heading.Controls.Add(LightText(AppMode.Live?"Submitted for administrator review":"Local records only • not uploaded or verified",10,false,false,SearchMuted),1,0);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,BackColor=Color.White,Padding=new Padding(7,5,5,0)};root.Controls.Add(actions,0,1);
        var property=new ComboBox{Width=360,DropDownStyle=ComboBoxStyle.DropDownList,Font=new Font("Segoe UI",11)};property.Items.AddRange(seller.Listings.Select(p=>$"LH-{p.Id:0000} | {p.Title}").Cast<object>().ToArray());if(property.Items.Count>0)property.SelectedIndex=0;actions.Controls.Add(property);
        var type=new ComboBox{Width=230,DropDownStyle=ComboBoxStyle.DropDownList,Font=new Font("Segoe UI",11)};type.Items.AddRange(new[]{"Ownership document","Site plan","Identity document","Payment clearance","Other"});type.SelectedIndex=0;actions.Controls.Add(type);
        actions.Controls.Add(LightButton("Add document",()=>{if(property.SelectedIndex<0)return;using var dialog=new OpenFileDialog{Title="Choose property document",Filter="Documents|*.pdf;*.doc;*.docx;*.jpg;*.jpeg;*.png"};if(dialog.ShowDialog(this)!=DialogResult.OK)return;try{var listing=seller.Listings[property.SelectedIndex];var document=new SellerDocument{ListingId=listing.Id,Type=type.Text,FileName=Path.GetFileName(dialog.FileName),Status="Pending review"};if(AppMode.Live)SubmitSharedDocument(listing,document,dialog.FileName);seller.Documents.Add(document);SaveSeller();ChangeSellerTab("Documents");}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){MessageBox.Show(this,ex.Message,"Document upload");}},true));
        var grid=Grid();grid.RowTemplate.Height=49;var data=new DataTable();foreach(var name in new[]{"Property","Document","File name","Status"})data.Columns.Add(name);foreach(var d in seller.Documents)data.Rows.Add(SellerTitle(d.ListingId),d.Type,d.FileName,d.Status);Bind(grid,data);root.Controls.Add(grid,0,2);
    }

    private void BuildSellerAnalytics(Panel host)
    {
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=CatalogSurface};host.Controls.Add(scroll);
        var body=LuxuryTheme.Rows(112,270,38,0);body.Dock=DockStyle.Top;body.Height=680;body.Padding=new Padding(4,3,4,3);scroll.Controls.Add(body);body.Controls.Add(SellerMetrics(),0,0);
        var charts=LuxuryTheme.Columns(2);charts.ColumnStyles[0].Width=56;charts.ColumnStyles[1].Width=44;body.Controls.Add(charts,0,1);
        var views=SellerChart("Most viewed neighborhoods",seller.Listings.GroupBy(p=>p.Scheme).Select(g=>(g.Key,g.Sum(p=>p.Views))).OrderByDescending(x=>x.Item2).Take(5).ToArray());views.Margin=new Padding(0,0,10,7);charts.Controls.Add(views,0,0);
        var statusChart=SellerChart("Listings by status",SellerStatuses.Select(s=>(s,seller.Listings.Count(p=>p.Status==s))).ToArray());statusChart.Margin=new Padding(0,0,0,7);charts.Controls.Add(statusChart,1,0);
        body.Controls.Add(LightText("Property performance",15,true),0,2);
        var grid=Grid();grid.RowTemplate.Height=34;var data=new DataTable();foreach(var name in new[]{"Property","Location","Status","Views","Inquiries","Asking price"})data.Columns.Add(name);foreach(var p in seller.Listings.OrderByDescending(p=>p.Views))data.Rows.Add(p.Title,p.Scheme,p.Status,p.Views,SellerLeadCount(p.Id),p.Price);Bind(grid,data);body.Controls.Add(grid,0,3);
    }
}
