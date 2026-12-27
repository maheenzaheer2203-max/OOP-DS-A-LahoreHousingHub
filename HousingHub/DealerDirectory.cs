using System.Diagnostics;
using System.Text.Json;

namespace HousingHub;

// The supplied number is the Housing Hub contact desk, not a separate number for each sample dealer.
internal static class PropertyContact
{
    public static string Phone => Environment.GetEnvironmentVariable("HOUSINGHUB_CONTACT_PHONE") ?? "";
    public static string WhatsAppUrl(string message) => string.IsNullOrWhiteSpace(Phone) ? throw new InvalidOperationException("Configure HOUSINGHUB_CONTACT_PHONE first.") :
        "https://wa.me/" + Phone.TrimStart('+') + "?text=" + Uri.EscapeDataString(message);
    public static string SampleDesk(string scheme,string block) => scheme + " / " + block + " desk";
}
internal sealed class DealerCoverage
{
    public int AccountId {get;set;}
    public string Scheme {get;set;}="";
    public string Block {get;set;}="";
}
internal sealed class DealerRequest
{
    public int Id {get;set;}
    public int BuyerId {get;set;}
    public string Buyer {get;set;}="";
    public int DealerId {get;set;}
    public int PropertyId {get;set;}
    public string Location {get;set;}="";
    public string Message {get;set;}="";
    public string Reply {get;set;}="";
}
internal sealed class DealerRoutingPreferences
{
    public string FirstEmail {get;set;}="";
    public string SecondEmail {get;set;}="";
    private static string FilePath=>Path.Combine(AppMode.DataDirectory,"dealer-routing.json");
    public static DealerRoutingPreferences Load()=>File.Exists(FilePath)?JsonSerializer.Deserialize<DealerRoutingPreferences>(File.ReadAllText(FilePath))??new():new();
    public string Email(int slot)=>slot==0?FirstEmail:SecondEmail;
    public void Save(){File.WriteAllText(FilePath+".tmp",JsonSerializer.Serialize(this));File.Move(FilePath+".tmp",FilePath,true);}
}

