namespace HousingHub;

internal sealed class HousingAuthForm : Form
{
    private readonly LocalAccountStore accounts;
    private readonly bool forceDemoOtp;
    private readonly Panel right=new(){Dock=DockStyle.Fill,BackColor=Color.White,AutoScroll=true};
    private readonly Panel card=new(){BackColor=Color.White};

    public User? SelectedUser { get; private set; }
    public HousingAuthForm(LocalAccountStore accounts,bool forceDemoOtp=false)
    {
        this.accounts=accounts;this.forceDemoOtp=forceDemoOtp;Text="Lahore Housing Hub | Sign in";WindowState=FormWindowState.Maximized;MinimumSize=new Size(940,640);BackColor=Color.White;Font=new Font("Segoe UI",11);StartPosition=FormStartPosition.CenterScreen;
        var split=LuxuryTheme.Columns(2);split.ColumnStyles[0].Width=48;split.ColumnStyles[1].Width=52;Controls.Add(split);
        var hero=LuxuryTheme.Photo(LuxuryTheme.Asset("villa"));hero.Paint+=(_,e)=>{var b=hero.ClientRectangle;if(b.Width<1||b.Height<1)return;using var shade=new System.Drawing.Drawing2D.LinearGradientBrush(b,Color.Black,Color.Black,90);shade.InterpolationColors=new System.Drawing.Drawing2D.ColorBlend{Colors=new[]{Color.FromArgb(165,8,28,24),Color.FromArgb(25,8,28,24),Color.FromArgb(225,8,28,24)},Positions=new[]{0f,.45f,1f}};e.Graphics.FillRectangle(shade,b);};split.Controls.Add(hero,0,0);
        var copy=LuxuryTheme.Rows(60,0,120,57,32);copy.Padding=new Padding(38,30,30,25);copy.BackColor=Color.Transparent;hero.Controls.Add(copy);
        copy.Controls.Add(LahoreBrand.Header(true),0,0);
        var heroTitle=LuxuryTheme.Text("Your next chapter\nstarts here.",32,Color.White,false,true);heroTitle.AutoEllipsis=false;heroTitle.TextAlign=ContentAlignment.MiddleLeft;copy.Controls.Add(heroTitle,0,2);copy.Resize+=(_,_)=>{float size=copy.Width<580?23:32;if(heroTitle.Font.Size!=size){var old=heroTitle.Font;heroTitle.Font=new Font("Georgia",size);old.Dispose();}};
        var heroDetail=LuxuryTheme.Text("Explore homes, plots and apartments across Lahore.",12,Color.White);heroDetail.AutoEllipsis=false;copy.Controls.Add(heroDetail,0,3);
        copy.Controls.Add(LuxuryTheme.Text("Illustrative property imagery",9,Color.White),0,4);
        split.Controls.Add(right,1,0);right.Controls.Add(card);right.Resize+=(_,_)=>PositionCard();Build(false);
    }
    private void PositionCard()
    {
        int width=Math.Min(480,Math.Max(310,right.ClientSize.Width-44));
        card.Width=width;card.Location=new Point(Math.Max(12,(right.ClientSize.Width-width)/2),Math.Max(15,(right.ClientSize.Height-card.Height)/2));
    }
    private static Label TextLabel(string value,float size,bool bold=false,Color? color=null)=>LuxuryTheme.Text(value,size,color??LuxuryTheme.Forest,bold);
    private static Button AuthButton(string text,bool primary=false)
    {
        var b=WorkspaceStyle.Button(text,primary);b.AutoSize=false;b.Dock=DockStyle.Fill;b.Font=new Font("Segoe UI",11,FontStyle.Bold);b.Margin=new Padding(0,0,0,4);return b;
    }
    private static TextBox Field(string name,bool password=false)=>new(){AccessibleName=name,PlaceholderText=name,Font=new Font("Segoe UI",12),Dock=DockStyle.Fill,BorderStyle=BorderStyle.FixedSingle,UseSystemPasswordChar=password,Margin=new Padding(0,1,0,5),MaxLength=password?128:254};
    private void Build(bool register,string initialEmail="",string notice="")
    {
        Text=register?"Lahore Housing Hub | Create account":"Lahore Housing Hub | Sign in";
        foreach(var child in card.Controls.Cast<Control>().ToArray())child.Dispose();
        // Fixed-height rows, centred horizontally and vertically; smaller displays can scroll.
        var rows=register?new[]{53,31,47,23,36,23,36,23,36,23,36,23,36,26,38,42,28,42,42,23}:new[]{54,34,48,23,39,23,39,28,42,43,28,45,45,25};if(AppMode.Live)rows=rows.Take(rows.Length-4).ToArray();
        var form=LuxuryTheme.Rows(rows);form.Dock=DockStyle.Fill;card.Controls.Add(form);card.Height=rows.Sum()+4;PositionCard();int i=0;
        form.Controls.Add(TextLabel(register?"Create your account":"Welcome back",24,true),0,i++);
        form.Controls.Add(TextLabel(register?"Join Lahore Housing Hub with email verification.":"Sign in to your Lahore Housing Hub workspace.",11,false,WorkspaceStyle.Muted),0,i++);
        var tabs=LuxuryTheme.Columns(2);var signTab=AuthButton("Sign in",!register);var createTab=AuthButton("Create account",register);signTab.Margin=new Padding(0,2,4,7);createTab.Margin=new Padding(4,2,0,7);signTab.Click+=(_,_)=>Build(false);createTab.Click+=(_,_)=>Build(true);tabs.Controls.Add(signTab,0,0);tabs.Controls.Add(createTab,1,0);form.Controls.Add(tabs,0,i++);
        TextBox? name=null;ComboBox? role=null;TextBox? confirm=null;
        void AddField(string label,Control control){form.Controls.Add(TextLabel(label,10,true),0,i++);form.Controls.Add(control,0,i++);}
        if(register){name=Field("Full name");name.MaxLength=80;AddField("Full name",name);}
        var email=Field("Email address");email.Text=initialEmail;AddField("Email address",email);
        var password=Field("Password",true);AddField("Password",password);
        if(register){confirm=Field("Confirm password",true);AddField("Confirm password",confirm);role=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,Font=new Font("Segoe UI",11),AccessibleName="Account role",Margin=new Padding(0,1,0,5)};role.Items.AddRange(new object[]{"Buyer","Seller","Property dealer"});if(AppMode.Live&&accounts.NeedsAdministrator)role.Items.Add("Administrator (first setup)");role.SelectedIndex=0;AddField("Account type",role);}
        var show=new CheckBox{Text="Show password",Dock=DockStyle.Fill,ForeColor=WorkspaceStyle.Muted,Font=new Font("Segoe UI",10),Margin=Padding.Empty};show.CheckedChanged+=(_,_)=>{password.UseSystemPasswordChar=!show.Checked;if(confirm!=null)confirm.UseSystemPasswordChar=!show.Checked;};form.Controls.Add(show,0,i++);
        var error=TextLabel(notice,10,false,notice.Length>0?WorkspaceStyle.Accent:Color.FromArgb(160,46,40));error.AutoEllipsis=false;form.Controls.Add(error,0,i++);
        var submit=AuthButton(register?"Create account":"Sign in",true);form.Controls.Add(submit,0,i++);AcceptButton=submit;
        submit.Click+=(_,_)=>{
            try{
                error.Text="";error.ForeColor=Color.FromArgb(160,46,40);
                string address=email.Text.Trim().ToLowerInvariant(),secret=password.Text;if(register&&AppMode.Live&&!EmailOtp.IsConfigured)throw new ArgumentException(accounts.NeedsAdministrator?"Configure the email sender below before continuing.":"Email verification is unavailable. Please contact the administrator.");
                if(register){
                    if(secret!=confirm!.Text)throw new ArgumentException("Passwords do not match.");
                    string fullName=name!.Text;var selected=role!.SelectedIndex switch{1=>Role.Agent,2=>Role.Agency,3=>Role.SuperAdmin,_=>Role.Buyer};
                    accounts.ValidateRegistration(fullName,address,secret,selected);
                    ShowOtp(address,false,()=>{accounts.Register(fullName,address,secret,selected);Build(false,address,"Account verified successfully. Sign in with your password.");},()=>Build(true,address));
                }else{
                    SelectedUser=accounts.SignIn(address,secret);
                    DialogResult=DialogResult.OK;
                }
            }catch(Exception ex)when(ex is ArgumentException or IOException or UnauthorizedAccessException){error.Text=ex.Message;}
        };
        if(!AppMode.Live){
        form.Controls.Add(TextLabel("Quick demo access",11,true),0,i++);
        var demo1=LuxuryTheme.Columns(2);var demo2=LuxuryTheme.Columns(2);
        void Demo(TableLayoutPanel container,int col,Role r,string label){var b=AuthButton(label);b.Margin=new Padding(col==0?0:4,0,col==0?4:0,6);b.Click+=(_,_)=>{SelectedUser=new User(0,"Demo user",r,null);DialogResult=DialogResult.OK;};container.Controls.Add(b,col,0);}
        Demo(demo1,0,Role.Buyer,"Buyer");Demo(demo1,1,Role.Agent,"Seller");Demo(demo2,0,Role.Agency,"Property dealer");Demo(demo2,1,Role.SuperAdmin,"Admin");form.Controls.Add(demo1,0,i++);form.Controls.Add(demo2,0,i++);
        var footer=TextLabel("Local classroom demo • Fictional property data",9,false,WorkspaceStyle.Muted);form.Controls.Add(footer,0,i++);
        // The demo administrator has a local-only sign-in account. Public registration never creates admins.
        if(!register){var adminLink=new LinkLabel{Text="Use demo admin credentials",Dock=DockStyle.Fill,LinkColor=WorkspaceStyle.Accent,ActiveLinkColor=WorkspaceStyle.Forest,Font=new Font("Segoe UI",10),Margin=Padding.Empty};adminLink.LinkClicked+=(_,_)=>{email.Text=LocalAccountStore.DemoAdminEmail;password.Text=LocalAccountStore.DemoAdminPassword;error.Text="Local demo admin account only.";};form.RowCount++;form.RowStyles.Add(new RowStyle(SizeType.Absolute,24));form.Controls.Add(adminLink,0,i++);card.Height+=24;PositionCard();}
        }
        if(AppMode.Live&&accounts.NeedsAdministrator){form.RowCount++;form.RowStyles.Add(new RowStyle(SizeType.Absolute,43));var setup=TextLabel("First setup: create an Administrator account using your email.",10,false,WorkspaceStyle.Muted);setup.AutoEllipsis=false;form.Controls.Add(setup,0,i++);card.Height+=43;}
        // Only first-time setup (or the isolated classroom preview) exposes sender setup here.
        if(!AppMode.Live || accounts.NeedsAdministrator){
        var emailLink=new LinkLabel{Text=AppMode.Live?(EmailOtp.IsConfigured?"Email OTP enabled • Configure sender":"Configure email sender (registration only)"):EmailOtp.IsConfigured&&!forceDemoOtp?"Email OTP enabled • Configure sender":"OTP mode: local demo • Configure email sender",Dock=DockStyle.Fill,LinkColor=WorkspaceStyle.Accent,Font=new Font("Segoe UI",10),Margin=Padding.Empty};
        emailLink.LinkClicked+=async(_,_)=>{try{using var entry=new EntryForm("Configure email OTP","Test and enable");entry.TextField("Gmail sender address",Environment.GetEnvironmentVariable("HOUSINGHUB_SMTP_USER")??"",254);entry.TextField("Google App Password",length:64,secret:true);entry.Finish();if(entry.ShowDialog(this)!=DialogResult.OK)return;emailLink.Enabled=false;error.ForeColor=WorkspaceStyle.Accent;error.Text="Testing email connection…";await EmailOtp.ConfigureGmailForSession(entry.Value("Gmail sender address"),entry.Password("Google App Password"),remember:AppMode.Live&&!AppMode.Presentation);emailLink.Text="Email OTP enabled • Configure sender";error.Text="Email connection verified.";}catch(Exception ex){error.ForeColor=Color.FromArgb(160,46,40);error.Text=ex.Message;}finally{if(!emailLink.IsDisposed)emailLink.Enabled=true;}};
        form.RowCount++;form.RowStyles.Add(new RowStyle(SizeType.Absolute,27));form.Controls.Add(emailLink,0,i++);card.Height+=27;PositionCard();
        }else PositionCard();
        ActiveControl=register?name:email;
    }
    private void ShowOtp(string email,bool demoAdministrator,Action onVerified,Action onBack)
    {
        Text="Lahore Housing Hub | Verify OTP";
        foreach(var control in card.Controls.Cast<Control>().ToArray())control.Dispose();
        bool localDemo=!AppMode.Live&&(forceDemoOtp||demoAdministrator||!EmailOtp.IsConfigured);
        var rows=new[]{58,62,36,94,25,50,65,45,45,42};
        var form=LuxuryTheme.Rows(rows);form.Dock=DockStyle.Fill;card.Controls.Add(form);card.Height=rows.Sum()+8;PositionCard();
        form.Controls.Add(TextLabel("Verify your account",24,true),0,0);
        var instruction=TextLabel("Enter the six-digit verification code for:\r\n"+email,11,false,WorkspaceStyle.Muted);instruction.AutoEllipsis=false;form.Controls.Add(instruction,0,1);
        var badge=TextLabel(localDemo?"LOCAL DEMO OTP":"EMAIL OTP",10,true,WorkspaceStyle.Accent);form.Controls.Add(badge,0,2);
        var delivery=TextLabel("Preparing your verification code…",11,false,WorkspaceStyle.Muted);delivery.AutoEllipsis=false;delivery.AccessibleName="OTP delivery";form.Controls.Add(delivery,0,3);
        form.Controls.Add(TextLabel("Verification code",10,true),0,4);
        var code=Field("Six-digit code");code.MaxLength=6;code.PlaceholderText="000000";code.TextAlign=HorizontalAlignment.Center;code.Font=new Font("Segoe UI",15,FontStyle.Bold);code.KeyPress+=(_,e)=>{if(!char.IsControl(e.KeyChar)&&!char.IsDigit(e.KeyChar))e.Handled=true;};form.Controls.Add(code,0,5);
        var feedback=TextLabel("",10,false,Color.FromArgb(160,46,40));feedback.AutoEllipsis=false;form.Controls.Add(feedback,0,6);
        var verify=AuthButton("Verify OTP",true);form.Controls.Add(verify,0,7);AcceptButton=verify;
        var resend=AuthButton("Resend code");form.Controls.Add(resend,0,8);
        var back=AuthButton("Back");back.Click+=(_,_)=>onBack();form.Controls.Add(back,0,9);
        EmailOtp? otp=null;DateTime lastSent=DateTime.MinValue;
        async Task SendCode()
        {
            if(!localDemo && (DateTime.Now-lastSent).TotalSeconds<30){feedback.Text="Please wait 30 seconds before requesting another code.";return;}
            otp=null;code.Clear();feedback.Text="";resend.Enabled=verify.Enabled=back.Enabled=false;
            try{
                if(localDemo){string demoCode=System.Security.Cryptography.RandomNumberGenerator.GetInt32(0,1_000_000).ToString("D6");otp=new EmailOtp(demoCode,email);delivery.Text="Demo code: "+demoCode+"\r\nNo email was sent. This is classroom verification only.";delivery.AccessibleName="Demo OTP";}
                else{delivery.Text="Sending an email to "+email+"…";otp=await EmailOtp.Send(email);if(IsDisposed)return;delivery.Text="Code sent to your email. Check your inbox and spam folder.";}
                lastSent=DateTime.Now;feedback.Text="Valid for 5 minutes. Maximum 5 attempts.";feedback.ForeColor=WorkspaceStyle.Muted;
            }catch(Exception ex){if(!IsDisposed){delivery.Text="Could not send the verification email.";feedback.Text=AppMode.Live&&!accounts.NeedsAdministrator?"Try again or contact the administrator.":ex.Message;feedback.ForeColor=Color.FromArgb(160,46,40);}}
            finally{if(!IsDisposed&&!form.IsDisposed){resend.Enabled=back.Enabled=true;verify.Enabled=otp!=null;code.Focus();}}
        }
        verify.Click+=(_,_)=>{
            feedback.ForeColor=Color.FromArgb(160,46,40);
            if(otp==null||!otp.CanTry){feedback.Text="Code expired or attempts exhausted. Request a new code.";verify.Enabled=false;return;}
            if(code.Text.Length!=6||!code.Text.All(char.IsDigit)){feedback.Text="Enter exactly six digits.";return;}
            if(!otp.Verify(code.Text)||!otp.ConsumeVerifiedAddress(email)){feedback.Text=otp.CanTry?"Incorrect code. Try again.":"Code expired or attempts exhausted. Request a new code.";verify.Enabled=otp.CanTry;return;}
            try{onVerified();}catch(Exception ex)when(ex is ArgumentException or IOException or UnauthorizedAccessException){feedback.Text=ex.Message;verify.Enabled=false;}
        };
        resend.Click+=async(_,_)=>await SendCode();
        _=SendCode();
    }
    internal void ShowRegistration()=>Build(true);
}
