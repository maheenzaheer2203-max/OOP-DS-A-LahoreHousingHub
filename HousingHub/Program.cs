namespace HousingHub;

internal sealed class EntryForm : Form
{
    private readonly TableLayoutPanel fields = new() { Dock = DockStyle.Top, ColumnCount = 2, AutoSize = true };
    private readonly Dictionary<string, Control> controls = new();
    private readonly Button save = WorkspaceStyle.Button("Save", true);

    public EntryForm(string title, string verb = "Save")
    {
        Text = title;
        ClientSize = new Size(560, 300);
        AutoSize = false;
        AutoScroll = true;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        Font = new Font("Segoe UI", 10);
        Padding = new Padding(22);
        BackColor = WorkspaceStyle.Canvas;
        ForeColor = WorkspaceStyle.Ink;
        fields.MinimumSize = new Size(500, 0);
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        Controls.Add(fields);
        save.Text = verb;
        AcceptButton = save;
        save.Click += (_, _) =>
        {
            try { ValidateEntries?.Invoke(); DialogResult = DialogResult.OK; }
            catch (ArgumentException ex) { MessageBox.Show(this, ex.Message, Text); }
        };
    }

    public Action? ValidateEntries { get; set; }
    public void Finish()
    {
        var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        actions.Controls.Add(save);
        var cancel = WorkspaceStyle.Button("Cancel");
        cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(cancel);
        CancelButton = cancel;
        fields.Controls.Add(actions, 1, fields.RowCount++);
        int preferredHeight = fields.GetPreferredSize(new Size(ClientSize.Width - Padding.Horizontal, 0)).Height;
        ClientSize = new Size(560, Math.Clamp(Math.Max(preferredHeight + Padding.Vertical + 12, fields.RowCount * 40 + 55), 160, Screen.PrimaryScreen!.WorkingArea.Height - 100));
    }