internal sealed class DealerDirectory
{
    public List<DealerCoverage> Coverage {get;set;}=[];
    public List<DealerRequest> Requests {get;set;}=[];
    private static string FilePath => Path.Combine(AppMode.DataDirectory,"dealer-directory.json");
    public static DealerDirectory Load()=>File.Exists(FilePath)?JsonSerializer.Deserialize<DealerDirectory>(File.ReadAllText(FilePath))??new():new();
    public void Save(){File.WriteAllText(FilePath+".tmp",JsonSerializer.Serialize(this));File.Move(FilePath+".tmp",FilePath,true);}
    public static bool SameArea(DealerCoverage c,string scheme,string block)=>c.Scheme.Equals(scheme,StringComparison.OrdinalIgnoreCase)&&c.Block.Equals(block,StringComparison.OrdinalIgnoreCase);
    // Stable routing slots: the first registered dealer handles DHA/Askari;
    // the second handles the rest. Deliberate block assignments take priority.
    public static int RegionSlot(string scheme) =>
        scheme.StartsWith("DHA",StringComparison.OrdinalIgnoreCase)||scheme.StartsWith("Askari",StringComparison.OrdinalIgnoreCase)?0:1;
    public static string RegionLabel(int slot)=>slot==0?"DHA & Askari":slot==1?"Other Lahore schemes":"Manual service areas";
    private static LocalAccount[] RegisteredDealers()=>new LocalAccountStore().Accounts.Where(a=>a.Role==Role.Agency).OrderBy(a=>a.Id).ToArray();
    private static LocalAccount? RegionalDealer(LocalAccount[] dealers,int slot){var email=DealerRoutingPreferences.Load().Email(slot);return string.IsNullOrWhiteSpace(email)?dealers.ElementAtOrDefault(slot):dealers.FirstOrDefault(a=>a.Email.Equals(email,StringComparison.OrdinalIgnoreCase));}
    public static int DealerSlot(int accountId){var dealers=RegisteredDealers();for(int slot=0;slot<2;slot++)if(RegionalDealer(dealers,slot)?.Id==accountId)return slot;return -1;}
    public LocalAccount? Assigned(string scheme,string block)
    {
        if(!AppMode.Live)return null;
        var dealers=RegisteredDealers();
        var ids=Coverage.Where(c=>SameArea(c,scheme,block)).Select(c=>c.AccountId).ToHashSet();
        var explicitDealer=dealers.FirstOrDefault(a=>ids.Contains(a.Id)&&a.Active);
        if(explicitDealer!=null)return explicitDealer;
        var slot=RegionSlot(scheme);
        var regional=RegionalDealer(dealers,slot);return regional?.Active==true?regional:null;
    }
    public void AddArea(User dealer,string scheme,string block)
    {
        if(dealer.Role!=Role.Agency)throw new ArgumentException("Only property dealers can add service areas.");
        if(Coverage.Any(c=>c.AccountId==dealer.Id&&SameArea(c,scheme,block)))throw new ArgumentException("This area is already assigned to your profile.");
        if(Coverage.Any(c=>SameArea(c,scheme,block)&&RegisteredDealers().Any(a=>a.Id==c.AccountId&&a.Active)))throw new ArgumentException("An active dealer already has a manual assignment for this block.");
        Coverage.Add(new DealerCoverage{AccountId=dealer.Id,Scheme=scheme,Block=block});
    }
    public void Send(User buyer,int dealerId,int propertyId,string scheme,string block,string message)
    {
        if(buyer.Role!=Role.Buyer||(Assigned(scheme,block)?.Id??0)!=dealerId)throw new ArgumentException("Dealer coverage changed. Please retry.");
        if(string.IsNullOrWhiteSpace(message)||message.Length>1000)throw new ArgumentException("Enter a message of up to 1000 characters.");
        Requests.Add(new DealerRequest{Id=Requests.Select(r=>r.Id).DefaultIfEmpty(0).Max()+1,BuyerId=buyer.Id,Buyer=buyer.Name,DealerId=dealerId,PropertyId=propertyId,Location=scheme+" / "+block,Message=message.Trim()});
    }
    public void Reply(User dealer,int requestId,string text)
    {
        var request=Requests.SingleOrDefault(r=>r.Id==requestId&&(dealer.Role==Role.SuperAdmin?r.DealerId==0:r.DealerId==dealer.Id));
        if(dealer.Role is not (Role.Agency or Role.SuperAdmin)||request==null||string.IsNullOrWhiteSpace(text)||text.Length>1000)throw new ArgumentException("Select your inquiry and enter a reply.");
        request.Reply=text.Trim();
    }
}

