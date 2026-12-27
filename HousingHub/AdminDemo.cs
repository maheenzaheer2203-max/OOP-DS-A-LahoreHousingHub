using System.Text.Json;

namespace HousingHub;

// A small local model shared by admin management screens. No database is required for the demo.
internal sealed class AdminRecord
{
    public int Id { get; set; }
    public string Group { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Status { get; set; } = "";
    public string Detail { get; set; } = "";
    public int PropertyId { get; set; }
    public int AccountId { get; set; }
    public int SharedListingId { get; set; }
    public int SharedDocumentId { get; set; }
    public decimal Price { get; set; } // Lakh PKR
    public DateTime Date { get; set; } = DateTime.Now;
}

internal sealed class AdminDemo
{
    public List<AdminRecord> Records { get; set; } = new();
    public List<AdminRecord> Activity { get; set; } = new();
    public IEnumerable<AdminRecord> In(string group) => Records.Where(r => r.Group == group);
    public int Count(string group, string? status = null) => In(group).Count(r => status == null || r.Status == status);
    public AdminRecord Add(string group, string title, string category, string owner, string status, string detail, int propertyId = 0, decimal price = 0)
    {
        var record = new AdminRecord { Id = Records.Count == 0 ? 1 : Records.Max(r => r.Id) + 1, Group = group, Title = title, Category = category, Owner = owner, Status = status, Detail = detail, PropertyId = propertyId, Price = price };
        Records.Add(record);
        return record;
    }
    public void Log(string action, AdminRecord record)
    {
        Activity.Insert(0, new AdminRecord { Id = Activity.Count == 0 ? 1 : Activity.Max(r => r.Id) + 1, Group = record.Group, Title = action, Owner = AppMode.Live ? "Administrator" : "Demo admin", Category = record.Title, Status = "Recorded", Detail = record.Status, Date = DateTime.Now });
    }
    public void UpdateStatus(AdminRecord record, string next)
    {
        if (record.Status == next) return;
        string previous = record.Status;
        record.Status = next;
        record.Date = DateTime.Now;
        Log(previous + " → " + next, record);
    }
    public string Serialize() => JsonSerializer.Serialize(this);
    public static AdminDemo? Read(string path) => File.Exists(path) ? JsonSerializer.Deserialize<AdminDemo>(File.ReadAllText(path)) : null;
}

internal sealed partial class MainForm
{
    private AdminDemo admin = new();
    private string AdminPath => Path.Combine(AppMode.DataDirectory,AppMode.Live?"admin-state.json":user.Id==0?"admin-preview-state.json":"admin-account-state.json");
    private void LoadAdmin()
    {
        try { var saved = AdminDemo.Read(AdminPath); if (saved != null) { admin = saved; SyncAdminMarketplace();SyncAdminAccounts();return; } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        if(AppMode.Live){SyncAdminMarketplace();SyncAdminAccounts();return;}
        string[] first = ["Ahmed", "Sara", "Hassan", "Ayesha", "Usman", "Zain", "Hira", "Bilal", "Mariam", "Hamza", "Sana", "Ali"];
        string[] last = ["Raza", "Khan", "Malik", "Siddiqui", "Mir", "Sheikh", "Akram", "Nadeem"];
        for(int i = 0; i < 96; i++)
        {
            string role = i < 64 ? "Buyer" : i < 84 ? "Seller" : "Dealer";
            var r = admin.Add("Users", first[i%first.Length] + " " + last[i/first.Length], role, $"demo.user{i+1:000}@example.test", i%17==0 ? "Suspended" : "Active", "Fictional account for the classroom demo.");
            r.Date = DateTime.Today.AddDays(-i%30);
        }
        foreach (var p in BuyerInventory)
        {
            string state = p.Id%13==0 ? "Archived" : p.Id%11==0 ? "Pending review" : p.Id%29==0 ? "Rejected" : "Published";
            admin.Add("Properties", p.Title, p.Type, p.Scheme, state, $"LH-{p.Id:0000} | {p.Location} | {p.Area}\nReference listing; ownership and prices are not verified.", p.Id, p.Lac);
        }
        var dealers = BuyerInventory.Select(p => p.Dealer).Distinct().Take(12).ToArray();
        for(int i=0;i<dealers.Length;i++) admin.Add("Dealer verification",dealers[i],"Agency registration", "DEMO-AGENCY-"+(i+1).ToString("000"),i%3==0?"Pending review":i%5==0?"Rejected":"Verified", "Sample agency registration and identity checklist. No real identity document.");
        foreach (var g in BuyerInventory.GroupBy(p=>p.Scheme).OrderBy(g=>g.Key))
            admin.Add("Housing schemes",g.Key,"Residential / mixed use","Lahore","Active", "Sample directory blocks: " + string.Join(", ",g.Select(p=>p.Block).Distinct()) + ". No official approval status is asserted.");
        string[] kinds=["Ownership record","Site plan","Payment clearance","NOC / approval"];
        for(int i=0;i<20;i++) { var p=BuyerInventory[i]; admin.Add("Documents",kinds[i%4],p.Title,p.Scheme,i%4==0?"Verified":i%7==0?"Rejected":"Pending review",$"DEMO-DOC-{i+1:000} | {p.Location}\nMetadata only, not a legal verification.",p.Id); }
        string[] issues=["Incorrect listing details","Duplicate listing","Price discrepancy","Unresponsive representative","Suspected misleading photograph","Document clarification"];
        for(int i=0;i<14;i++) { var p=BuyerInventory[i]; admin.Add("Complaints",issues[i%6],p.Scheme,first[i%12]+" "+last[i%8],i%5==0?"Resolved":i%3==0?"Investigating":"Open",$"Sample complaint #{i+1:000} regarding LH-{p.Id:0000}. Review the listing and record a decision.",p.Id); }
        string[] stages=["Completed","Negotiation","Viewing","Reserved","New lead"];
        for(int i=0;i<24;i++) { var p=BuyerInventory[i]; admin.Add("Transactions",p.Title,stages[i%5],first[i%12]+" "+last[i%8],i%7==0?"Flagged":"Normal",$"DEMO-DEAL-{i+1:000} | {p.Scheme}\nIllustrative transaction record only.",p.Id,decimal.Round(p.Lac*.96m,2)); }
        admin.Add("Announcements","Welcome to Lahore Housing Hub","Platform notice","All roles","Published","Explore the reference catalogue, shortlist listings and use your role dashboard.");
        admin.Add("Announcements","Property listing review checklist","Safety notice","Sellers & dealers","Published","Check ownership information and listing descriptions before submitting for review.");
        admin.Add("Announcements","Scheduled catalogue maintenance","Platform notice","All roles","Draft","Sample maintenance message. Edit and publish when ready.");
        admin.Add("Settings","Require listing approval","Moderation","Platform","Enabled","Demo preference; records the admin choice but is not a production access control.");
        admin.Add("Settings","Require dealer review","Moderation","Platform","Enabled","Demo preference for agency review.");
        admin.Add("Settings","Show development announcements","Content","Platform","Enabled","Demo visibility preference.");
        admin.Add("Settings","Allow new registrations","Accounts","Platform","Enabled","Demo account preference; does not control production sign-in.");
        foreach(var group in new[]{"Users","Properties","Dealer verification","Documents","Complaints"}) admin.Log("Demo record created",admin.In(group).First());
        SyncAdminMarketplace();SyncAdminAccounts();
    }
    private void SaveAdmin()
    {
        try { File.WriteAllText(AdminPath, admin.Serialize()); }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException) { status.Text="Admin preview changes could not be saved."; }
    }
}
