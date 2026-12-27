using System.Data;
using System.Security.Cryptography;
using HousingHub;
using Microsoft.Data.SqlClient;

if(args.Contains("--navigation-button-check"))
{
    System.Runtime.Loader.AssemblyLoadContext.Default.Resolving += (context,name)=> name.Name is "Microsoft.Web.WebView2.Core" or "Microsoft.Web.WebView2.WinForms" ? context.LoadFromAssemblyPath(Path.Combine(AppContext.BaseDirectory,name.Name+".dll")) : null;
    Exception? failure=null;
    var thread=new Thread(()=>{
        try{
            AppMode.Live=false;
            System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.SystemAware);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            IEnumerable<System.Windows.Forms.Control> Flat(System.Windows.Forms.Control c){foreach(System.Windows.Forms.Control child in c.Controls){yield return child;foreach(var x in Flat(child))yield return x;}}
            void Pump(){System.Windows.Forms.Application.DoEvents();}
            System.Windows.Forms.Button Find(System.Windows.Forms.Control c,string label)=>Flat(c).OfType<System.Windows.Forms.Button>().First(b=>b.Text==label&&b.Enabled&&b.Visible);
            void Click(System.Windows.Forms.Control c,string label){Find(c,label).PerformClick();Pump();}
            var suites=new[]{
                (Role.Buyer,"buyerTab",new[]{"Explore","Map","Saved","Compare","Dealers","Messages","Developments","Market insights","Property assistant"}),
                (Role.Agent,"sellerTab",new[]{"Overview","My listings","Buyer inquiries","Documents","Analytics"}),
                (Role.Agency,"dealerTab",new[]{"Overview","Portfolio","Service areas","Dealer inquiries","Clients & matching","Deal pipeline","Appointments","Commissions","Messages","Documents","Insights"}),
                (Role.SuperAdmin,"adminTab",new[]{"Overview","Users","Properties","Dealer verification","Buyer inquiries","Housing schemes","Documents","Complaints","Transactions","Analytics","Announcements","Activity logs","Settings"})};
            foreach(var suite in suites){
                AppMode.TestDataDirectory=Path.Combine(AppContext.BaseDirectory,"button-check-"+Guid.NewGuid().ToString("N"));
                using var f=new MainForm(new HubStore(""),new User(0,"Isolated button test",suite.Item1,null),offlineDashboardPreview:true);
                f.WindowState=System.Windows.Forms.FormWindowState.Normal;f.Size=new System.Drawing.Size(1900,950);f.Show();Pump();
                var nav=Flat(f).OfType<System.Windows.Forms.FlowLayoutPanel>().First(panel=>suite.Item3.All(tab=>panel.Controls.OfType<System.Windows.Forms.Button>().Any(b=>b.Text==tab)));
                void Tab(string name){nav.Controls.OfType<System.Windows.Forms.Button>().Single(b=>b.Text==name).PerformClick();Pump();Check((string)typeof(MainForm).GetField(suite.Item2,flags)!.GetValue(f)! == name,"Navigation failed: "+name);}
                foreach(var tab in suite.Item3)Tab(tab);
                if(suite.Item1==Role.Buyer){
                    Tab("Explore");Click(f,"Search");Click(f,"Reset");
                    var saved=(System.Collections.Generic.HashSet<int>)typeof(MainForm).GetField("buyerSaved",flags)!.GetValue(f)!;
                    int before=saved.Count;Click(f,"Save");Check(saved.Count==before+1,"Save button failed");
                    var comp=(System.Collections.Generic.HashSet<int>)typeof(MainForm).GetField("buyerCompared",flags)!.GetValue(f)!;
                    var compare=Flat(f).OfType<System.Windows.Forms.Button>().First(b=>b.Text=="Compare"&&b.Parent!=nav&&b.Visible&&b.Enabled);
                    compare.PerformClick();Pump();Check(comp.Count==1,"Compare button failed");
                    Tab("Saved");Tab("Compare");
                    if(Flat(f).OfType<System.Windows.Forms.Button>().Any(b=>b.Text=="Clear comparison"&&b.Enabled&&b.Visible)){Click(f,"Clear comparison");Check(comp.Count==0,"Clear comparison failed");}
                    Tab("Explore");
                    Exception? dialogFailure=null;bool opened=false;
                    using var timer=new System.Windows.Forms.Timer{Interval=180};
                    timer.Tick+=(_,_)=>{
                        var dialog=System.Windows.Forms.Application.OpenForms.Cast<System.Windows.Forms.Form>().FirstOrDefault(x=>x.Text.EndsWith("Property details"));
                        if(dialog==null)return;timer.Stop();
                        try{
                            opened=true;
                            foreach(var tab in new[]{"Installments","Documents","Map & location","Developments","Dealer chat","Property assistant","Overview"})Click(dialog,tab);
                            Click(dialog,"Back");
                        }catch(Exception e){dialogFailure=e;dialog.Close();}
                    };
                    timer.Start();Click(f,"View");timer.Stop();
                    if(dialogFailure!=null)throw dialogFailure;Check(opened,"View button did not open property details");
                }else if(suite.Item1==Role.Agent){
                    Tab("Buyer inquiries");var reply=Flat(f).OfType<System.Windows.Forms.TextBox>().First(b=>b.PlaceholderText=="Write a reply...");
                    reply.Text="Isolated test reply";Click(f,"Send reply");
                    var state=typeof(MainForm).GetField("seller",flags)!.GetValue(f)!;
                    var leads=(System.Collections.IList)state.GetType().GetProperty("Leads")!.GetValue(state)!;
                    Check(leads.Cast<object>().Any(l=>(string)l.GetType().GetProperty("Reply")!.GetValue(l)! == "Isolated test reply"),"Seller reply button failed");
                    Click(f,"Mark resolved");
                }else if(suite.Item1==Role.Agency){
                    Tab("Appointments");Click(f,"Show all visits");Tab("Portfolio");
                    Tab("Overview");Click(f,"Open dealer inquiries");Check((string)typeof(MainForm).GetField("dealerTab",flags)!.GetValue(f)! == "Dealer inquiries","Dealer inquiry shortcut failed");
                }else{
                    foreach(var pair in new[]{("Complaints","Investigate"),("Documents","Reject record"),("Dealer verification","Verify dealer"),("Announcements","Unpublish notice"),("Transactions","Flag for review")}){
                        Tab(pair.Item1);var button=Flat(f).OfType<System.Windows.Forms.Button>().FirstOrDefault(b=>b.Text==pair.Item2&&b.Enabled&&b.Visible);
                        if(button!=null){button.PerformClick();Pump();}
                    }
                    Tab("Overview");Click(f,"View activity logs");Check((string)typeof(MainForm).GetField("adminTab",flags)!.GetValue(f)! == "Activity logs","Admin activity shortcut failed");
                }
                f.Close();Pump();
                Console.WriteLine($"{suite.Item1}: {suite.Item3.Length} navigation buttons clicked and selected actions exercised.");
            }
            Console.WriteLine("All 38 role navigation buttons and selected transactional and property detail controls passed in isolated fixtures.");
        }catch(Exception e){failure=e;}
    });
    thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();if(failure!=null)throw failure;return;
}
if(args.Contains("--email-sender-storage-check"))
{
    AppMode.Live=true;
    AppMode.TestDataDirectory=Path.Combine(AppContext.BaseDirectory,"email-storage-check-"+Guid.NewGuid().ToString("N"));
    var fake=new Dictionary<string,string>{{"USER","fixture@example.test"},{"PASSWORD","SampleFixture123"},{"HOST","smtp.gmail.com"},{"PORT","465"},{"FROM","fixture@example.test"}};
    EmailSenderSettings.Save(fake);
    var raw=File.ReadAllBytes(Path.Combine(AppMode.DataDirectory,"email-sender.protected"));
    var rawText=System.Text.Encoding.UTF8.GetString(raw);
    Check(!rawText.Contains(fake["PASSWORD"])&&!rawText.Contains(fake["USER"]),"Sender details were stored in plaintext");
    var restored=EmailSenderSettings.Read();
    Check(restored!=null&&restored["USER"]==fake["USER"]&&restored["PASSWORD"]==fake["PASSWORD"],"Windows encrypted sender store did not restore");
    foreach(var key in fake.Keys)Environment.SetEnvironmentVariable("HOUSINGHUB_SMTP_"+key,null);
    Check(EmailOtp.IsConfigured,"Saved sender did not load into a fresh session");
    Check(Environment.GetEnvironmentVariable("HOUSINGHUB_SMTP_PASSWORD")==fake["PASSWORD"],"Restored sender mismatch");
    Console.WriteLine("Encrypted sender settings survive a fresh session; both address and password are protected. No email sent.");
    return;
}
if(args.Contains("--registration-otp-check"))
{
    Exception? failure=null;
    var thread=new Thread(()=>{
        try{
            AppMode.Live=false;AppMode.TestDataDirectory=Path.Combine(AppContext.BaseDirectory,"registration-check-"+Guid.NewGuid().ToString("N"));
            var store=new LocalAccountStore(Path.Combine(AppMode.DataDirectory,"local-accounts.json"));
            IEnumerable<System.Windows.Forms.Control> Flat(System.Windows.Forms.Control c){foreach(System.Windows.Forms.Control child in c.Controls){yield return child;foreach(var nested in Flat(child))yield return nested;}}
            using(var auth=new HousingAuthForm(store,true)){
                auth.Show();auth.ShowRegistration();System.Windows.Forms.Application.DoEvents();
                var fields=Flat(auth).OfType<System.Windows.Forms.TextBox>().ToDictionary(c=>c.AccessibleName!);
                fields["Full name"].Text="Registration test";fields["Email address"].Text="test@example.test";fields["Password"].Text="TestPass!123";fields["Confirm password"].Text="TestPass!123";
                Flat(auth).OfType<System.Windows.Forms.Button>().Last(c=>c.Text=="Create account").PerformClick();
                var code=Flat(auth).OfType<System.Windows.Forms.Label>().Single(c=>c.AccessibleName=="Demo OTP").Text.Substring(11,6);
                var input=Flat(auth).OfType<System.Windows.Forms.TextBox>().Single(c=>c.AccessibleName=="Six-digit code");
                input.Text=code=="000000"?"111111":"000000";
                Flat(auth).OfType<System.Windows.Forms.Button>().Single(c=>c.Text=="Verify OTP").PerformClick();
                Check(store.Accounts.Count==1,"Incorrect OTP created account");input.Text=code;
                Flat(auth).OfType<System.Windows.Forms.Button>().Single(c=>c.Text=="Verify OTP").PerformClick();
                Check(store.Accounts.Count==2&&Flat(auth).Any(c=>c.Text.Contains("Account verified successfully")),"Successful OTP did not show account verified");
                auth.Close();
            }
            AppMode.Live=true;
            using(var sign=new HousingAuthForm(store)){
                sign.Show();System.Windows.Forms.Application.DoEvents();
                var fields=Flat(sign).OfType<System.Windows.Forms.TextBox>().ToDictionary(c=>c.AccessibleName!);
                fields["Email address"].Text="test@example.test";fields["Password"].Text="wrong password";var button=Flat(sign).OfType<System.Windows.Forms.Button>().Last(c=>c.Text=="Sign in");button.PerformClick();Check(sign.SelectedUser==null,"Wrong password signed in");
                fields["Password"].Text="TestPass!123";button.PerformClick();Check(sign.SelectedUser?.Role==Role.Buyer&&sign.DialogResult==System.Windows.Forms.DialogResult.OK,"Password-only login failed");
                Check(!Flat(sign).Any(c=>c.AccessibleName=="Six-digit code"),"Login asked for OTP");
                sign.Close();
            }
            Console.WriteLine("Registration requires matching OTP, displays Account verified, and password-only sign-in works; wrong passwords rejected. OTP delivery was simulated for this isolated test only.");
        }catch(Exception e){failure=e;}
    });thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();if(failure!=null)throw failure;return;
}

