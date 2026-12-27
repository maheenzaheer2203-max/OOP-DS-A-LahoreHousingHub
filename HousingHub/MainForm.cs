using System.Data;

namespace HousingHub;

internal sealed partial class MainForm : Form
{
    private readonly HubStore store;
    private readonly User user;
    private readonly bool offlineDashboardPreview;
    public Role PreviewRole { get; private set; }
    private readonly Panel content = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly FlowLayoutPanel navigation = new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true,
        Padding = new Padding(20, 5, 20, 4), Margin = Padding.Empty,
        BackColor = WorkspaceStyle.Forest
    };
    private readonly Dictionary<Panel, Button> links = new();
    private Panel? activePage;
    private readonly ToolStripStatusLabel status = new("Ready");
    private bool busy;
    private readonly Label listingSummary = WorkspaceStyle.Label("Loading listings...");

    public MainForm(HubStore store, User user, bool localDashboardTesting = false, bool offlineDashboardPreview = false)
    {
        this.store = store;
        this.user = user;
        this.offlineDashboardPreview = offlineDashboardPreview;
        PreviewRole = user.Role;
        Text = AppMode.Presentation?"Lahore Housing Hub | CLASSROOM PRESENTATION":AppMode.Live?"Lahore Housing Hub":offlineDashboardPreview ? (user.Id==0?"Lahore Housing Hub - DASHBOARD PREVIEW":"Lahore Housing Hub") : localDashboardTesting ? "Lahore Housing Schemes Hub - LOCAL TESTING" : "Lahore Housing Schemes Hub";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1240, 795);
        if (offlineDashboardPreview) WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(930, 605);
        Font = new Font("Segoe UI", 10);
        BackColor = WorkspaceStyle.Canvas;
        ForeColor = WorkspaceStyle.Ink;

        var shell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = Padding.Empty
        };
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty,
            BackColor = Color.White, Padding = new Padding(20, 3, 20, 3)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,350));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var brand = LahoreBrand.Header();
        var signout = WorkspaceStyle.Button(offlineDashboardPreview && user.Id==0 ? "Back to sign in" : "Sign out");
        signout.Anchor = AnchorStyles.Right;
        signout.Margin = new Padding(8, 0, 0, 0);
        signout.Click += (_, _) => DialogResult = DialogResult.Retry;
        string role = user.Role switch
        {
            Role.SuperAdmin => "Administrator", Role.Agent => "Seller",
            Role.Agency => "Property dealer", Role.Buyer => "Buyer", _ => "Moderator"
        };
        var topbar = new Label
        {
            Text = AppMode.Presentation ? "Teacher presentation | Buyer | Fictional sample data" : offlineDashboardPreview && user.Id>0 ? $"{user.Name}  |  {role}  |  Local workspace" : offlineDashboardPreview ? $"{role} workspace   ·   Demo data" : localDashboardTesting ? $"LOCAL TESTING  |  {user.Name}  |  {role}" : $"{user.Name}   |   {role}", Dock = DockStyle.Fill,
            Margin = Padding.Empty, Padding = new Padding(12, 0, 24, 0),
            BackColor = Color.White, ForeColor = SearchInk,
            TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true
        };
        var strip = new StatusStrip { BackColor = Color.White, ForeColor = WorkspaceStyle.Muted, SizingGrip = false };
        strip.Items.Add(status);
        header.Controls.Add(brand, 0, 0);
        header.Controls.Add(topbar, 1, 0);
        header.Controls.Add(signout, 2, 0);
        shell.Controls.Add(header, 0, 0);
        shell.Controls.Add(navigation, 0, 1);
        shell.Controls.Add(content, 0, 2);
        shell.Controls.Add(strip, 0, 3);
        Controls.Add(shell);

        var dashboard = offlineDashboardPreview ? user.Role switch { Role.Buyer=>BuyerWorkspace(), Role.Agent=>SellerWorkspace(), Role.Agency=>DealerWorkspace(), Role.SuperAdmin=>AdminWorkspace(), _=>ProfessionalDashboard() } : ProfessionalDashboard();
        Panel marketplace = dashboard;
        if (!offlineDashboardPreview)
        {
            marketplace = Marketplace();
            if (user.ManagesListings) Listings();
            Calculator(); Development(); InquiryTab();
            if (user.ReviewsDocuments) { ReferenceTab("Schemes"); ReferenceTab("Phases"); ReferenceTab("Blocks"); }
            if (user.Role == Role.SuperAdmin) ReferenceTab("Agencies");
            if (user.Role is Role.SuperAdmin or Role.Agency) Accounts();
        }
        void ResizeNavigation()
        {
            int available = Math.Max(1, shell.ClientSize.Width - navigation.Padding.Horizontal);
            int used = 0, rows = 1;
            foreach (Control item in navigation.Controls)
            {
                int width = item.Width + item.Margin.Horizontal;
                if (used > 0 && used + width > available) { rows++; used = 0; }
                used += width;
            }
            int height = rows * 40 + navigation.Padding.Vertical;
            if (offlineDashboardPreview) height = 0;
            if (shell.RowStyles[1].Height != height) shell.RowStyles[1].Height = height;
        }
        shell.Resize += (_, _) => ResizeNavigation();
        ResizeNavigation();
        Shown += async (_, _) => await Navigate(dashboard);
    }

    private async Task Navigate(Panel page)
    {
        if (busy || page == activePage) return;
        activePage = page;
        foreach (var (section, link) in links)
        {
            bool selected = section == page;
            section.Visible = selected;
            link.BackColor = selected ? WorkspaceStyle.Accent : WorkspaceStyle.Forest;
            link.ForeColor = selected ? Color.White : Color.FromArgb(226, 235, 242);
            link.AccessibleDescription = selected ? "Current section" : "";
        }
        page.BringToFront();
        if (page.Tag is Func<Task> refresh) await Run(refresh);
    }

    private async Task Run(Func<Task> operation)
    {
        if (busy) return;
        busy = true;
        UseWaitCursor = true;
        status.Text = "Working…";
        try
        {
            await operation();
            status.Text = AppMode.Live?"Ready":offlineDashboardPreview ? "Offline preview - fictional sample data" : "Ready";
        }
        catch (Exception ex)
        {
            status.Text = "Action could not be completed";
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { busy = false; UseWaitCursor = false; }
    }

    private (Panel Page, FlowLayoutPanel Actions, DataGridView Grid) Page(string title, bool showHeading = true)
    {
        var page = new Panel
        {
            Dock = DockStyle.Fill, Visible = false, Padding = new Padding(25, 22, 25, 17),
            BackColor = WorkspaceStyle.Canvas
        };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var heading = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        heading.Controls.Add(WorkspaceStyle.Label(title, true));
        if (title == "Manage listings") heading.Controls.Add(listingSummary);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 9, 0, 9) };
        var grid = Grid();
        heading.Visible = showHeading;
        layout.Controls.Add(heading);
        layout.Controls.Add(actions);
        layout.Controls.Add(grid);
        page.Controls.Add(layout);
        content.Controls.Add(page);
        var link = new Button
        {
            Text = title, Width = TextRenderer.MeasureText(title, Font).Width + 26,
            Height = 36, TextAlign = ContentAlignment.MiddleCenter,
            FlatStyle = FlatStyle.Flat, ForeColor = Color.FromArgb(226, 235, 242), BackColor = WorkspaceStyle.Forest,
            Padding = Padding.Empty, Margin = new Padding(0, 0, 5, 4), Cursor = Cursors.Hand
        };
        link.FlatAppearance.BorderSize = 0;
        WorkspaceStyle.Round(link, 7);
        link.FlatAppearance.MouseOverBackColor = Color.FromArgb(38, 66, 85);
        link.Click += async (_, _) => await Navigate(page);
        links.Add(page, link);
        navigation.Controls.Add(link);
        return (page, actions, grid);
    }

    private static DataGridView Grid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White, BorderStyle = BorderStyle.None, RowHeadersVisible = false,
            GridColor = WorkspaceStyle.Line, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None, EnableHeadersVisualStyles = false,
            ColumnHeadersHeight = 43, RowTemplate = { Height = 43 },
            AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = WorkspaceStyle.Canvas },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = WorkspaceStyle.Header, ForeColor = WorkspaceStyle.Ink,
                SelectionBackColor = WorkspaceStyle.Header, SelectionForeColor = WorkspaceStyle.Ink,
                Padding = new Padding(7, 0, 5, 0)
            },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.White, ForeColor = SearchInk, SelectionBackColor = WorkspaceStyle.Mint,
                SelectionForeColor = WorkspaceStyle.Ink, Padding = new Padding(7, 0, 5, 0)
            }
        };
        grid.CellToolTipTextNeeded += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && grid[e.ColumnIndex, e.RowIndex].FormattedValue is string value)
                e.ToolTipText = value;
        };
        return grid;
    }

    private static void Bind(DataGridView grid, DataTable source, params string[] hidden)
    {
        grid.DataSource = source;
        foreach (DataGridViewColumn column in grid.Columns)
        {
            string name = column.Name;
            column.Visible = !hidden.Contains(name);
            column.MinimumWidth = 54;
            column.FillWeight = name switch
            {
                "Id" or "Archived" => 54,
                "Title" or "Message" or "Facilities" or "Remarks" => 180,
                "Scheme" or "Type" or "Property" or "Price (PKR)" => 151,
                "Phase" or "Block" or "Marla" => 82,
                _ => 100
            };
            if (column.ValueType == typeof(decimal))
            {
                column.DefaultCellStyle.Format = "N2";
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }
    }

    private static DataRow Selected(DataGridView grid) =>
        (grid.CurrentRow?.DataBoundItem as DataRowView)?.Row ?? throw new ArgumentException("Select a row first.");

    private void Action(FlowLayoutPanel panel, string text, Func<Task> action, bool primary = false)
    {
        var button = WorkspaceStyle.Button(text, primary);
        button.Tag = action;
        button.Click += async (_, _) => await Run(action);
        panel.Controls.Add(button);
    }

    private static IEnumerable<Choice> Choices(DataTable data, string label = "Name") =>
        data.Rows.Cast<DataRow>().Select(row => new Choice(row.Field<string>(label)!, row.Field<int>("Id")));

    private bool Confirm(EntryForm entry)
    {
        entry.Finish();
        return entry.ShowDialog(this) == DialogResult.OK;
    }

    private void ShowTable(string title, DataTable data, params string[] hidden)
    {
        using var dialog = new Form { Text = title, StartPosition = FormStartPosition.CenterParent, Size = new Size(940, 440) };
        var grid = Grid();
        dialog.Controls.Add(grid);
        Bind(grid, data, hidden);
        dialog.ShowDialog(this);
    }

    private void Listings()
    {
        var (page, actions, grid) = Page("Manage listings");
        string scheme = "", block = "", type = "";
        decimal? size = null, min = null, max = null;
        bool managed = true;
        async Task Refresh()
        {
            var data = await store.Search(user, scheme, block, type, size, min, max, managed: managed);
            Bind(grid, data, "Id", "BlockId", "Description");
            grid.Columns["Archived"]!.Visible = managed;
            string view = managed ? "Managed listings" : "All listings";
            bool filtered = scheme.Length + block.Length + type.Length > 0 || size.HasValue || min.HasValue || max.HasValue;
            string count = data.Rows.Count switch { 0 => "No matches", 1 => "1 property", var n => $"{n:N0} properties" };
            listingSummary.Text = $"{view}   /   {count}" + (filtered ? "   /   Filters applied" : "");
            if (data.Rows.Count == 0) listingSummary.Text += "   •   Try clearing filters or choosing another view.";
        }
        page.Tag = (Func<Task>)Refresh;

        Action(actions, "Filter", async () =>
        {
            using var entry = new EntryForm("Filter listings", "Search");
            entry.TextField("Scheme", scheme);
            entry.TextField("Block", block);
            entry.TextField("Property type", type);
            entry.TextField("Size in marla", size?.ToString() ?? "");
            entry.TextField("Minimum PKR", min?.ToString() ?? "");
            entry.TextField("Maximum PKR", max?.ToString() ?? "");
            decimal? Read(string name) => entry.Value(name, false) == "" ? null : entry.Amount(name);
            entry.ValidateEntries = () =>
            {
                _ = Read("Size in marla");
                if (Read("Minimum PKR") > Read("Maximum PKR")) throw new ArgumentException("Minimum price exceeds maximum price.");
            };
            if (!Confirm(entry)) return;
            scheme = entry.Value("Scheme", false);
            block = entry.Value("Block", false);
            type = entry.Value("Property type", false);
            size = Read("Size in marla");
            min = Read("Minimum PKR");
            max = Read("Maximum PKR");
            await Refresh();
        }, primary: true);
        Action(actions, "All listings", async () =>
        {
            scheme = block = type = "";
            size = min = max = null;
            managed = false;
            await Refresh();
        });
        Action(actions, "Details", () =>
        {
            ShowProperty(Selected(grid));
            return Task.CompletedTask;
        });
        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0) await Run(() => { ShowProperty(Selected(grid)); return Task.CompletedTask; });
        };
        Action(actions, "Compare selected", () =>
        {
            var rows = grid.SelectedRows.Cast<DataGridViewRow>().OrderBy(r => r.Index)
                .Select(r => ((DataRowView)r.DataBoundItem).Row).ToArray();
            if (rows.Length is < 2 or > 4) throw new ArgumentException("Select two to four listings with Ctrl-click.");
            var comparison = new DataTable();
            comparison.Columns.Add("Attribute");
            foreach (var r in rows) comparison.Columns.Add($"{r["Title"]} ({r["Id"]})");
            foreach (string name in new[] { "Scheme", "Phase", "Block", "Type", "Marla", "Price (PKR)", "Description" })
                comparison.Rows.Add(new object[] { name }.Concat(rows.Select(r => r[name])).ToArray());
            ShowTable("Compare listings", comparison);
            return Task.CompletedTask;
        });
        Action(actions, "Documents", () => DocumentDialog(Selected(grid).Field<int>("Id")));
        Action(actions, "Payment plans", async () =>
        {
            var data = await store.Plans(Selected(grid).Field<int>("Id"));
            var planChoices = Choices(data).ToArray();
            if (planChoices.Length == 0) { MessageBox.Show(this, "No payment plans have been recorded.", Text); return; }
            using var entry = new EntryForm("Select payment plan", "View estimate");
            entry.Choice("Plan", planChoices);
            if (Confirm(entry)) DisplayEstimate(data.Rows.Cast<DataRow>().Single(r => r.Field<int>("Id") == entry.Id("Plan")));
        });
        if (user.ManagesListings)
        {
            Action(actions, "My listings", async () => { managed = true; await Refresh(); });
            Action(actions, "Add listing", async () => { if (await EditProperty(null)) { managed = true; await Refresh(); } });
            Action(actions, "Edit listing", async () => { if (await EditProperty(Selected(grid))) await Refresh(); });
            Action(actions, "Manage plans", () => ManagePlans(Selected(grid)));
            Action(actions, "Listing photo", () => ChooseListingPhoto(Selected(grid).Field<int>("Id")));
        }
        UseListingMenu(actions);
    }

    private void UseListingMenu(FlowLayoutPanel toolbar)
    {
        string[] standalone = ["Filter", "All listings", "Details", "Compare selected", "Add listing"];
        var menu = new ContextMenuStrip { Font = Font };
        foreach (var button in toolbar.Controls.OfType<Button>().ToArray())
        {
            if (standalone.Contains(button.Text) || button.Tag is not Func<Task> action) continue;
            var item = new ToolStripMenuItem(button.Text);
            item.Click += async (_, _) => await Run(action);
            menu.Items.Add(item);
            button.Dispose();
        }
        var more = WorkspaceStyle.Button("More actions  ▾");
        more.AccessibleName = "More property actions";
        more.Click += (_, _) => menu.Show(more, new Point(0, more.Height));
        more.Disposed += (_, _) => menu.Dispose();
        toolbar.Controls.Add(more);
    }

    private void ShowProperty(DataRow row)
    {
        using var dialog = new Form
        {
            Text = "Property details", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(640, 310), Font = Font, BackColor = WorkspaceStyle.Canvas
        };
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, AutoScroll = true, Padding = new Padding(24)
        };
        panel.Controls.Add(WorkspaceStyle.Label(row.Field<string>("Title")!, true));
        panel.Controls.Add(WorkspaceStyle.Label($"{row["Scheme"]}  /  {row["Phase"]}  /  {row["Block"]}"));
        panel.Controls.Add(WorkspaceStyle.Label($"{row["Type"]}   •   {row.Field<decimal>("Marla"):0.##} marla"));
        panel.Controls.Add(WorkspaceStyle.Label($"PKR {row.Field<decimal>("Price (PKR)"):N2}", true));
        string description = row.Field<string>("Description")!;
        if (description.Length > 0)
        {
            var detail = WorkspaceStyle.Label(description);
            detail.MaximumSize = new Size(565, 0);
            panel.Controls.Add(detail);
        }
        var close = WorkspaceStyle.Button("Close");
        close.DialogResult = DialogResult.OK;
        panel.Controls.Add(close);
        dialog.CancelButton = close;
        dialog.Controls.Add(panel);
        dialog.ShowDialog(this);
    }

    private async Task<bool> EditProperty(DataRow? row)
    {
        using var entry = new EntryForm(row is null ? "Add listing" : "Edit listing");
        entry.Choice("Block", Choices(await store.Reference("Blocks"), "Location"), row?["BlockId"]);
        entry.TextField("Title", row?["Title"].ToString() ?? "");
        entry.TextField("Type", row?["Type"].ToString() ?? "", 80);
        entry.TextField("Size in marla", row?["Marla"].ToString() ?? "");
        entry.TextField("Price in PKR", row?["Price (PKR)"].ToString() ?? "");
        entry.TextField("Description", row?["Description"].ToString() ?? "", 1000);
        if (row is not null) entry.Choice("Visibility", [new("Active", false), new("Archived", true)], row["Archived"]);
        entry.ValidateEntries = () =>
        {
            entry.Id("Block");
            entry.Value("Title");
            entry.Value("Type");
            if (entry.Amount("Size in marla") is <= 0 or > 9_999_999_999.99m) throw new ArgumentException("Enter a valid positive size.");
            entry.Amount("Price in PKR");
        };
        if (!Confirm(entry)) return false;
        await store.SaveProperty(user, row?.Field<int>("Id"), entry.Id("Block"), entry.Value("Title"),
            entry.Value("Type"), entry.Amount("Size in marla"), entry.Amount("Price in PKR"),
            entry.Value("Description", false), row is not null && (bool)entry.Selected("Visibility")!);
        return true;
    }

    private static void EstimateFields(EntryForm entry, string price, DataRow? plan = null)
    {
        entry.TextField("Base price in PKR", plan?["BasePrice"].ToString() ?? price);
        entry.TextField("Additional charges in PKR", plan?["Charges"].ToString() ?? "0");
        entry.TextField("Down payment in PKR", plan?["DownPayment"].ToString() ?? "0");
        entry.TextField("Number of installments", plan?["Installments"].ToString() ?? "1");
        entry.Choice("Installment frequency", [new("Monthly", "Monthly"), new("Quarterly", "Quarterly"), new("Yearly", "Yearly")],
            plan?["Frequency"]);
    }

    private static Estimate ReadEstimate(EntryForm entry) =>
        Estimate.Calculate(entry.Amount("Base price in PKR"), entry.Amount("Additional charges in PKR"),
            entry.Amount("Down payment in PKR"), entry.WholeNumber("Number of installments"));

    private void Calculator()
    {
        var (_, actions, grid) = Page("Cost calculator");
        var layout = (TableLayoutPanel)grid.Parent!;
        layout.Controls.Remove(grid);
        grid.Dispose();
        var result = EstimatePanel();
        var hint = WorkspaceStyle.Label("Enter a price, charges, and payment terms to see the estimate here.");
        result.Controls.Add(hint);
        layout.Controls.Add(result, 0, 2);
        Action(actions, "New estimate", () =>
        {
            using var entry = new EntryForm("Cost and installment estimate", "Calculate");
            EstimateFields(entry, "");
            entry.ValidateEntries = () => ReadEstimate(entry);
            if (Confirm(entry))
                PopulateEstimate(result, entry.Amount("Base price in PKR"), entry.Amount("Additional charges in PKR"),
                    entry.Amount("Down payment in PKR"), entry.WholeNumber("Number of installments"),
                    (string)entry.Selected("Installment frequency")!);
            return Task.CompletedTask;
        }, primary: true);
    }

    private async Task ManagePlans(DataRow property)
    {
        int id = property.Field<int>("Id");
        using var dialog = new Form
        {
            Text = $"Manage plans for {property["Title"]}", StartPosition = FormStartPosition.CenterParent,
            Size = new Size(900, 460), Font = Font, BackColor = WorkspaceStyle.Canvas
        };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(16) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var grid = Grid();
        grid.MultiSelect = false;
        layout.Controls.Add(toolbar);
        layout.Controls.Add(grid);
        dialog.Controls.Add(layout);
        async Task Refresh() => Bind(grid, await store.Plans(id), "Id");
        void Command(string label, Func<Task> action, bool primary = false)
        {
            var button = WorkspaceStyle.Button(label, primary);
            toolbar.Controls.Add(button);
            button.Click += async (_, _) =>
            {
                toolbar.Enabled = false;
                try { await action(); }
                catch (Exception ex) { MessageBox.Show(dialog, ex.Message, dialog.Text); }
                finally { toolbar.Enabled = true; }
            };
        }

        async Task Edit(DataRow? plan)
        {
            using var entry = new EntryForm(plan is null ? "Add payment plan" : "Edit payment plan");
            entry.TextField("Plan name", plan?["Name"].ToString() ?? "");
            EstimateFields(entry, property["Price (PKR)"].ToString()!, plan);
            entry.ValidateEntries = () => { entry.Value("Plan name"); ReadEstimate(entry); };
            entry.Finish();
            if (entry.ShowDialog(dialog) != DialogResult.OK) return;
            await store.SavePlan(user, id, plan?.Field<int>("Id"), entry.Value("Plan name"),
                entry.Amount("Base price in PKR"), entry.Amount("Additional charges in PKR"),
                entry.Amount("Down payment in PKR"), entry.WholeNumber("Number of installments"),
                (string)entry.Selected("Installment frequency")!);
            await Refresh();
        }

        Command("Add plan", () => Edit(null), true);
        Command("Edit selected", () => Edit(Selected(grid)));
        Command("Remove selected", async () =>
        {
            var plan = Selected(grid);
            if (MessageBox.Show(dialog, $"Remove {plan["Name"]}?", dialog.Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            await store.RemovePlan(user, id, plan.Field<int>("Id"));
            await Refresh();
        });
        await Refresh();
        dialog.ShowDialog(this);
    }

    private static FlowLayoutPanel EstimatePanel() => new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
        AutoScroll = true, Padding = new Padding(20), BackColor = Color.White
    };

    private static void PopulateEstimate(FlowLayoutPanel panel, decimal price, decimal charges, decimal down, int count, string frequency)
    {
        var estimate = Estimate.Calculate(price, charges, down, count);
        foreach (Control control in panel.Controls.Cast<Control>().ToArray()) control.Dispose();
        panel.Controls.Add(WorkspaceStyle.Label($"Estimated total  ·  PKR {estimate.Total:N2}", true));
        panel.Controls.Add(WorkspaceStyle.Label($"Base price PKR {price:N2}   +   Entered charges PKR {charges:N2}"));
        panel.Controls.Add(WorkspaceStyle.Label($"Down payment PKR {down:N2}   /   Remaining balance PKR {estimate.Balance:N2}"));
        panel.Controls.Add(WorkspaceStyle.Label($"{count} {frequency.ToLowerInvariant()} payment(s)", true));
        if (count > 1)
            panel.Controls.Add(WorkspaceStyle.Label($"First {count - 1} installment(s)   PKR {estimate.RegularInstallment:N2} each"));
        panel.Controls.Add(WorkspaceStyle.Label($"Final installment   PKR {estimate.FinalInstallment:N2}"));
        panel.Controls.Add(WorkspaceStyle.Label("Uses fixed charges entered above. The final payment accounts for rounding."));
    }

    private void DisplayEstimate(DataRow row, IWin32Window? owner = null)
    {
        using var dialog = new Form
        {
            Text = row.Field<string>("Name") + " estimate", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(710, 355), Font = Font, BackColor = WorkspaceStyle.Canvas
        };
        var result = EstimatePanel();
        PopulateEstimate(result, row.Field<decimal>("BasePrice"), row.Field<decimal>("Charges"),
            row.Field<decimal>("DownPayment"), row.Field<int>("Installments"), row.Field<string>("Frequency")!);
        var close = WorkspaceStyle.Button("Close");
        close.DialogResult = DialogResult.OK;
        result.Controls.Add(close);
        dialog.CancelButton = close;
        dialog.Controls.Add(result);
        dialog.ShowDialog(owner ?? this);
    }

    private async Task DocumentDialog(int property, IWin32Window? owner = null)
    {
        using var dialog = new Form
        {
            Text = "Property documents and administrative review",
            Size = new Size(890, 525), StartPosition = FormStartPosition.CenterParent, Font = Font
        };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(10) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var grid = Grid();
        layout.Controls.Add(new Label { Text = "Review status records an administrative action. Verify legal title independently.", AutoSize = true });
        layout.Controls.Add(actions);
        layout.Controls.Add(grid);
        dialog.Controls.Add(layout);
        async Task Refresh() => Bind(grid, await store.Documents(user, property));
        void Button(string label, Func<Task> action)
        {
            var button = new Button { Text = label, AutoSize = true };
            actions.Controls.Add(button);
            button.Click += async (_, _) =>
            {
                actions.Enabled = false;
                try { await action(); }
                catch (Exception ex) { MessageBox.Show(dialog, ex.Message, dialog.Text); }
                finally { actions.Enabled = true; }
            };
        }
        Button("Review history", async () =>
            ShowTable("Document review history", await store.Reviews(user, Selected(grid).Field<int>("Id"))));
        if (user.ManagesListings)
            Button("Upload PDF", async () =>
            {
                using var picker = new OpenFileDialog { Filter = "PDF documents (*.pdf)|*.pdf", CheckFileExists = true };
                if (picker.ShowDialog(dialog) != DialogResult.OK) return;
                using var entry = new EntryForm("Document details");
                entry.TextField("Title", Path.GetFileNameWithoutExtension(picker.FileName));
                entry.ValidateEntries = () => entry.Value("Title");
                entry.Finish();
                if (entry.ShowDialog(dialog) != DialogResult.OK) return;
                await using var stream = File.OpenRead(picker.FileName);
                if (stream.Length is < 1 or > 10_485_760) throw new ArgumentException("Choose a PDF file no larger than 10 MB.");
                byte[] bytes = new byte[(int)stream.Length];
                await stream.ReadExactlyAsync(bytes);
                await store.Upload(user, property, entry.Value("Title"), picker.FileName, bytes);
                await Refresh();
            });
        if (user.ReviewsDocuments)
        {
            Button("Save PDF", async () =>
            {
                var file = await store.Download(user, Selected(grid).Field<int>("Id"));
                using var picker = new SaveFileDialog { Filter = "PDF documents (*.pdf)|*.pdf", FileName = file.Name };
                if (picker.ShowDialog(dialog) == DialogResult.OK) await File.WriteAllBytesAsync(picker.FileName, file.Content);
            });
            Button("Record review", async () =>
            {
                int id = Selected(grid).Field<int>("Id");
                using var entry = new EntryForm("Record administrative review");
                entry.Choice("Status", [new("Pending", "Pending"), new("Reviewed", "Reviewed"), new("Needs changes", "Needs changes")]);
                entry.TextField("Remarks", length: 1000);
                entry.ValidateEntries = () => entry.Value("Remarks");
                entry.Finish();
                if (entry.ShowDialog(dialog) != DialogResult.OK) return;
                await store.Review(user, id, (string)entry.Selected("Status")!, entry.Value("Remarks"));
                await Refresh();
            });
        }
        await Refresh();
        dialog.ShowDialog(owner ?? this);
    }

    private void Development()
    {
        var (page, actions, grid) = Page("Development");
        int block = 0;
        async Task Refresh() => Bind(grid, await store.Updates(block));
        page.Tag = (Func<Task>)Refresh;
        Action(actions, "Choose block", async () =>
        {
            using var entry = new EntryForm("View block development", "View");
            entry.Choice("Block", Choices(await store.Reference("Blocks"), "Location"), block);
            entry.ValidateEntries = () => entry.Id("Block");
            if (!Confirm(entry)) return;
            block = entry.Id("Block");
            await Refresh();
        });
        if (user.ReviewsDocuments)
            Action(actions, "Record development update", async () =>
            {
                using var entry = new EntryForm("Record development update");
                entry.Choice("Block", Choices(await store.Reference("Blocks"), "Location"), block);
                entry.DateField("Update date");
                entry.TextField("Facilities", length: 1000);
                entry.TextField("Possession");
                entry.TextField("Source", length: 240);
                entry.ValidateEntries = () => { entry.Id("Block"); entry.Value("Facilities"); entry.Value("Possession"); };
                if (!Confirm(entry)) return;
                block = entry.Id("Block");
                await store.AddUpdate(user, block, entry.Date("Update date"), entry.Value("Facilities"),
                    entry.Value("Possession"), entry.Value("Source", false));
                await Refresh();
            });
    }

    private void InquiryTab()
    {
        var (page, actions, grid) = Page("Inquiries");
        async Task Refresh() => Bind(grid, await store.Inquiries(user));
        page.Tag = (Func<Task>)Refresh;
        Action(actions, "Refresh", Refresh);
        Action(actions, "Read message", () =>
        {
            var entry = Selected(grid);
            MessageBox.Show(this, entry.Field<string>("Message"), $"Inquiry for {entry["Property"]}");
            return Task.CompletedTask;
        });
    }

    private void ReferenceTab(string kind)
    {
        var (page, actions, grid) = Page(kind);
        async Task Refresh()
        {
            string[] hidden = kind switch { "Phases" => ["SchemeId"], "Blocks" => ["PhaseId"], _ => [] };
            Bind(grid, await store.Reference(kind), hidden);
        }
        page.Tag = (Func<Task>)Refresh;
        async Task Edit(DataRow? row)
        {
            using var entry = new EntryForm(kind);
            entry.TextField("Name", row?["Name"].ToString() ?? "");
            string? parent = kind switch { "Phases" => "Scheme", "Blocks" => "Phase", _ => null };
            if (parent == "Scheme") entry.Choice(parent, Choices(await store.Reference("Schemes")), row?["SchemeId"]);
            if (parent == "Phase")
            {
                var data = await store.Reference("Phases");
                entry.Choice(parent, data.Rows.Cast<DataRow>().Select(p => new Choice($"{p["Scheme"]} / {p["Name"]}", p["Id"])), row?["PhaseId"]);
            }
            if (kind == "Agencies") entry.TextField("Contact", row?["Contact"].ToString() ?? "", 160);
            entry.ValidateEntries = () => { entry.Value("Name"); if (parent is not null) entry.Id(parent); };
            if (!Confirm(entry)) return;
            await store.SaveReference(user, kind, row?.Field<int>("Id"), entry.Value("Name"),
                parent is null ? null : entry.Id(parent), kind == "Agencies" ? entry.Value("Contact", false) : "");
            await Refresh();
        }
        Action(actions, "Add", () => Edit(null));
        Action(actions, "Edit selected", () => Edit(Selected(grid)));
        Action(actions, "Remove selected", async () =>
        {
            var row = Selected(grid);
            if (MessageBox.Show(this, $"Remove {row["Name"]}?", Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            await store.DeleteReference(user, kind, row.Field<int>("Id"));
            await Refresh();
        });
        Action(actions, "Refresh", Refresh);
    }

    private void Accounts()
    {
        var (page, actions, grid) = Page("Accounts");
        async Task Refresh() => Bind(grid, await store.Users(user));
        page.Tag = (Func<Task>)Refresh;
        Action(actions, "Create account", async () =>
        {
            using var entry = new EntryForm("Create account");
            entry.TextField("Full name");
            entry.TextField("Username", length: 80);
            entry.TextField("Email", length: 254);
            entry.TextField("Password", length: 256, secret: true);
            bool all = user.Role == Role.SuperAdmin;
            Role[] roles = all ? [Role.Buyer, Role.Agent, Role.Agency, Role.Moderator, Role.SuperAdmin] : [Role.Agent];
            entry.Choice("Role", roles.Select(role => new Choice(role switch { Role.Agent => "Seller", Role.Agency => "Property dealer", Role.SuperAdmin => "Administrator", _ => role.ToString() }, role)));
            if (all) entry.Choice("Agency", new[] { new Choice("None", null) }.Concat(Choices(await store.Reference("Agencies"))));
            entry.ValidateEntries = () =>
            {
                entry.Value("Full name");
                entry.Value("Username");
                EmailOtp.ValidateAddress(entry.Value("Email"));
                if (entry.Password("Password").Length < 12)
                    throw new ArgumentException("Use at least 12 characters for the password.");
                if (all && entry.Selected("Role") is Role.Agency && entry.Selected("Agency") is null)
                    throw new ArgumentException("Choose an agency for this account.");
            };
            if (!Confirm(entry)) return;
            await store.AddUser(user, entry.Value("Full name"), entry.Value("Username"), entry.Password("Password"),
                (Role)entry.Selected("Role")!, all ? entry.Selected("Agency") as int? : user.AgencyId, entry.Value("Email"));
            await Refresh();
        });
        Action(actions, "Enable or disable", async () =>
        {
            var row = Selected(grid);
            string verb = row.Field<bool>("Enabled") ? "Disable" : "Enable";
            if (MessageBox.Show(this, $"{verb} the account for {row["Username"]}?", Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            await store.ToggleUser(user, row.Field<int>("Id"));
            await Refresh();
        });
    }
}