internal sealed partial class MainForm
{
    private string AreaDealerName(BuyerProperty p)=>DealerDirectory.Load().Assigned(p.Scheme,p.Block)?.Name??"Housing Hub support";
    private string PropertyContactMessage(BuyerProperty p)=>
        $"Hello Lahore Housing Hub, I would like information about {(p.IsSample?"sample ":"")}listing LH-{p.Id:0000}: {p.Title}, {p.Scheme} / {p.Block}, {p.Area}, asking price {p.Price}. Please confirm current availability and the responsible dealer.";
    private void OpenWhatsApp(BuyerProperty p)
    {
        try{Process.Start(new ProcessStartInfo(PropertyContact.WhatsAppUrl(PropertyContactMessage(p))){UseShellExecute=true});}
        catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or InvalidOperationException){MessageBox.Show(this,"WhatsApp could not open from this session. Run the application normally with a browser available. The configured contact is "+PropertyContact.Phone+".","WhatsApp");}
    }
    private void CallHousingHub()
    {
        try{if(string.IsNullOrWhiteSpace(PropertyContact.Phone))throw new InvalidOperationException("Contact number not configured.");Process.Start(new ProcessStartInfo("tel:"+PropertyContact.Phone){UseShellExecute=true});}
        catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or InvalidOperationException){MessageBox.Show(this,"Your computer has no available phone-call handler. Call "+PropertyContact.Phone+" from your phone, or use WhatsApp.","Call Housing Hub");}
    }
    private void SendAreaInquiry(BuyerProperty p,string message)
    {
        var directory=DealerDirectory.Load();
        int recipient=directory.Assigned(p.Scheme,p.Block)?.Id??0;
        directory.Send(user,recipient,p.Id,p.Scheme,p.Block,message);
        directory.Save();
    }
    private void AskAssignedDealer(BuyerProperty p)
    {
        using var form=new EntryForm("Inquiry to "+AreaDealerName(p),"Send inquiry");
        form.TextField("Message",$"Please share availability for LH-{p.Id:0000} in {p.Location}.",1000);
        form.ValidateEntries=()=>form.Value("Message");form.Finish();
        if(form.ShowDialog(this)!=DialogResult.OK)return;
        try{SendAreaInquiry(p,form.Value("Message"));MessageBox.Show(this,"Inquiry sent to "+AreaDealerName(p)+". Check Messages for a reply.","Property inquiry");}catch(Exception ex) when(ex is ArgumentException or IOException or UnauthorizedAccessException){MessageBox.Show(this,ex.Message,"Property inquiry");}
    }
    private void BuildBuyerDealerDirectory(Panel host)
    {
        var root=LuxuryTheme.Rows(53,48,0,50);host.Controls.Add(root);
        var tools=DealerActions();root.Controls.Add(tools,0,0);
        var scheme=DealerCombo(new[]{"All schemes"}.Concat(BuyerInventory.Select(p=>p.Scheme).Distinct().Order()));var block=DealerCombo(new[]{"All blocks"});tools.Controls.Add(scheme);tools.Controls.Add(block);
        root.Controls.Add(LightText("Dealers are assigned by region or manual coverage. Unassigned areas go to Housing Hub support: "+PropertyContact.Phone,11,false,false,SearchMuted),0,1);
        var tableHost=LuxuryTheme.Panel(Color.White);root.Controls.Add(tableHost,0,2);var actions=DealerActions();root.Controls.Add(actions,0,3);
        DataGridView? table=null;
        BuyerProperty? Selected(){if(table==null)return null;int id=DealerSelectedId(table);return BuyerInventory.FirstOrDefault(p=>p.Id==id);}
        void Render(){
            BuyerClear(tableHost);var directory=DealerDirectory.Load();
            var groups=BuyerInventory.Where(p=>(scheme.SelectedIndex==0||p.Scheme==scheme.Text)&&(block.SelectedIndex==0||p.Block==block.Text)).GroupBy(p=>(p.Scheme,p.Block)).OrderBy(g=>g.Key.Scheme).ThenBy(g=>g.Key.Block);
            table=DealerTable(["ID","Housing scheme","Block / sector","Area dealer","Properties","Coverage"],groups.Select(g=>{var p=g.First();var assigned=directory.Assigned(p.Scheme,p.Block);return new object[]{p.Id,p.Scheme,p.Block,assigned?.Name??"Housing Hub support",g.Count(),assigned==null?"Central support":"Registered dealer"};}));tableHost.Controls.Add(table);
        }
        void SetBlocks(){block.Items.Clear();block.Items.Add("All blocks");block.Items.AddRange(BuyerInventory.Where(p=>scheme.SelectedIndex==0||p.Scheme==scheme.Text).Select(p=>p.Block).Distinct().Order().Cast<object>().ToArray());block.SelectedIndex=0;Render();}
        scheme.SelectedIndexChanged+=(_,_)=>SetBlocks();block.SelectedIndexChanged+=(_,_)=>Render();
        actions.Controls.Add(LightButton("Browse area",()=>{if(Selected() is BuyerProperty p){buyerScheme=p.Scheme;buyerType="Any type";buyerAvailability="Any status";buyerQuery=p.Block;buyerMin=buyerMax=buyerMarla=0;buyerBeds=0;ChangeBuyerTab("Explore");}},true));
        actions.Controls.Add(LightButton("WhatsApp contact desk",()=>{if(Selected() is BuyerProperty p)OpenWhatsApp(p);}));
        actions.Controls.Add(LightButton("Send area inquiry",()=>{if(Selected() is BuyerProperty p)AskAssignedDealer(p);}));
        actions.Controls.Add(LightButton("My dealer inquiries",()=>ShowBuyerDealerRequests()));
        SetBlocks();
    }
    private void ShowBuyerDealerRequests()
    {
        using var form=new Form{Text="My dealer inquiries",Size=new Size(1000,540),StartPosition=FormStartPosition.CenterParent};
        var rows=DealerDirectory.Load().Requests.Where(r=>r.BuyerId==user.Id);
        form.Controls.Add(DealerTable(["Area","Listing","Your message","Dealer reply"],rows.Select(r=>new object[]{r.Location,$"LH-{r.PropertyId:0000}",r.Message,r.Reply.Length==0?"Awaiting reply":r.Reply})));
        form.ShowDialog(this);
    }
    private void BuildDealerCoverage(Panel host)
    {
        var root=LuxuryTheme.Rows(55,45,0);host.Controls.Add(root);
        var tools=DealerActions();root.Controls.Add(tools,0,0);
        int slot=DealerDirectory.DealerSlot(user.Id);
        root.Controls.Add(LightText("Assigned region: "+DealerDirectory.RegionLabel(slot)+" | All matching blocks are routed automatically. Manual overrides are available.",11,false,false,SearchMuted),0,1);
        var directory=DealerDirectory.Load();
        var areas=BuyerInventory.GroupBy(p=>(p.Scheme,p.Block)).OrderBy(g=>g.Key.Scheme).ThenBy(g=>g.Key.Block).ToArray();
        var assigned=areas.Where(g=>directory.Assigned(g.Key.Scheme,g.Key.Block)?.Id==user.Id).ToArray();
        var table=DealerTable(["ID","Housing scheme","Block / sector","Catalogue properties","Assignment"],assigned.Select((g,i)=>new object[]{i+1,g.Key.Scheme,g.Key.Block,g.Count(),directory.Coverage.Any(c=>c.AccountId==user.Id&&DealerDirectory.SameArea(c,g.Key.Scheme,g.Key.Block))?"Manual":"Automatic region"}));
        root.Controls.Add(table,0,2);
        tools.Controls.Add(LightButton("+ Add manual service area",()=>{
            using var form=new EntryForm("Add service area","Assign area");form.Choice("Area",areas.Select((g,i)=>new Choice(g.Key.Scheme+" / "+g.Key.Block,i)));form.ValidateEntries=()=>form.Id("Area");form.Finish();if(form.ShowDialog(this)!=DialogResult.OK)return;
            var area=areas[(int)form.Selected("Area")!].Key;
            try{var d=DealerDirectory.Load();d.AddArea(user,area.Scheme,area.Block);d.Save();ChangeDealerTab("Service areas");}catch(ArgumentException ex){MessageBox.Show(this,ex.Message,"Service area");}
        },true));
        tools.Controls.Add(LightButton("Remove manual assignment",()=>{int i=DealerSelectedId(table)-1;if(i<0||i>=assigned.Length)return;var area=assigned[i].Key;var d=DealerDirectory.Load();int n=d.Coverage.RemoveAll(c=>c.AccountId==user.Id&&DealerDirectory.SameArea(c,area.Scheme,area.Block));if(n==0){MessageBox.Show(this,"This area is assigned automatically from your region.");return;}d.Save();ChangeDealerTab("Service areas");}));
    }
    private void BuildDealerRequests(Panel host)
    {
        var root=LuxuryTheme.Rows(52,0,48);host.Controls.Add(root);root.Controls.Add(LightText(user.Role==Role.SuperAdmin?"Buyer inquiries awaiting Housing Hub support":"Buyer inquiries for your assigned areas",17,true),0,0);
        var requests=DealerDirectory.Load().Requests.Where(r=>r.DealerId==(user.Role==Role.SuperAdmin?0:user.Id)).ToArray();
        var table=DealerTable(["ID","Buyer","Area","Listing","Message","Reply"],requests.Select(r=>new object[]{r.Id,r.Buyer,r.Location,$"LH-{r.PropertyId:0000}",r.Message,r.Reply}));root.Controls.Add(table,0,1);
        var actions=DealerActions();root.Controls.Add(actions,0,2);
        actions.Controls.Add(LightButton("Reply",()=>{int id=DealerSelectedId(table);if(id==0)return;using var form=new EntryForm("Reply to inquiry","Send reply");form.TextField("Reply",length:1000);form.ValidateEntries=()=>form.Value("Reply");form.Finish();if(form.ShowDialog(this)!=DialogResult.OK)return;var d=DealerDirectory.Load();d.Reply(user,id,form.Value("Reply"));d.Save();if(user.Role==Role.SuperAdmin)ChangeAdminTab("Buyer inquiries");else ChangeDealerTab("Dealer inquiries");},true));
        actions.Controls.Add(LightButton("Refresh",()=>{if(user.Role==Role.SuperAdmin)ChangeAdminTab("Buyer inquiries");else ChangeDealerTab("Dealer inquiries");}));
    }
}