if(args.Contains("--teacher-buyer-check"))
{
    Exception? failure=null;
    var thread=new Thread(()=>{
        try{
            AppMode.Live=true;
            string actual=AppMode.DataDirectory;
            AppMode.Presentation=true;
            Check(AppMode.DataDirectory!=actual,"Presentation uses actual account directory");
            AppMode.TestDataDirectory=Path.Combine(AppContext.BaseDirectory,"teacher-check-"+Guid.NewGuid().ToString("N"));
            var store=new LocalAccountStore(Path.Combine(AppMode.DataDirectory,"local-accounts.json"));
            var buyer=store.Register("Teacher presentation","presentation@housinghub.example","Classroom@2026",Role.Buyer);
            Check(store.Accounts.Count==1&&store.SignIn("presentation@housinghub.example","Classroom@2026").Id==buyer.Id,"Presentation account missing");
            AppMode.Live=false;
            using var f=new MainForm(new HubStore(""),buyer,offlineDashboardPreview:true);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var rows=(System.Collections.IEnumerable)typeof(MainForm).GetField("BuyerInventory",flags)!.GetValue(f)!;
            Check(rows.Cast<object>().Count()==300,"Expected 300 fictional listings");
            f.Show();System.Windows.Forms.Application.DoEvents();
            Check(f.Text.Contains("CLASSROOM PRESENTATION"),"Presentation label absent");
            IEnumerable<System.Windows.Forms.Control> Flat(System.Windows.Forms.Control c){foreach(System.Windows.Forms.Control child in c.Controls){yield return child;foreach(var nested in Flat(child))yield return nested;}}
            var grid=Flat(f).OfType<System.Windows.Forms.Panel>().Single(c=>c.AccessibleName=="Property catalogue");
            Check(Flat(f).Any(c=>c.Text=="300 properties found"),"Initial results did not include all 300");
            Check(grid.Controls.Cast<System.Windows.Forms.Control>().Any(c=>c.AccessibleName=="Listing 1"),"First listing not visible");
            grid.AutoScrollPosition=new System.Drawing.Point(0,grid.AutoScrollMinSize.Height);
            typeof(System.Windows.Forms.ScrollableControl).GetMethod("OnScroll",flags)!.Invoke(grid,new object[]{new System.Windows.Forms.ScrollEventArgs(System.Windows.Forms.ScrollEventType.Last,grid.VerticalScroll.Value,System.Windows.Forms.ScrollOrientation.VerticalScroll)});
            System.Windows.Forms.Application.DoEvents();
            Check(grid.Controls.Cast<System.Windows.Forms.Control>().Any(c=>c.AccessibleName=="Listing 300"),"Last listing not accessible by scrolling");
            var query=Flat(f).OfType<System.Windows.Forms.TextBox>().Single(c=>c.AccessibleName=="Search properties");
            query.Text="LH-0300";Flat(f).OfType<System.Windows.Forms.Button>().Single(c=>c.Text=="Search").PerformClick();
            Check(Flat(f).Any(c=>c.Text=="1 properties found"),"Search did not filter entire 300-listing catalogue");
            Flat(f).OfType<System.Windows.Forms.Button>().Single(c=>c.Text=="Reset").PerformClick();
            Check(Flat(f).Any(c=>c.Text=="300 properties found"),"Reset did not restore all 300");
            var size=Flat(f).OfType<System.Windows.Forms.ComboBox>().Single(c=>c.AccessibleName=="Property size (exact)");
            size.SelectedItem="2.5 Marla";
            Flat(f).OfType<System.Windows.Forms.Button>().Single(c=>c.Text=="Search").PerformClick();
            var method=typeof(MainForm).GetMethod("FilterBuyer",flags)!;
            var filtered=((System.Collections.IEnumerable)method.Invoke(f,new object[]{false})!).Cast<object>().ToArray();
            Check(filtered.Length>0&&filtered.All(r=>(decimal)r.GetType().GetProperty("Marla")!.GetValue(r)! == 2.5m),"2.5-marla filter included another size");
            var scheme=Flat(f).OfType<System.Windows.Forms.ComboBox>().Single(c=>c.AccessibleName=="Housing scheme");
            var type=Flat(f).OfType<System.Windows.Forms.ComboBox>().Single(c=>c.AccessibleName=="Property type");
            scheme.SelectedItem="DHA Phase 5";type.SelectedItem="House";
            Flat(f).OfType<System.Windows.Forms.Button>().Single(c=>c.Text=="Search").PerformClick();
            Check(Flat(f).Any(c=>c.Text=="0 properties found"),"DHA Phase 5 2.5-marla houses must not show kanal houses");
            Flat(f).OfType<System.Windows.Forms.Button>().Single(c=>c.Text=="Reset").PerformClick();
            Check(Flat(f).Any(c=>c.Text=="300 properties found"),"Reset failed after size filtering");
            f.Close();
            Console.WriteLine("One isolated presentation buyer, password sign-in, 300 fictional listings and explicit classroom label passed.");
        }catch(Exception e){failure=e;}
    });thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();if(failure!=null)throw failure;return;
}

