using System.Text.Json;

namespace HousingHub;

internal sealed class SharedListing
{
    public int Id {get;set;}
    public int OwnerId {get;set;}
    public int SellerListingId {get;set;}
    public string SellerName {get;set;}="";
    public string Title {get;set;}="";
    public string Type {get;set;}="";
    public string Scheme {get;set;}="";
    public string Block {get;set;}="";
    public decimal Marla {get;set;}
    public int Beds {get;set;}
    public decimal Price {get;set;}
    public string Description {get;set;}="";
    public string Asset {get;set;}="villa";
    public string[] Photos {get;set;}=[];
    public int Views {get;set;}
    public string Status {get;set;}="Pending review";
}
internal sealed class SharedInquiry
{
    public int Id {get;set;}
    public int PropertyId {get;set;}
    public int BuyerId {get;set;}
    public string Buyer {get;set;}="";
    public string Message {get;set;}="";
    public string Reply {get;set;}="";
    public string Status {get;set;}="New";
}
internal sealed class SharedDocument
{
    public int Id {get;set;}
    public int PropertyId {get;set;}
    public int OwnerId {get;set;}
    public string Type {get;set;}="";
    public string FileName {get;set;}="";
    public string FilePath {get;set;}="";
    public string Status {get;set;}="Pending review";
}
// Shared listing submissions and inquiries connect the local workspaces.
internal sealed class LocalMarketplace
{
    public List<SharedListing> Listings {get;set;}=new();
    public List<SharedInquiry> Inquiries {get;set;}=new();
    public List<SharedDocument> Documents {get;set;}=new();
    private static string PathFor => Path.Combine(AppMode.DataDirectory,"shared-marketplace.json");
    public static LocalMarketplace Load(string? filename=null)
    {
        var path=filename??PathFor;return File.Exists(path)?JsonSerializer.Deserialize<LocalMarketplace>(File.ReadAllText(path))??new():new();
    }
    public void Save(string? filename=null)
    {
        var path=filename??PathFor;File.WriteAllText(path+".tmp",JsonSerializer.Serialize(this));File.Move(path+".tmp",path,true);
    }
    public SharedListing Submit(SharedListing listing)
    {
        if(listing.Id==0){listing.Id=Listings.Select(p=>p.Id).DefaultIfEmpty(300).Max()+1;Listings.Add(listing);}
        else {int index=Listings.FindIndex(p=>p.Id==listing.Id&&p.OwnerId==listing.OwnerId);if(index<0)throw new ArgumentException("Listing not found.");Listings[index]=listing;}
        listing.Status=listing.Status=="Archived"?"Archived":"Pending review";return listing;
    }
    public void Review(int id,string status){var listing=Listings.Single(p=>p.Id==id);listing.Status=status;}
    public void Send(int propertyId,User buyer,string text)
    {
        if(!Listings.Any(p=>p.Id==propertyId&&p.Status=="Published"))throw new ArgumentException("This listing is not currently published.");
        Inquiries.Add(new SharedInquiry{Id=Inquiries.Select(x=>x.Id).DefaultIfEmpty(0).Max()+1,PropertyId=propertyId,BuyerId=buyer.Id,Buyer=buyer.Name,Message=text});
    }
}