    private void Add(string name, Control input)
    {
        controls.Add(name, input);
        input.Dock = DockStyle.Fill;
        input.Margin = new Padding(3, 4, 3, 7);
        int row = fields.RowCount++;
        fields.Controls.Add(new Label { Text = name, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        fields.Controls.Add(input, 1, row);
    }

    public void TextField(string name, string value = "", int length = 120, bool secret = false)
    {
        Add(name, new TextBox { Text = value, MaxLength = length, UseSystemPasswordChar = secret });
    }

    public void Choice(string name, IEnumerable<Choice> choices, object? selected = null)
    {
        var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = "Label" };
        foreach (var choice in choices) box.Items.Add(choice);
        if (box.Items.Count > 0)
        {
            box.SelectedIndex = 0;
            for (int i = 0; i < box.Items.Count; i++)
                if (box.Items[i] is Choice item && Equals(item.Value, selected)) box.SelectedIndex = i;
        }
        Add(name, box);
    }

    public void DateField(string name) => Add(name, new DateTimePicker { Format = DateTimePickerFormat.Short });
    public DateTime Date(string name) => ((DateTimePicker)controls[name]).Value;
    public object? Selected(string name) => (((ComboBox)controls[name]).SelectedItem as Choice)?.Value;
    public int Id(string name) => Selected(name) is int id ? id : throw new ArgumentException($"Choose a value for {name}.");
    public string Value(string name, bool required = true)
    {
        var value = controls[name].Text.Trim();
        return !required || value.Length > 0 ? value : throw new ArgumentException($"Enter {name}.");
    }

    public string Password(string name) => controls[name].Text;
    public decimal Amount(string name)
    {
        if (!decimal.TryParse(Value(name), out decimal value) || value < 0 ||
            value > 9_999_999_999_999_999.99m || decimal.Round(value, 2) != value)
            throw new ArgumentException($"Enter a non-negative number with up to two decimals for {name}.");
        return value;
    }

    public int WholeNumber(string name) =>
        int.TryParse(Value(name), out int value) ? value : throw new ArgumentException($"Enter a whole number for {name}.");
}

internal sealed record Choice(string Label, object? Value);

internal static class Program
{
#if DEBUG && LOCAL_DASHBOARD_TESTING
    internal const bool LocalDashboardTesting = true;
#else
    internal const bool LocalDashboardTesting = false;
#endif

#if OFFLINE_DASHBOARD_GALLERY
    // Isolated classroom account: only fictional buyer records, no access to actual accounts or OTPs.
    private static void RunTeacherBuyer()
    {
        AppMode.Presentation=true;
        AppMode.Live=true;
        const string email="presentation@housinghub.example";
        const string password="Classroom@2026";
        var accounts=new LocalAccountStore(Path.Combine(AppMode.DataDirectory,"local-accounts.json"));
        if(!accounts.Accounts.Any(a=>a.Email==email))
            accounts.Register("Teacher presentation",email,password,Role.Buyer);
        while(true)
        {
            User? selected=null;
            using(var login=new EntryForm("Classroom presentation | Sample data only","Sign in"))
            {
                login.TextField("Email",email,254);
                login.TextField("Password",length:128,secret:true);
                login.ValidateEntries=()=>{
                    if(!login.Value("Email").Equals(email,StringComparison.OrdinalIgnoreCase))
                        throw new ArgumentException("Use the classroom presentation account.");
                    selected=accounts.SignIn(email,login.Password("Password"));
                    if(selected.Role!=Role.Buyer)throw new ArgumentException("Only the classroom buyer is available.");
                };
                login.Finish();
                if(login.ShowDialog()!=DialogResult.OK||selected==null)return;
            }
            AppMode.Live=false;
            using var dashboard=new MainForm(new HubStore(""),selected,offlineDashboardPreview:true);
            if(dashboard.ShowDialog()!=DialogResult.Retry)return;
        }
    }
#endif

    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
#if OFFLINE_DASHBOARD_GALLERY
        if(args.Contains("--teacher-buyer")){RunTeacherBuyer();return;}
        AppMode.Live=true;
        if(!args.Contains("--skip-intro")){using var intro=new HousingIntroForm();intro.ShowDialog();}
        while(true)
        {
            User selected;
            try{
                using var welcome=new HousingAuthForm(new LocalAccountStore());
                if(welcome.ShowDialog()!=DialogResult.OK||welcome.SelectedUser==null)return;
                selected=welcome.SelectedUser;
            }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException){MessageBox.Show("Could not open the account data. "+ex.Message,"Lahore Housing Hub");return;}
            using var dashboard=new MainForm(new HubStore(""),selected,offlineDashboardPreview:true);
            if(dashboard.ShowDialog()!=DialogResult.Retry)return;
        }
#else
        using var startup = new StartupForm(LocalDashboardTesting);
        if (startup.ShowDialog() != DialogResult.OK) return;
        while (true)
        {
            using var login = new LoginForm(startup.Store!, LocalDashboardTesting);
            if (login.ShowDialog() != DialogResult.OK) return;
            using var main = new MainForm(startup.Store!, login.User!, LocalDashboardTesting);
            if (main.ShowDialog() != DialogResult.Retry) return;
        }
#endif
    }
}

internal sealed class StartupForm : Form
{
    public HubStore? Store { get; private set; }

    public StartupForm(bool localDashboardTesting = false)
    {
        Text = localDashboardTesting ? "Connect to local dashboard testing" : "Connect to Lahore Housing Schemes Hub";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(640, 145);
        Font = new Font("Segoe UI", 10);
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), FlowDirection = FlowDirection.TopDown };
        var connection = new TextBox
        {
            Width = 594,
            UseSystemPasswordChar = true,
            Text = Environment.GetEnvironmentVariable("HOUSINGHUB_CONNECTION") ??
                @"Server=.\SQLEXPRESS;Database=LahoreHousingHub;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=5"
        };
        var button = WorkspaceStyle.Button("Connect", true);
        panel.Controls.Add(new Label { Text = "SQL Server connection string", AutoSize = true });
        panel.Controls.Add(connection);
        panel.Controls.Add(button);
        Controls.Add(panel);
        AcceptButton = button;
        button.Click += async (_, _) =>
        {
            button.Enabled = false;
            try
            {
                if (localDashboardTesting) ValidateLocalTestingConnection(connection.Text);
                Store = new HubStore(connection.Text.Trim());
                await Store.Initialize();
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex) { MessageBox.Show(this, "Could not initialize the database. Check the connection and setup instructions.\n\n" + ex.Message, Text); }
            finally { button.Enabled = true; }
        };
    }

    internal static void ValidateLocalTestingConnection(string connectionString)
    {
        var settings = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString);
        string server = settings.DataSource.Split('\\')[0].Trim();
        bool local = new[] { ".", "(local)", "localhost", "127.0.0.1" }
            .Contains(server, StringComparer.OrdinalIgnoreCase);
        bool lab = settings.InitialCatalog.Equals("LahoreHousingHub", StringComparison.OrdinalIgnoreCase)
            || settings.InitialCatalog.StartsWith("HousingHub_Check", StringComparison.OrdinalIgnoreCase);
        if (!local || !lab || !settings.IntegratedSecurity)
            throw new ArgumentException("Local dashboard testing requires a local lab database with Windows authentication.");
    }
}