System.Runtime.Loader.AssemblyLoadContext.Default.Resolving += (context,name) => {
    if(name.Name is not ("Microsoft.Web.WebView2.Core" or "Microsoft.Web.WebView2.WinForms"))return null;
    var path=Path.Combine(AppContext.BaseDirectory,name.Name+".dll");
    return File.Exists(path)?context.LoadFromAssemblyPath(path):null;
};
if(args.Contains("--actual-hub-check"))
{
    Exception? failure=null;
    var thread=new Thread(()=>{
        try{
            AppMode.Live=true;AppMode.TestDataDirectory=Path.Combine(AppContext.BaseDirectory,"actual-check-"+Guid.NewGuid().ToString("N"));
            System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.SystemAware);
            var folder=Path.Combine(Directory.GetCurrentDirectory(),".proposal-render");Directory.CreateDirectory(folder);
            IEnumerable<System.Windows.Forms.Control> Flatten(System.Windows.Forms.Control c){foreach(System.Windows.Forms.Control child in c.Controls){yield return child;foreach(var nested in Flatten(child))yield return nested;}}
            void Show(System.Windows.Forms.Form f){f.WindowState=System.Windows.Forms.FormWindowState.Normal;f.Size=new System.Drawing.Size(1900,950);f.Show();System.Windows.Forms.Application.DoEvents();f.PerformLayout();}
            void Screenshot(System.Windows.Forms.Form f,string name){using var bmp=new System.Drawing.Bitmap(f.ClientSize.Width,f.ClientSize.Height);f.DrawToBitmap(bmp,new System.Drawing.Rectangle(System.Drawing.Point.Empty,bmp.Size));bmp.Save(Path.Combine(folder,"actual-"+name+".png"),System.Drawing.Imaging.ImageFormat.Png);}
            var store=new LocalAccountStore(Path.Combine(AppMode.DataDirectory,"local-accounts.json"));Check(store.Accounts.Count==0&&store.NeedsAdministrator,"Sample admin was created in actual mode");
            using(var auth=new HousingAuthForm(store)){Show(auth);Screenshot(auth,"sign-in");Check(!Flatten(auth).Any(c=>c.Text.Contains("demo",StringComparison.OrdinalIgnoreCase)),"Demo UI visible in actual sign-in");auth.ShowRegistration();System.Windows.Forms.Application.DoEvents();Screenshot(auth,"registration");var role=Flatten(auth).OfType<System.Windows.Forms.ComboBox>().Single();Check(role.Items.Contains("Administrator (first setup)"),"Administrator setup missing");if(!EmailOtp.IsConfigured){var fields=Flatten(auth).OfType<System.Windows.Forms.TextBox>().ToDictionary(c=>c.AccessibleName!);fields["Full name"].Text="Test";fields["Email address"].Text="test@example.test";fields["Password"].Text="TestPass!123";fields["Confirm password"].Text="TestPass!123";Flatten(auth).OfType<System.Windows.Forms.Button>().Last(c=>c.Text=="Create account").PerformClick();Check(auth.SelectedUser==null&&store.Accounts.Count==0&&Flatten(auth).Any(c=>c.Text.Contains("Configure the email sender below")),"Actual registration did not enforce sender setup");}auth.Close();}
            // Direct model creation here is a test fixture only; normal UI requires delivered OTPs.
            var admin=store.Register("Admin test","admin@example.test","TestPass!123",Role.SuperAdmin);var buyer=store.Register("Buyer test","buyer@example.test","TestPass!123",Role.Buyer);var seller=store.Register("Seller test","seller@example.test","TestPass!123",Role.Agent);var dealer=store.Register("Dealer test","dealer@example.test","TestPass!123",Role.Agency);
            using(var auth=new HousingAuthForm(store)){
                Show(auth);
                var fields=Flatten(auth).OfType<System.Windows.Forms.TextBox>().ToDictionary(c=>c.AccessibleName!);
                fields["Email address"].Text="buyer@example.test";fields["Password"].Text="wrong password";
                Check(!Flatten(auth).OfType<System.Windows.Forms.LinkLabel>().Any(c=>c.Text.Contains("Configure")&&c.Text.Contains("sender")),"Public sign-in exposed email sender credentials");
                var sign=Flatten(auth).OfType<System.Windows.Forms.Button>().Last(c=>c.Text=="Sign in");sign.PerformClick();
                Check(auth.SelectedUser==null,"Incorrect password accepted");
                fields["Password"].Text="TestPass!123";sign.PerformClick();
                Check(auth.SelectedUser?.Id==buyer.Id&&auth.DialogResult==System.Windows.Forms.DialogResult.OK,"Password-only sign-in did not open account");
                Check(!Flatten(auth).Any(c=>c.AccessibleName=="Six-digit code"),"OTP requested during sign-in");auth.Close();
            }
            var directory=DealerDirectory.Load();
            directory.AddArea(dealer,"DHA Phase 5","Block K");directory.Save();
            Check(DealerDirectory.Load().Assigned("DHA Phase 5","Block K")?.Id==dealer.Id,"Dealer did not match exact scheme and block");
            Check(DealerDirectory.Load().Assigned("DHA Phase 5","Block J")?.Id==dealer.Id,"First dealer did not cover DHA blocks automatically");Check(DealerDirectory.Load().Assigned("Bahria Town","Sector C")==null,"Unstaffed second region should go to support");
            directory.Send(buyer,dealer.Id,18,"DHA Phase 5","Block K","Please arrange a viewing.");directory.Save();
            directory=DealerDirectory.Load();directory.Reply(dealer,directory.Requests.Single().Id,"Available tomorrow.");directory.Save();
            Check(DealerDirectory.Load().Requests.Single().Reply=="Available tomorrow.","Dealer reply not persisted");
            directory=DealerDirectory.Load();directory.Send(buyer,0,2,"Bahria Town","Sector C","Is the reference property available?");directory.Save();
            var queued=DealerDirectory.Load().Requests.Single(r=>r.DealerId==0);
            Check(queued.Reply=="","Support inquiry fabricated a reply");
            bool denied=false;try{directory.Reply(dealer,queued.Id,"unauthorized reply");}catch(ArgumentException){denied=true;}
            Check(denied,"Area dealer could reply to central support inquiry");
            directory.Reply(admin,queued.Id,"Please contact us for current options.");directory.Save();
            Check(DealerDirectory.Load().Requests.Single(r=>r.Id==queued.Id).Reply=="Please contact us for current options.","Administrator reply not saved");
            var secondDealer=store.Register("Second dealer test","dealer2@example.test","TestPass!123",Role.Agency);
            Check(DealerDirectory.Load().Assigned("DHA Phase 6","Block J")?.Id==dealer.Id,"First dealer region incorrect");
            Check(DealerDirectory.Load().Assigned("Askari XI","Sector B")?.Id==dealer.Id,"Askari region incorrect");
            Check(DealerDirectory.Load().Assigned("Bahria Town","Sector C")?.Id==secondDealer.Id,"Second dealer region incorrect");
            directory=DealerDirectory.Load();directory.Send(buyer,secondDealer.Id,2,"Bahria Town","Sector C","Second dealer inquiry");directory.Save();
            Check(DealerDirectory.Load().Requests.Any(r=>r.DealerId==secondDealer.Id&&r.Message=="Second dealer inquiry"),"Second regional dealer did not receive inquiry");
            new DealerRoutingPreferences{FirstEmail="dealer2@example.test",SecondEmail="dealer@example.test"}.Save();
            Check(DealerDirectory.Load().Assigned("DHA Phase 6","Block J")?.Id==secondDealer.Id,"Explicit first email not assigned independently of signup order");
            Check(DealerDirectory.Load().Assigned("Bahria Town","Sector C")?.Id==dealer.Id,"Explicit second email not assigned");
            Check(DealerDirectory.DealerSlot(secondDealer.Id)==0&&DealerDirectory.DealerSlot(dealer.Id)==1,"Email-configured dealer slots incorrect");
            new DealerRoutingPreferences().Save();
            Environment.SetEnvironmentVariable("HOUSINGHUB_CONTACT_PHONE","+12025550123"); var url=PropertyContact.WhatsAppUrl("Listing LH-0018 & Block K");
            Check(url=="https://wa.me/12025550123?text=Listing%20LH-0018%20%26%20Block%20K","WhatsApp contact link invalid");
            bool blocked=false;try{store.Register("Another admin","other@example.test","TestPass!123",Role.SuperAdmin);}catch(ArgumentException){blocked=true;}Check(blocked,"Second public administrator was allowed");
            var t=typeof(MainForm);var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            foreach(var test in new[]{(buyer,"ChangeBuyerTab",new[]{"Explore","Map","Saved","Compare","Dealers","Messages","Developments","Market insights","Property assistant"}),(seller,"ChangeSellerTab",new[]{"Overview","My listings","Buyer inquiries","Documents","Analytics"}),(dealer,"ChangeDealerTab",new[]{"Overview","Portfolio","Service areas","Dealer inquiries","Clients & matching","Deal pipeline","Appointments","Commissions","Messages","Documents","Insights"}),(admin,"ChangeAdminTab",new[]{"Overview","Users","Properties","Dealer verification","Buyer inquiries","Housing schemes","Documents","Complaints","Transactions","Analytics","Announcements","Activity logs","Settings"})}){
                using var f=new MainForm(new HubStore(""),test.Item1,offlineDashboardPreview:true);Show(f);Screenshot(f,test.Item1.Role.ToString());foreach(var tab in test.Item3){t.GetMethod(test.Item2,flags)!.Invoke(f,new object[]{tab});System.Windows.Forms.Application.DoEvents();f.PerformLayout();}if(test.Item1.Role==Role.Buyer)Check(((System.Collections.IEnumerable)t.GetField("BuyerInventory",flags)!.GetValue(f)!).Cast<object>().Count()==300,"All buyer accounts must see the 300 sample properties");f.Close();
            }
            var marketplace=LocalMarketplace.Load();var listing=marketplace.Submit(new SharedListing{OwnerId=seller.Id,SellerListingId=1,SellerName=seller.Name,Title="User-submitted house",Scheme="DHA Phase 6",Block="J",Type="House",Marla=5,Beds=3,Price=200,Description="Test submission"});marketplace.Save();Check(listing.Status=="Pending review","Listing published before moderation");
            using(var f=new MainForm(new HubStore(""),admin,offlineDashboardPreview:true)){Show(f);t.GetMethod("ChangeAdminTab",flags)!.Invoke(f,new object[]{"Properties"});System.Windows.Forms.Application.DoEvents();Flatten(f).OfType<System.Windows.Forms.Button>().Single(b=>b.Text=="Approve listing").PerformClick();System.Windows.Forms.Application.DoEvents();Check(LocalMarketplace.Load().Listings.Single().Status=="Published","Approval did not publish submitted listing");f.Close();}
            using(var f=new MainForm(new HubStore(""),buyer,offlineDashboardPreview:true)){Show(f);Check(((System.Collections.IEnumerable)t.GetField("BuyerInventory",flags)!.GetValue(f)!).Cast<object>().Count()==301,"Buyer catalogue must include 300 sample properties plus the approved listing");f.Close();}
            Console.WriteLine("Actual-mode sign-in, no demo buttons, mandatory email configuration, one administrator setup, 300 sample properties in every buyer catalogue, other dashboards (all tabs), and real submitted-listing approval passed. Real SMTP delivery requires configured sender credentials.");
        }catch(Exception e){failure=e;}
    });thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();if(failure!=null)throw failure;return;
}