internal sealed partial class MainForm
{
    private BuyerProperty ToBuyerProperty(SharedListing listing)
    {
        var near=SeedInventory.FirstOrDefault(p=>p.Scheme==listing.Scheme)??SeedInventory[0];
        return new BuyerProperty(listing.Id,listing.Title,listing.Type,listing.Scheme,listing.Block,listing.Marla,listing.Beds,listing.Price,listing.Asset,AppMode.Live?"Listed for sale":"Possession available",listing.SellerName,listing.Description,near.X,near.Y){Photos=listing.Photos};
    }
    private void LoadSharedCatalogue()
    {
        try{var shared=LocalMarketplace.Load();BuyerInventory=SeedInventory.Concat(shared.Listings.Where(p=>p.Status=="Published").Select(ToBuyerProperty)).ToArray();}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){BuyerInventory=SeedInventory;}
    }
    private void SubmitSellerListing(SellerListing listing)
    {
        var shared=LocalMarketplace.Load();var item=new SharedListing{Id=listing.SharedId,OwnerId=user.Id,SellerListingId=listing.Id,SellerName=user.Id==0?"Demo seller":user.Name,Title=listing.Title,Type=listing.Type,Scheme=listing.Scheme,Block=listing.Block,Marla=listing.Marla,Beds=listing.Beds,Price=listing.Lac,Asset=listing.Asset,Description=listing.Description,Status=listing.Status};
        item.Views=shared.Listings.FirstOrDefault(p=>p.Id==item.Id)?.Views??0;shared.Submit(item);if(AppMode.Live){string media=Path.Combine(AppMode.DataDirectory,"listing-media",item.Id.ToString());Directory.CreateDirectory(media);var photos=new List<string>();foreach(string original in listing.Photos.Take(6)){if(!File.Exists(original))continue;string destination=Path.Combine(media,Guid.NewGuid().ToString("N")+Path.GetExtension(original));if(Path.GetFullPath(original).StartsWith(Path.GetFullPath(media)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))destination=original;else File.Copy(original,destination);photos.Add(destination);}item.Photos=photos.ToArray();listing.Photos=item.Photos;}else item.Photos=listing.Photos;shared.Save();listing.SharedId=item.Id;listing.Status=item.Status;
    }
    private void SyncSellerMarketplace()
    {
        try{
            var shared=LocalMarketplace.Load();foreach(var p in seller.Listings.Where(p=>p.SharedId>0)){
                var item=shared.Listings.FirstOrDefault(x=>x.Id==p.SharedId&&x.OwnerId==user.Id);if(item==null)continue;
                p.Status=item.Status=="Published"?"Active":item.Status;p.Title=item.Title;p.Lac=item.Price;p.Views=item.Views;foreach(var document in seller.Documents.Where(d=>d.SharedDocumentId>0&&d.ListingId==p.Id)){var linked=shared.Documents.FirstOrDefault(x=>x.Id==document.SharedDocumentId);if(linked!=null)document.Status=linked.Status;}
                foreach(var inquiry in shared.Inquiries.Where(x=>x.PropertyId==item.Id)){
                    var lead=seller.Leads.FirstOrDefault(x=>x.SharedInquiryId==inquiry.Id);
                    if(lead==null){lead=new SellerLead{Id=seller.Leads.Select(x=>x.Id).DefaultIfEmpty(0).Max()+1,ListingId=p.Id,SharedInquiryId=inquiry.Id};seller.Leads.Add(lead);}
                    lead.Buyer=inquiry.Buyer;lead.Message=inquiry.Message;lead.Reply=inquiry.Reply;lead.Status=inquiry.Status;
                }
            }
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){status.Text="Shared marketplace could not be loaded.";}
    }
    private void ReplyShared(SellerLead lead)
    {
        if(lead.SharedInquiryId==0)return;var shared=LocalMarketplace.Load();var inquiry=shared.Inquiries.FirstOrDefault(x=>x.Id==lead.SharedInquiryId&&shared.Listings.Any(p=>p.Id==x.PropertyId&&p.OwnerId==user.Id));if(inquiry==null)return;inquiry.Reply=lead.Reply;inquiry.Status=lead.Status;shared.Save();
    }
    private void SubmitSharedDocument(SellerListing property,SellerDocument document,string source){if(property.SharedId==0)throw new ArgumentException("Submit the listing before adding documents.");var market=LocalMarketplace.Load();if(!market.Listings.Any(x=>x.Id==property.SharedId&&x.OwnerId==user.Id))throw new ArgumentException("Listing not found.");var folder=Path.Combine(AppMode.DataDirectory,"document-files");Directory.CreateDirectory(folder);string destination=Path.Combine(folder,Guid.NewGuid().ToString("N")+Path.GetExtension(source));File.Copy(source,destination);var record=new SharedDocument{Id=market.Documents.Select(x=>x.Id).DefaultIfEmpty(0).Max()+1,PropertyId=property.SharedId,OwnerId=user.Id,Type=document.Type,FileName=document.FileName,FilePath=destination};market.Documents.Add(record);market.Save();document.SharedDocumentId=record.Id;}
    private void SyncAdminMarketplace()
    {
        try{
            var shared=LocalMarketplace.Load();foreach(var item in shared.Listings){
                var r=admin.In("Properties").FirstOrDefault(r=>r.SharedListingId==item.Id);
                if(r==null){r=admin.Add("Properties",item.Title,item.Type,item.Scheme,item.Status,item.Description,item.Id,item.Price);r.SharedListingId=item.Id;}
                r.Status=item.Status;r.Title=item.Title;r.Price=item.Price;r.Owner=item.Scheme;r.Category=item.Type;r.Detail=$"LH-{item.Id:0000} | {item.Scheme} / {item.Block} | Submitted by {item.SellerName}\r\n{item.Description}";
            }
            if(AppMode.Live)foreach(var document in shared.Documents){var listing=shared.Listings.FirstOrDefault(x=>x.Id==document.PropertyId);if(listing==null)continue;var record=admin.In("Documents").FirstOrDefault(r=>r.SharedDocumentId==document.Id);if(record==null){record=admin.Add("Documents",document.Type,listing.Title,listing.Scheme,document.Status,document.FileName,listing.Id);record.SharedDocumentId=document.Id;}record.Status=document.Status;record.Detail=document.FileName;}
            // The admin can review both sample and newly submitted properties.
            BuyerInventory=SeedInventory.Concat(shared.Listings.Select(ToBuyerProperty)).ToArray();
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){status.Text="Shared marketplace could not be loaded.";}
    }
    private void SyncAdminAccounts()
    {
        if(user.Id==0)return;
        try{var store=new LocalAccountStore();foreach(var a in store.Accounts.Where(a=>a.Role!=Role.SuperAdmin)){
            var r=admin.In("Users").FirstOrDefault(r=>r.AccountId==a.Id);
            if(r==null){r=admin.Add("Users",a.Name,LocalAccountStore.RoleName(a.Role),a.Email,a.Active?"Active":"Suspended","Registered account.");r.AccountId=a.Id;}
            r.Status=a.Active?"Active":"Suspended";r.Title=a.Name;r.Owner=a.Email;r.Category=LocalAccountStore.RoleName(a.Role);if(AppMode.Live&&a.Role==Role.Agency&&!admin.In("Dealer verification").Any(x=>x.Owner==a.Email))admin.Add("Dealer verification",a.Name,"Dealer registration",a.Email,"Pending review","Review the registered dealer identity and business information. Email verification is not business certification.");
        }}catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){status.Text="Local accounts could not be loaded.";}
    }
    private void ApplySharedAdminChange(AdminRecord r,string next)
    {
        if(r.AccountId>0)new LocalAccountStore().SetActive(r.AccountId,next=="Active");
        if(r.SharedListingId>0){var shared=LocalMarketplace.Load();shared.Review(r.SharedListingId,next);shared.Save();}if(r.SharedDocumentId>0){var shared=LocalMarketplace.Load();shared.Documents.Single(x=>x.Id==r.SharedDocumentId).Status=next;shared.Save();}
    }
}