internal sealed class LoginForm : Form
{
    public User? User { get; private set; }

    private readonly HubStore store;
    private readonly bool localDashboardTesting;
    private readonly Button signIn = WorkspaceStyle.Button("Sign in", true);
    private readonly Button register = WorkspaceStyle.Button("Create account");
    private readonly Button emailSetup = WorkspaceStyle.Button("Configure email");
    private readonly Label status = new() { AutoSize = true, MaximumSize = new Size(440, 0) };
    private readonly Label mailStatus = new() { AutoSize = true, MaximumSize = new Size(440, 0), ForeColor = WorkspaceStyle.Muted };
    private bool setup;

    public LoginForm(HubStore store, bool localDashboardTesting = false)
    {
        this.store = store;
        this.localDashboardTesting = localDashboardTesting;
        Text = localDashboardTesting ? "Lahore Housing Hub - LOCAL TESTING" : "Lahore Housing Schemes Hub";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(530, 265);
        Font = new Font("Segoe UI", 10);
        BackColor = WorkspaceStyle.Canvas;
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(22), FlowDirection = FlowDirection.TopDown,
            WrapContents = false, AutoScroll = true
        };
        panel.Controls.Add(new Label { Text = "Lahore Housing Schemes Hub", AutoSize = true, Font = new Font("Segoe UI", 17, FontStyle.Bold), ForeColor = WorkspaceStyle.Ink });
        status.Text = "Checking database...";
        panel.Controls.Add(status);
        panel.Controls.Add(mailStatus);
        var actions = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 14, 0, 0) };
        actions.Controls.Add(signIn);
        actions.Controls.Add(register);
        actions.Controls.Add(emailSetup);
        panel.Controls.Add(actions);
        Controls.Add(panel);
        AcceptButton = signIn;
        SetBusy(true);
        Shown += async (_, _) =>
        {
            try { await RefreshMode(); SetBusy(false); }
            catch (Exception ex) { status.Text = "Database check failed: " + ex.Message; emailSetup.Enabled = true; }
        };
        signIn.Click += async (_, _) => await Run(SignIn);
        register.Click += async (_, _) => await Run(CreateAccount);
        emailSetup.Click += async (_, _) => await Run(async () => { await ConfigureEmail(); });
        RefreshMailStatus();
        if (localDashboardTesting) { emailSetup.Visible = false; register.Visible = false; }
    }

    private void SetBusy(bool busy)
    {
        signIn.Enabled = register.Enabled = emailSetup.Enabled = !busy;
    }

    private async Task RefreshMode()
    {
        setup = await store.NeedsSetup();
        signIn.Visible = !setup;
        register.Text = setup ? "Create administrator" : "Create account";
        status.Text = localDashboardTesting
            ? (setup ? "No existing accounts. Use the normal app to create the first account." : "Sign in with an existing username and password to review dashboards.")
            : (setup ? "Create the first administrator account." : "Sign in or create a buyer account.");
        AcceptButton = setup ? (localDashboardTesting ? null : register) : signIn;
        RefreshMailStatus();
    }

    private async Task Run(Func<Task> action)
    {
        SetBusy(true);
        try { await action(); }
        catch (Exception ex) { status.Text = "Action did not complete. " + ex.Message; MessageBox.Show(this, ex.Message, Text); }
        finally { SetBusy(false); }
    }

    private void RefreshMailStatus()
    {
        mailStatus.Text = localDashboardTesting ? "LOCAL TESTING ONLY - OTP is skipped; account roles and passwords are checked." : EmailOtp.IsConfigured
            ? "Email sender configured for this session."
            : "Email verification needs a sender. Choose Configure email to set it up.";
    }

    private async Task<bool> ConfigureEmail()
    {
        using var entry = new EntryForm("Configure verification email", "Test and enable");
        entry.TextField("Gmail sender address", Environment.GetEnvironmentVariable("HOUSINGHUB_SMTP_USER") ?? "", 254);
        entry.TextField("Google App Password", length: 64, secret: true);
        entry.ValidateEntries = () =>
        {
            EmailOtp.ValidateAddress(entry.Value("Gmail sender address"));
            if (entry.Password("Google App Password").Count(c => !char.IsWhiteSpace(c)) != 16)
                throw new ArgumentException("Use the 16-character Google App Password, not your normal Gmail password.");
        };
        entry.Finish();
        if (entry.ShowDialog(this) != DialogResult.OK) return false;
        status.Text = "Testing Gmail connection...";
        await EmailOtp.ConfigureGmailForSession(entry.Value("Gmail sender address"), entry.Password("Google App Password"));
        RefreshMailStatus();
        status.Text = "Email connection verified. You can sign in or create an account.";
        return true;
    }

    private async Task<bool> EnsureEmailConfigured() => EmailOtp.IsConfigured || await ConfigureEmail();

    private async Task CreateAccount()
    {
        bool administrator = setup;
        using var entry = new EntryForm(administrator ? "Create administrator" : "Create buyer account", "Send email OTP");
        entry.TextField("Full name");
        entry.TextField("Username", length: 80);
        entry.TextField("Email", length: 254);
        entry.TextField("Password", length: 256, secret: true);
        entry.TextField("Confirm password", length: 256, secret: true);
        entry.ValidateEntries = () =>
        {
            entry.Value("Full name");
            entry.Value("Username");
            EmailOtp.ValidateAddress(entry.Value("Email"));
            if (entry.Password("Password").Length < 12)
                throw new ArgumentException("Use at least 12 characters for the password.");
            if (entry.Password("Password") != entry.Password("Confirm password"))
                throw new ArgumentException("Passwords do not match.");
        };
        entry.Finish();
        if (entry.ShowDialog(this) != DialogResult.OK) return;
        string name = entry.Value("Full name");
        string username = entry.Value("Username");
        string email = entry.Value("Email");
        string password = entry.Password("Password");
        if (!await EnsureEmailConfigured()) { status.Text = "Email setup cancelled. No account has been created."; return; }
        if (!administrator) await store.ReserveRegistrationOtp(username, email);
        var verification = await VerifyEmail(email);
        if (verification is null) return;
        if (administrator)
        {
            if (!verification.ConsumeVerifiedAddress(email)) return;
            await store.AddUser(null, name, username, password, Role.SuperAdmin, null, email);
        }
        else await store.RegisterBuyer(name, username, password, email, verification);

        await RefreshMode();
        status.Text = "Account created and email verified. Sign in to continue.";
        MessageBox.Show(this, "Your account is ready. Sign in using your username and password.", Text);
    }

    private async Task SignIn()
    {
        using var entry = new EntryForm("Sign in", "Continue");
        entry.TextField("Username", length: 80);
        entry.TextField("Password", length: 256, secret: true);
        entry.ValidateEntries = () =>
        {
            entry.Value("Username");
            if (entry.Password("Password").Length == 0) throw new ArgumentException("Enter your password.");
        };
        entry.Finish();
        if (entry.ShowDialog(this) != DialogResult.OK) return;
        string username = entry.Value("Username");
        string password = entry.Password("Password");
        var candidate = await store.SignIn(username, password);
        if (candidate is null) { status.Text = "The username or password is incorrect."; return; }
#if DEBUG && LOCAL_DASHBOARD_TESTING
        if (localDashboardTesting)
        {
            User = candidate;
            DialogResult = DialogResult.OK;
            return;
        }
#endif
        if (!await EnsureEmailConfigured()) { status.Text = "Email setup cancelled. Sign-in has not completed."; return; }
        string email = await store.ReserveOtp(candidate);
        var verification = await VerifyEmail(email);
        if (verification?.ConsumeVerifiedAddress(email) != true) return;
        User = await store.SignIn(username, password);
        if (User is not null) DialogResult = DialogResult.OK;
    }

    private async Task<EmailOtp?> VerifyEmail(string email)
    {
        status.Text = "Sending verification code...";
        var otp = await EmailOtp.Send(email);
        status.Text = "Verification code sent. Check your inbox.";
        while (otp.CanTry)
        {
            using var dialog = new EntryForm("Verify email address", "Verify");
            dialog.TextField("Six-digit code", length: 6, secret: true);
            dialog.Finish();
            if (dialog.ShowDialog(this) != DialogResult.OK) { status.Text = "Verification cancelled. Sign in or create an account again."; return null; }
            if (otp.Verify(dialog.Value("Six-digit code", false))) return otp;
            MessageBox.Show(this, "Incorrect or expired code.", Text);
        }
        status.Text = "Verification ended. Try again to request a new code.";
        return null;
    }
}