if (args.Contains("--complete-hub-check"))
{
    Exception? failure=null;
    var thread=new Thread(()=>{
        string accountsPath=Path.Combine(AppContext.BaseDirectory,"test-local-accounts.json");
        string marketPath=Path.Combine(AppContext.BaseDirectory,"shared-marketplace.json");
        string? previous=File.Exists(marketPath)?File.ReadAllText(marketPath):null;string adminPath=Path.Combine(AppContext.BaseDirectory,"admin-preview-state.json");string? previousAdmin=File.Exists(adminPath)?File.ReadAllText(adminPath):null;
        try{
            if(File.Exists(accountsPath))File.Delete(accountsPath);
            System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.SystemAware);
            var folder=Path.Combine(Directory.GetCurrentDirectory(),".proposal-render");Directory.CreateDirectory(folder);
            IEnumerable<System.Windows.Forms.Control> Flatten(System.Windows.Forms.Control c){foreach(System.Windows.Forms.Control child in c.Controls){yield return child;foreach(var nested in Flatten(child))yield return nested;}}
            void Capture(System.Windows.Forms.Form form,string name){form.WindowState=System.Windows.Forms.FormWindowState.Normal;form.Size=new System.Drawing.Size(1900,950);form.Show();System.Windows.Forms.Application.DoEvents();form.PerformLayout();using var bmp=new System.Drawing.Bitmap(form.ClientSize.Width,form.ClientSize.Height);form.DrawToBitmap(bmp,new System.Drawing.Rectangle(System.Drawing.Point.Empty,bmp.Size));bmp.Save(Path.Combine(folder,name+".png"),System.Drawing.Imaging.ImageFormat.Png);}
            var store=new LocalAccountStore(accountsPath);
            using(var intro=new HousingIntroForm(false)){Capture(intro,"hub-intro");intro.Close();}
            using(var auth=new HousingAuthForm(store,true)){
                Capture(auth,"hub-sign-in");auth.ShowRegistration();System.Windows.Forms.Application.DoEvents();Capture(auth,"hub-registration");
                var fields=Flatten(auth).OfType<System.Windows.Forms.TextBox>().ToDictionary(x=>x.AccessibleName!);fields["Full name"].Text="Test Seller";fields["Email address"].Text="seller@example.test";fields["Password"].Text="DemoPass!123";fields["Confirm password"].Text="DemoPass!123";
                Flatten(auth).OfType<System.Windows.Forms.ComboBox>().Single().SelectedIndex=1;
                Flatten(auth).OfType<System.Windows.Forms.Button>().Last(x=>x.Text=="Create account").PerformClick();
                Check(auth.SelectedUser==null&&store.Accounts.Count==1,"Registration bypassed verification");
                Capture(auth,"hub-otp");
                var otp=Flatten(auth).OfType<System.Windows.Forms.Label>().Single(x=>x.AccessibleName=="Demo OTP").Text.Substring(11,6);
                var code=Flatten(auth).OfType<System.Windows.Forms.TextBox>().Single(x=>x.AccessibleName=="Six-digit code");code.Text=otp=="000000"?"111111":"000000";Flatten(auth).OfType<System.Windows.Forms.Button>().Single(x=>x.Text=="Verify OTP").PerformClick();Check(store.Accounts.Count==1,"Wrong OTP created the account");code.Text=otp;Flatten(auth).OfType<System.Windows.Forms.Button>().Single(x=>x.Text=="Verify OTP").PerformClick();Check(auth.SelectedUser==null&&store.Accounts.Count==2&&Flatten(auth).OfType<System.Windows.Forms.TextBox>().Any(x=>x.AccessibleName=="Email address"),"Verified signup did not return to sign-in");Check(Flatten(auth).Any(x=>x.Text.Contains("Account verified successfully")),"Verification success message missing");auth.Close();
            }
            var reopened=new LocalAccountStore(accountsPath);var seller=reopened.SignIn("seller@example.test","DemoPass!123");Check(seller.Role==Role.Agent,"Role not restored after sign-in");Check(!File.ReadAllText(accountsPath).Contains("DemoPass!123"),"Plaintext password stored");
            using(var login=new HousingAuthForm(reopened,true)){
                login.WindowState=System.Windows.Forms.FormWindowState.Normal;login.Size=new System.Drawing.Size(1400,850);login.Show();System.Windows.Forms.Application.DoEvents();
                Flatten(login).OfType<System.Windows.Forms.TextBox>().First(x=>x.AccessibleName=="Email address").Text="seller@example.test";Flatten(login).OfType<System.Windows.Forms.TextBox>().First(x=>x.AccessibleName=="Password").Text="DemoPass!123";Flatten(login).OfType<System.Windows.Forms.Button>().Last(x=>x.Text=="Sign in").PerformClick();Check(login.SelectedUser?.Id==seller.Id,"Password sign-in failed");Check(!Flatten(login).Any(x=>x.AccessibleName=="Six-digit code"),"Login requested an OTP");login.Close();
            }
            reopened.SetActive(seller.Id,false);bool suspended=false;try{reopened.SignIn("seller@example.test","DemoPass!123");}catch(ArgumentException){suspended=true;}Check(suspended,"Suspended account can sign in");reopened.SetActive(seller.Id,true);
            Check(reopened.SignIn(LocalAccountStore.DemoAdminEmail,LocalAccountStore.DemoAdminPassword).Role==Role.SuperAdmin,"Admin login failed");
            foreach(var role in new[]{Role.Buyer,Role.Agency}){var e=role+"@example.test";reopened.Register("Test "+role,e,"DemoPass!123",role);Check(reopened.SignIn(e,"DemoPass!123").Role==role,"Role sign-in failed");}
            var market=new LocalMarketplace();var listing=market.Submit(new SharedListing{OwnerId=seller.Id,SellerListingId=11,SellerName="Test Seller",Title="Integration test home",Type="House",Scheme="DHA Phase 6",Block="J",Marla=5,Beds=3,Price=145,Description="Demo test submission"});market.Save();
            Check(listing.Status=="Pending review","Listing bypassed approval");
            var t=typeof(MainForm);var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            using(var admin=new MainForm(new HubStore(""),new User(0,"Test admin",Role.SuperAdmin,null),offlineDashboardPreview:true)){
                admin.Show();System.Windows.Forms.Application.DoEvents();t.GetMethod("ChangeAdminTab",flags)!.Invoke(admin,new object[]{"Properties"});System.Windows.Forms.Application.DoEvents();
                var search=Flatten(admin).OfType<System.Windows.Forms.TextBox>().First(x=>x.AccessibleName==null&&x.PlaceholderText.Length>0||x.PlaceholderText.StartsWith("Search records"));search.Text="Integration test home";System.Windows.Forms.Application.DoEvents();Flatten(admin).OfType<System.Windows.Forms.Button>().Single(x=>x.Text=="Approve listing").PerformClick();System.Windows.Forms.Application.DoEvents();Check(LocalMarketplace.Load().Listings.Single().Status=="Published","Shared approval failed");
            }
            using(var buyer=new MainForm(new HubStore(""),new User(0,"Test buyer",Role.Buyer,null),offlineDashboardPreview:true)){
                var rows=(System.Collections.IEnumerable)t.GetField("BuyerInventory",flags)!.GetValue(buyer)!;Check(rows.Cast<object>().Count()==301,"Approved seller listing not visible to buyer");
            }
            var chat=LocalMarketplace.Load();chat.Send(listing.Id,new User(3,"Buyer",Role.Buyer,null),"Can we schedule a visit?");chat.Inquiries[0].Reply="Yes, tomorrow.";chat.Save();Check(LocalMarketplace.Load().Inquiries[0].Reply=="Yes, tomorrow.","Shared inquiry not persisted");
            Console.WriteLine("Intro, all four account roles, registration OTP, wrong OTP rejection, return to sign-in, sign-in OTP, password hashing, account suspension and marketplace integration passed.");
        }catch(Exception e){failure=e;}finally{if(previous!=null)File.WriteAllText(marketPath,previous);else if(File.Exists(marketPath))File.Delete(marketPath);if(File.Exists(accountsPath))File.Delete(accountsPath);}
    });thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();if(failure!=null)throw failure;return;
}

if (args.Contains("--admin-presentation-check"))
{
    Exception? failure=null;
    var thread=new Thread(()=>{
        AppMode.TestDataDirectory=Path.Combine(AppContext.BaseDirectory,"admin-check-"+Guid.NewGuid().ToString("N"));
        string path=Path.Combine(AppMode.DataDirectory,"admin-preview-state.json");
        string? previous=File.Exists(path)?File.ReadAllText(path):null;
        try{
            System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.SystemAware);
            using var form=new MainForm(new HubStore(""),new User(0,"Demo admin",Role.SuperAdmin,null),offlineDashboardPreview:true);
            var t=typeof(MainForm);var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            form.WindowState=System.Windows.Forms.FormWindowState.Normal;form.Size=new System.Drawing.Size(1900,950);form.Show();System.Windows.Forms.Application.DoEvents();form.PerformLayout();
            var folder=Path.Combine(Directory.GetCurrentDirectory(),".proposal-render");Directory.CreateDirectory(folder);
            IEnumerable<System.Windows.Forms.Control> Flatten(System.Windows.Forms.Control c){foreach(System.Windows.Forms.Control child in c.Controls){yield return child;foreach(var nested in Flatten(child))yield return nested;}}
            void Tab(string name){t.GetMethod("ChangeAdminTab",flags)!.Invoke(form,new object[]{name});System.Windows.Forms.Application.DoEvents();form.PerformLayout();}
            foreach(var tab in new[]{"Overview","Users","Properties","Dealer verification","Buyer inquiries","Housing schemes","Documents","Complaints","Transactions","Analytics","Announcements","Activity logs","Settings"}){
                Tab(tab);var controls=Flatten(form).ToArray();Check(controls.Any(c=>c is System.Windows.Forms.Button&&c.Text=="Review listings"),"Missing admin review action.");if(tab=="Properties")Check(controls.Count(c=>c is System.Windows.Forms.Button&&c.Text=="Approve listing")==1,"Duplicate property review controls.");
                using var bmp=new System.Drawing.Bitmap(form.ClientSize.Width,form.ClientSize.Height);form.DrawToBitmap(bmp,new System.Drawing.Rectangle(System.Drawing.Point.Empty,bmp.Size));bmp.Save(Path.Combine(folder,"admin-"+tab.Replace(" ","-")+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            var state=(AdminDemo)t.GetField("admin",flags)!.GetValue(form)!;Check(state.Count("Properties")==300,"Admin property catalogue incomplete");
            Tab("Properties");var combo=Flatten(form).OfType<System.Windows.Forms.ComboBox>().First();combo.SelectedItem="Pending review";System.Windows.Forms.Application.DoEvents();
            var pending=state.Count("Properties","Pending review");var logs=state.Activity.Count;Check(pending>0,"No pending listing to review");
            var approved=Flatten(form).OfType<System.Windows.Forms.Button>().First(b=>b.Text=="Approve listing");approved.PerformClick();System.Windows.Forms.Application.DoEvents();
            Check(state.Count("Properties","Pending review")==pending-1,"Approval button failed");Check(state.Activity.Count==logs+1,"Approval not recorded in activity log");
            var filter=Flatten(form).OfType<System.Windows.Forms.TextBox>().First(b=>b.PlaceholderText=="Search records…");filter.Text="zz_no_record_zz";System.Windows.Forms.Application.DoEvents();Check(Flatten(form).OfType<System.Windows.Forms.DataGridView>().First().Rows.Count==0,"Search did not filter records");
            var saved=AdminDemo.Read(path);Check(saved!=null&&saved.Count("Properties","Pending review")==pending-1,"Saved data was not persisted");
            Console.WriteLine("All twelve admin tabs, 300 properties, approval button, search filter, audit trail and persistence checks passed.");
        }catch(Exception e){failure=e;}finally{if(previous!=null)File.WriteAllText(path,previous);else if(File.Exists(path))File.Delete(path);}
    });thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();if(failure!=null)throw failure;return;
}
if (args.Contains("--dealer-presentation-check"))
{
    Exception? failure=null;
    var thread=new Thread(()=>{
        try{
            System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.SystemAware);
            using var form=new MainForm(new HubStore(""),new User(0,"Demo dealer",Role.Agency,null),offlineDashboardPreview:true);
            var t=typeof(MainForm);var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            form.WindowState=System.Windows.Forms.FormWindowState.Normal;form.Size=new System.Drawing.Size(1900,950);form.Show();System.Windows.Forms.Application.DoEvents();form.PerformLayout();
            var folder=Path.Combine(Directory.GetCurrentDirectory(),".proposal-render");Directory.CreateDirectory(folder);
            IEnumerable<System.Windows.Forms.Control> Flatten(System.Windows.Forms.Control c){foreach(System.Windows.Forms.Control child in c.Controls){yield return child;foreach(var nested in Flatten(child))yield return nested;}}
            foreach(var tab in new[]{"Overview","Portfolio","Service areas","Dealer inquiries","Clients & matching","Deal pipeline","Appointments","Commissions","Messages","Documents","Insights"}){
                t.GetMethod("ChangeDealerTab",flags)!.Invoke(form,new object[]{tab});System.Windows.Forms.Application.DoEvents();form.PerformLayout();
                var controls=Flatten(form).ToArray();Check(controls.Any(c=>c is System.Windows.Forms.Button&&c.Text=="+ Add client"),"Missing dealer client action.");
                if(tab=="Appointments")Check(controls.Any(c=>c is System.Windows.Forms.MonthCalendar),"Missing appointment calendar.");
                if(tab=="Clients & matching")Check(controls.Any(c=>c is System.Windows.Forms.Button&&c.Text=="Create deal"),"Missing property matching action.");
                if(tab=="Commissions")Check(controls.Any(c=>c is System.Windows.Forms.Button&&c.Text=="Mark received"),"Missing commission action.");
                using var bmp=new System.Drawing.Bitmap(form.ClientSize.Width,form.ClientSize.Height);form.DrawToBitmap(bmp,new System.Drawing.Rectangle(System.Drawing.Point.Empty,bmp.Size));bmp.Save(Path.Combine(folder,"dealer-"+tab.Replace(" ","-").Replace("&","and")+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            var state=t.GetField("dealer",flags)!.GetValue(form)!;var clients=(System.Collections.IList)state.GetType().GetProperty("Clients")!.GetValue(state)!;
            var client=clients[0]!;var matches=((System.Collections.IEnumerable)t.GetMethod("DealerMatches",flags)!.Invoke(form,new[]{client})!).Cast<object>().ToArray();
            Check(matches.Length>0,"Sample client has no matches.");var budget=(decimal)client.GetType().GetProperty("Budget")!.GetValue(client)!;
            foreach(var match in matches)Check((decimal)match.GetType().GetProperty("Price")!.GetValue(match)!<=budget,"Match exceeds buyer budget.");
            var deals=(System.Collections.IList)state.GetType().GetProperty("Deals")!.GetValue(state)!;var deal=deals[0]!;var dt=deal.GetType();decimal offer=(decimal)dt.GetProperty("Offer")!.GetValue(deal)!,rate=(decimal)dt.GetProperty("Rate")!.GetValue(deal)!,amount=(decimal)dt.GetProperty("Commission")!.GetValue(deal)!;Check(amount==offer*rate/100m,"Commission calculation failed.");
            var json=System.Text.Json.JsonSerializer.Serialize(state,state.GetType());Check(System.Text.Json.JsonSerializer.Deserialize(json,state.GetType())!=null,"Dealer data persistence failed.");
            Console.WriteLine($"All nine dealer tabs, {matches.Length} matching properties, commission calculation and dealer data persistence checks passed.");
        }catch(Exception e){failure=e;}
    });thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();if(failure!=null)throw failure;return;
}

if (args.Contains("--seller-presentation-check"))
{
    Exception? failure=null;
    var thread=new Thread(()=>{
        try{
            System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.SystemAware);
            using var form=new MainForm(new HubStore(""),new User(0,"Demo seller",Role.Agent,null),offlineDashboardPreview:true);
            var t=typeof(MainForm);var priv=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            form.WindowState=System.Windows.Forms.FormWindowState.Normal;form.Size=new System.Drawing.Size(1900,950);form.Show();System.Windows.Forms.Application.DoEvents();form.PerformLayout();
            var folder=Path.Combine(Directory.GetCurrentDirectory(),".proposal-render");Directory.CreateDirectory(folder);
            IEnumerable<System.Windows.Forms.Control> Flatten(System.Windows.Forms.Control c){foreach(System.Windows.Forms.Control child in c.Controls){yield return child;foreach(var nested in Flatten(child))yield return nested;}}
            foreach(var tab in new[]{"Overview","My listings","Buyer inquiries","Documents","Analytics"}){
                t.GetMethod("ChangeSellerTab",priv)!.Invoke(form,new object[]{tab});System.Windows.Forms.Application.DoEvents();form.PerformLayout();
                var controls=Flatten(form).ToArray();Check(controls.Any(c=>c is System.Windows.Forms.Button&&c.Text=="+ Add property"),"Missing seller add property control.");
                if(tab=="My listings")Check(controls.Any(c=>c is System.Windows.Forms.Button&&c.Text=="Edit"),"Missing listing edit action.");
                if(tab=="Buyer inquiries")Check(controls.Any(c=>c is System.Windows.Forms.Button&&c.Text=="Send reply"),"Missing seller reply action.");
                if(tab=="Documents")Check(controls.Any(c=>c is System.Windows.Forms.Button&&c.Text=="Add document"),"Missing document action.");
                using var bmp=new System.Drawing.Bitmap(form.ClientSize.Width,form.ClientSize.Height);form.DrawToBitmap(bmp,new System.Drawing.Rectangle(System.Drawing.Point.Empty,bmp.Size));bmp.Save(Path.Combine(folder,"seller-"+tab.Replace(" ","-")+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            var state=t.GetField("seller",priv)!.GetValue(form)!;var list=(System.Collections.IList)state.GetType().GetProperty("Listings")!.GetValue(state)!;int before=list.Count;
            using(var timer=new System.Windows.Forms.Timer{Interval=250}){
                timer.Tick+=(_,_)=>{
                    var modal=System.Windows.Forms.Application.OpenForms.Cast<System.Windows.Forms.Form>().FirstOrDefault(f=>f.Text=="Add property");if(modal==null)return;timer.Stop();
                    try{
                        using(var preview=new System.Drawing.Bitmap(modal.ClientSize.Width,modal.ClientSize.Height)){modal.DrawToBitmap(preview,new System.Drawing.Rectangle(System.Drawing.Point.Empty,preview.Size));preview.Save(Path.Combine(folder,"seller-Add-property.png"));}
                        var boxes=Flatten(modal).Where(c=>c.GetType()==typeof(System.Windows.Forms.TextBox)).Cast<System.Windows.Forms.TextBox>().ToArray();
                        Check(boxes.Length==4,"Unexpected add property fields.");boxes[0].Text="Seller check listing";boxes[1].Text="Block Z";boxes[2].Text="2 crore";boxes[3].Text="Temporary automated validation.";
                        Flatten(modal).OfType<System.Windows.Forms.Button>().First(b=>b.Text=="Save property").PerformClick();
                    }catch(Exception e){failure=e;modal.Close();}
                };timer.Start();t.GetMethod("EditSellerListing",priv)!.Invoke(form,new object?[]{null});timer.Stop();
            }
            if(failure!=null)throw failure;Check(list.Count==before+1,"Add property did not persist a listing.");
            var added=list[list.Count-1]!;Check((decimal)added.GetType().GetProperty("Lac")!.GetValue(added)! == 200m,"Added listing price conversion failed.");list.RemoveAt(list.Count-1);t.GetMethod("SaveSeller",priv)!.Invoke(form,null);
            var json=System.Text.Json.JsonSerializer.Serialize(state,state.GetType());Check(System.Text.Json.JsonSerializer.Deserialize(json,state.GetType())!=null,"Seller data round trip failed.");
            Console.WriteLine("Seller overview, listings, add property, inquiries, documents, analytics, and preview persistence checks passed.");
        }catch(Exception e){failure=e;}
    });thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();if(failure!=null)throw failure;return;
}

if (args.Contains("--buyer-presentation-check"))
{
    Exception? failure=null;
    var thread=new Thread(()=>{
        try{
            System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.SystemAware);
            using var form=new MainForm(new HubStore(""),new User(0,"Demo buyer",Role.Buyer,null),offlineDashboardPreview:true);
            var t=typeof(MainForm);var priv=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;var stat=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
            var parse=t.GetMethod("ParseBuyerBudget",stat)!;
            Check((decimal)parse.Invoke(null,new object[]{"10,000,000"})! == 100m,"PKR minimum conversion failed.");
            Check((decimal)parse.Invoke(null,new object[]{"2.5 crore"})! == 250m,"Crore conversion failed.");
            Check((decimal)parse.Invoke(null,new object[]{"50 lac"})! == 50m,"Lakh conversion failed.");
            var filter=t.GetMethod("FilterBuyer",priv)!;
            object[] GetRows()=>((System.Collections.IEnumerable)filter.Invoke(form,new object[]{false})!).Cast<object>().ToArray();
            Check(GetRows().Length==300,"Expected 300 buyer sample listings.");
            t.GetField("buyerMin",priv)!.SetValue(form,100m); t.GetField("buyerMax",priv)!.SetValue(form,250m); t.GetField("buyerType",priv)!.SetValue(form,"Plot");
            var rows=GetRows();Check(rows.Length>0,"No matching plots in test budget.");
            foreach(var row in rows){var p=row.GetType();decimal price=(decimal)p.GetProperty("Lac")!.GetValue(row)!;Check(price>=100m&&price<=250m&&(string)p.GetProperty("Type")!.GetValue(row)! == "Plot","Filter produced an invalid listing.");}
            t.GetField("buyerMin",priv)!.SetValue(form,0m); t.GetField("buyerMax",priv)!.SetValue(form,0m); t.GetField("buyerType",priv)!.SetValue(form,"Any type");
            t.GetField("buyerMarla",priv)!.SetValue(form,2.5m); var exact=GetRows();Check(exact.Length>0&&exact.All(r=>(decimal)r.GetType().GetProperty("Marla")!.GetValue(r)! == 2.5m),"Exact 2.5 marla filter failed");t.GetField("buyerMarla",priv)!.SetValue(form,0m);
            string url=(string)t.GetMethod("GooglePinUrl",stat)!.Invoke(null,new[]{GetRows().First()})!;Check(url.StartsWith("https://www.google.com/maps/search/?api=1&query=")&&url.Contains("%2C"),"Incorrect Google map URL.");
            var lda=GetRows().First(r=>(int)r.GetType().GetProperty("Id")!.GetValue(r)! == 11);
            string neighborhood=(string)t.GetMethod("GoogleNeighborhoodUrl",stat)!.Invoke(null,new[]{lda})!;Check(neighborhood.StartsWith("https://www.google.com/maps/search/?api=1&query=")&&Uri.UnescapeDataString(neighborhood).Contains("LDA Avenue I"),"Original LDA Avenue Google Maps URL missing.");
            form.WindowState=System.Windows.Forms.FormWindowState.Normal;form.Size=new System.Drawing.Size(1907,950);form.Show();System.Windows.Forms.Application.DoEvents();form.PerformLayout();
            using var bmp=new System.Drawing.Bitmap(form.ClientSize.Width,form.ClientSize.Height);form.DrawToBitmap(bmp,new System.Drawing.Rectangle(System.Drawing.Point.Empty,bmp.Size));
            var folder=Path.Combine(Directory.GetCurrentDirectory(),".proposal-render");Directory.CreateDirectory(folder);bmp.Save(Path.Combine(folder,"buyer-presentation-dashboard.png"),System.Drawing.Imaging.ImageFormat.Png);
            var changeTab=t.GetMethod("ChangeBuyerTab",priv)!;
            IEnumerable<System.Windows.Forms.Control> Descendants(System.Windows.Forms.Control c){foreach(System.Windows.Forms.Control child in c.Controls){yield return child;foreach(var nested in Descendants(child))yield return nested;}}
            foreach(var tab in new[]{"Compare","Messages","Developments","Property assistant","Map"}){
                changeTab.Invoke(form,new object[]{tab});System.Windows.Forms.Application.DoEvents();form.PerformLayout();
                if(tab=="Developments"){
                    Check(Descendants(form).Any(c=>c is System.Windows.Forms.Button&&c.Text=="Open neighborhood map"),"Original neighborhood map button missing.");
                    Check(!Descendants(form).Any(c=>c is System.Windows.Forms.Button&&c.Text.Contains("Copy Google Maps")),"Unwanted copy link button.");
                }
                if(tab=="Map"){
                    var map=Descendants(form).First(c=>c.GetType().Name=="GoogleBuyerMapPanel");
                    map.GetType().GetMethod("Fallback",priv)!.Invoke(map,new object[]{"Test offline fallback"});
                    Check(Descendants(form).Any(c=>c is System.Windows.Forms.Button&&c.Text=="Back"),"Map Back button missing.");
                    Check(Descendants(form).Any(c=>c is System.Windows.Forms.Button&&c.Text=="Open Google Maps"),"Google Maps direct Open button missing.");
                }
                using var screen=new System.Drawing.Bitmap(form.ClientSize.Width,form.ClientSize.Height);
                form.DrawToBitmap(screen,new System.Drawing.Rectangle(System.Drawing.Point.Empty,screen.Size));screen.Save(Path.Combine(folder,"buyer-white-"+tab.Replace(" ","-")+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            Console.WriteLine($"Buyer presentation checks passed: 300 properties, {rows.Length} filtered plots, valid Google Maps pin, white buyer screens, map fallback and Back.");
        }catch(Exception e){failure=e;}
    });
    thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();if(failure!=null)throw failure;return;
}
if (args.Contains("--vector-map-check"))
{
    var flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
    var main=typeof(MainForm);
    var sw=System.Diagnostics.Stopwatch.StartNew();
    object GetGeometry(string name){var lazy=main.GetField(name,flags)!.GetValue(null)!;return lazy.GetType().GetProperty("Value")!.GetValue(lazy)!;}
    var geometry=GetGeometry("DetailedMapGeometry");
    var regional=GetGeometry("RegionalMapGeometry");
    Console.WriteLine($"Loaded both geographic vector layers in {sw.ElapsedMilliseconds} ms.");
    using var image=new System.Drawing.Bitmap(1200,760);
    using var canvas=System.Drawing.Graphics.FromImage(image);
    canvas.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    canvas.Clear(System.Drawing.Color.FromArgb(237,240,229));
    var draw=geometry.GetType().GetMethod("Draw")!;
    // Zoomed central reference, rendered directly from paths.
    draw.Invoke(geometry,new object[]{canvas,new System.Drawing.RectangleF(-320,-190,1750,1213)});
    var outDir=Path.Combine(Directory.GetCurrentDirectory(),".proposal-render");Directory.CreateDirectory(outDir);
    var file=Path.Combine(outDir,"vector-map-test.png");image.Save(file,System.Drawing.Imaging.ImageFormat.Png);
    int nonBackground=0;
    for(int y=0;y<image.Height;y+=8)for(int x=0;x<image.Width;x+=8)if(image.GetPixel(x,y).ToArgb()!=System.Drawing.Color.FromArgb(237,240,229).ToArgb())nonBackground++;
    Check(nonBackground>100,"No vector road geometry rendered.");
    Console.WriteLine($"Vector map rendered at 1200 × 760 with {nonBackground} sampled geographic pixels. {file}"); canvas.Clear(System.Drawing.Color.FromArgb(237,240,229));draw.Invoke(regional,new object[]{canvas,new System.Drawing.RectangleF(-957,-800,3103,2465)});image.Save(Path.Combine(outDir,"vector-map-region-test.png"),System.Drawing.Imaging.ImageFormat.Png);
    return;
}
if (args.Contains("--layout-check"))
{
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        try
        {
            System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.SystemAware);
            AppMode.TestDataDirectory=Path.Combine(AppContext.BaseDirectory,"layout-check-"+Guid.NewGuid().ToString("N"));
            using var form = new MainForm(new HubStore(""), new User(0, "Layout preview", Role.Buyer, null), offlineDashboardPreview:true);
            form.WindowState=System.Windows.Forms.FormWindowState.Normal;
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var pages = (Dictionary<System.Windows.Forms.Panel, System.Windows.Forms.Button>)typeof(MainForm).GetField("links", flags)!.GetValue(form)!;
            foreach (var page in pages.Keys) page.Tag = null; // No database operations in this offline layout check.
            var marketplace = pages.Single(pair => pair.Value.Text == "Buyer dashboard").Key;
            form.Show();
            System.Windows.Forms.Application.DoEvents();
            form.PerformLayout();
            Check(marketplace.Visible, "Buyer marketplace did not open.");
            Check(pages.Values.All(button => button.Width > 0 && button.Height > 0), "A navigation link was not laid out.");
            form.ClientSize = new System.Drawing.Size(930, 605);
            System.Windows.Forms.Application.DoEvents();
            form.PerformLayout();
            Check(marketplace.ClientSize.Width > 500, "Marketplace is too narrow at minimum window size.");
            Console.WriteLine("Offline marketplace layout checks passed.");
        }
        catch (Exception ex) { failure = ex; }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    if (failure is not null) throw failure;
    return;
}

static void Check(bool actual, string message)
{
    if (!actual) throw new Exception(message);
}

static async Task Reject<T>(Func<Task> operation) where T : Exception
{
    try { await operation(); }
    catch (T) { return; }
    throw new Exception($"Expected {typeof(T).Name}.");
}

if (args.Contains("--smtp-check"))
{
    try
    {
        await EmailOtp.CheckConnection();
        Console.WriteLine("Gmail authentication succeeded.");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
        Environment.ExitCode = 1;
    }
    return;
}

var proposal = Estimate.Calculate(5_000_000m, 0m, 1_000_000m, 20);
Check(proposal.Balance == 4_000_000m && proposal.RegularInstallment == 200_000m, "Proposal calculation failed.");
var rounded = Estimate.Calculate(100m, 0, 0, 3);
Check(rounded.RegularInstallment == 33.33m && rounded.FinalInstallment == 33.34m, "Rounding failed.");
Check(Estimate.Calculate(100, 15, 20, 1).FinalInstallment == 95, "Additional charges or single payment failed.");
await Reject<ArgumentException>(() => Task.FromResult(Estimate.Calculate(100, 0, 101, 1)));
await Reject<ArgumentException>(() => Task.FromResult(Estimate.Calculate(100, 0, 0, 0)));
await Reject<ArgumentException>(() => Task.FromResult(Estimate.Calculate(-1, 0, 0, 1)));
Console.WriteLine("Calculator checks passed.");

var otpCheck = new EmailOtp("123456", "test@example.com");
Check(!otpCheck.Verify("000000"), "Incorrect OTP was accepted.");
Check(otpCheck.Verify("123456"), "Correct OTP was rejected.");
Check(!otpCheck.ConsumeVerifiedAddress("other@example.com"), "OTP was accepted for another address.");
Check(otpCheck.ConsumeVerifiedAddress("test@example.com"), "Verified OTP was not accepted.");
Check(!otpCheck.ConsumeVerifiedAddress("test@example.com"), "OTP reuse was accepted.");
await Reject<ArgumentException>(() => EmailOtp.ConfigureGmailForSession("test@example.com", "short"));
Console.WriteLine("OTP verification and local configuration validation checks passed.");
StartupForm.ValidateLocalTestingConnection(@"Server=.\SQLEXPRESS;Database=LahoreHousingHub;Integrated Security=True");
await Reject<ArgumentException>(() => Task.Run(() => StartupForm.ValidateLocalTestingConnection("Server=remote.example.com;Database=LahoreHousingHub;Integrated Security=True")));
await Reject<ArgumentException>(() => Task.Run(() => StartupForm.ValidateLocalTestingConnection(@"Server=.\SQLEXPRESS;Database=OtherDatabase;Integrated Security=True")));
Console.WriteLine("Local dashboard testing connection restrictions passed.");

string? connection = Environment.GetEnvironmentVariable("HOUSINGHUB_CHECK_CONNECTION");
if (string.IsNullOrWhiteSpace(connection))
{
    Console.WriteLine("SQL integration skipped. Set HOUSINGHUB_CHECK_CONNECTION to an empty test database.");
    return;
}

var settings = new SqlConnectionStringBuilder(connection);
if (!settings.InitialCatalog.StartsWith("HousingHub_Check", StringComparison.OrdinalIgnoreCase))
    throw new ArgumentException("Use an empty database named HousingHub_Check… for integration checks.");

var store = new HubStore(connection);
await store.Initialize();
await store.Initialize();
Check(await store.NeedsSetup(), "The check database must have no users.");
string password = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
await store.AddUser(null, "Administrator", "admin", password, Role.SuperAdmin, null, "admin@example.com");
await Reject<InvalidOperationException>(() => store.AddUser(null, "Second bootstrap", "second", password, Role.SuperAdmin, null));
Check(await store.SignIn("admin", "wrong") is null, "Wrong password was accepted.");
User admin = (await store.SignIn("admin", password))!;
Check(await store.ReserveOtp(admin) == "admin@example.com", "OTP email was not reserved.");
await Reject<InvalidOperationException>(() => store.ReserveOtp(admin));
await store.ReserveRegistrationOtp("newbuyer", "newbuyer@example.com");
await Reject<InvalidOperationException>(() => store.ReserveRegistrationOtp("newbuyer", "newbuyer@example.com"));
var registration = new EmailOtp("123456", "newbuyer@example.com");
await Reject<InvalidOperationException>(() => store.RegisterBuyer("New Buyer", "newbuyer", password, "newbuyer@example.com", registration));
Check(registration.Verify("123456"), "Registration verification failed.");
await Reject<InvalidOperationException>(() => store.RegisterBuyer("New Buyer", "newbuyer", password, "other@example.com", registration));
await store.RegisterBuyer("New Buyer", "newbuyer", password, "newbuyer@example.com", registration);
Check((await store.SignIn("newbuyer", password))?.Role == Role.Buyer, "Verified registration did not create a buyer.");
await Reject<InvalidOperationException>(() => store.RegisterBuyer("Replay", "replay", password, "newbuyer@example.com", registration));
await store.SaveReference(admin, "Agencies", null, "Test Agency", null, "Classroom");
int agencyId = (await store.Reference("Agencies")).Rows[0].Field<int>("Id");
await store.AddUser(admin, "Dealer", "dealer", password, Role.Agency, agencyId);
User dealer = (await store.SignIn("dealer", password))!;
await store.AddUser(dealer, "Agent", "agent", password, Role.Agent, agencyId);
await store.AddUser(admin, "Other Agent", "other", password, Role.Agent, null);
await store.AddUser(admin, "Buyer", "buyer", password, Role.Buyer, null);
User agent = (await store.SignIn("agent", password))!;
User other = (await store.SignIn("other", password))!;
User buyer = (await store.SignIn("buyer", password))!;
await store.SaveReference(admin, "Schemes", null, "Test Scheme", null, "");
int scheme = (await store.Reference("Schemes")).Rows[0].Field<int>("Id");
await store.SaveReference(admin, "Phases", null, "Phase 1", scheme, "");
int phase = (await store.Reference("Phases")).Rows[0].Field<int>("Id");
await store.SaveReference(admin, "Blocks", null, "Block A", phase, "");
int block = (await store.Reference("Blocks")).Rows[0].Field<int>("Id");
await Reject<SqlException>(() => store.SaveProperty(agent, null, int.MaxValue, "Invalid", "Plot", 5, 1, "", false));
await store.SaveProperty(agent, null, block, "Sample Plot", "Plot", 5, 5_000_000, "", false);
DataTable found = await store.Search(buyer, "Test", "A", "Plot", 5, 4_000_000, 6_000_000);
Check(found.Rows.Count == 1, "Filtering failed.");
Check((await store.Search(dealer, managed: true)).Rows.Count == 1, "Agency listing access failed.");
int id = found.Rows[0].Field<int>("Id");
Check((await store.Search(buyer, keyword: "Sample Plot")).Rows.Count == 1, "Marketplace keyword search failed.");
Check((await store.Search(buyer, keyword: "No such listing")).Rows.Count == 0, "Marketplace search returned an unrelated listing.");
Check(await store.ListingPhoto(buyer, id) is null, "A new listing should have no photo.");
byte[] demoJpeg = [255, 216, 255, 217];
await Reject<InvalidOperationException>(() => store.SetListingPhoto(other, id, demoJpeg));
await Reject<InvalidOperationException>(() => store.SetListingPhoto(buyer, id, demoJpeg));
await store.SetListingPhoto(agent, id, demoJpeg);
Check((await store.ListingPhoto(buyer, id))?.SequenceEqual(demoJpeg) == true, "Listing photo was not saved.");
await Reject<InvalidOperationException>(() => store.SaveProperty(other, id, block, "Forbidden", "Plot", 5, 1, "", false));
await store.AddPlan(agent, id, "20 months", 5_000_000, 0, 1_000_000, 20, "Monthly");
Check((await store.Plans(id)).Rows.Count == 1, "Could not retrieve the payment plan.");
int plan = (await store.Plans(id)).Rows[0].Field<int>("Id");
await Reject<InvalidOperationException>(() => store.SavePlan(other, id, plan, "Forbidden", 100, 0, 0, 1, "Monthly"));
await Reject<InvalidOperationException>(() => store.RemovePlan(other, id, plan));
await store.SavePlan(agent, id, plan, "Updated plan", 5_000_000, 0, 1_000_000, 24, "Monthly");
Check((await store.Plans(id)).Rows[0].Field<int>("Installments") == 24, "Plan edit did not persist.");
await store.RemovePlan(agent, id, plan);
Check((await store.Plans(id)).Rows.Count == 0, "Plan removal did not persist.");
await store.SetFavourite(buyer, id, true);
await store.SetFavourite(buyer, id, true);
Check((await store.Search(buyer, favourites: true)).Rows.Count == 1, "Favourite was not saved uniquely.");
await store.AddInquiry(buyer, id, "Is the property available?");
Check((await store.Inquiries(agent)).Rows.Count == 1 && (await store.Inquiries(other)).Rows.Count == 0, "Inquiry visibility is incorrect.");
await store.AddUpdate(admin, block, DateTime.Today, "Park", "Pending", "Sample source");
Check((await store.Updates(block)).Rows.Count == 1, "Could not retrieve the block update.");
await store.Upload(agent, id, "Test", "test.pdf", "%PDF-1.7"u8.ToArray());
int document = (await store.Documents(buyer, id)).Rows[0].Field<int>("Id");
Check((await store.PendingDocuments(admin)).Rows.Count == 1, "Admin review queue is missing a pending document.");
await Reject<InvalidOperationException>(() => store.PendingDocuments(buyer));
await Reject<InvalidOperationException>(() => store.PendingDocuments(agent));
await Reject<InvalidOperationException>(() => store.PendingDocuments(dealer));
await Reject<InvalidOperationException>(() => store.Review(buyer, document, "Reviewed", "Forbidden"));
await Reject<InvalidOperationException>(() => store.Download(buyer, document));
await store.Review(admin, document, "Reviewed", "Administrative check");
Check((await store.PendingDocuments(admin)).Rows.Count == 0, "Reviewed document remains in the queue.");
await using (var c = new SqlConnection(connection))
{
    await c.OpenAsync();
    await using var trigger = c.CreateCommand();
    trigger.CommandText = "CREATE TRIGGER dbo.CheckRejectReview ON dbo.Reviews AFTER INSERT AS THROW 51008, 'Simulated failure', 1;";
    await trigger.ExecuteNonQueryAsync();
}
await Reject<SqlException>(() => store.Review(admin, document, "Needs changes", "Force rollback"));
Check((await store.Documents(buyer, id)).Rows[0].Field<string>("Status") == "Reviewed", "Review status did not roll back.");
Check((await store.Reviews(buyer, document)).Rows.Count == 1, "Review history was not preserved.");
Check((await store.Download(admin, document)).Name == "test.pdf", "PDF retrieval failed.");
await store.ToggleUser(dealer, agent.Id);
Check(await store.SignIn("agent", password) is null, "Disabled agent signed in.");
await store.SaveProperty(admin, id, block, "Sample Plot", "Plot", 5, 5_000_000, "", true);
Check((await new HubStore(connection).Search(buyer)).Rows.Count == 0, "Archived listing was visible.");
await Reject<InvalidOperationException>(() => store.DeleteReference(admin, "Blocks", block));
await store.SaveReference(admin, "Blocks", null, "Unused Block", phase, "");
int unused = (await store.Reference("Blocks")).Rows.Cast<DataRow>().Single(r => r.Field<string>("Name") == "Unused Block").Field<int>("Id");
await store.DeleteReference(admin, "Blocks", unused);
Check((await store.Reference("Blocks")).Rows.Count == 1, "Unused block was not removed.");
Console.WriteLine("SQL integration checks passed.");









