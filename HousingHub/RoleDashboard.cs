using System.Data;

namespace HousingHub;

internal sealed partial class MainForm
{
    private Panel RoleDashboard()
    {
        string title = user.Role switch
        {
            Role.Buyer => "Buyer dashboard",
            Role.Agent => "Seller dashboard",
            Role.Agency => "Dealer dashboard",
            Role.SuperAdmin => "Admin dashboard",
            _ => "Moderator dashboard"
        };
        var (page, unusedActions, grid) = Page(title, showHeading: false);
        var layout = (TableLayoutPanel)grid.Parent!;
        foreach (Control control in layout.Controls.Cast<Control>().Where(c => c != grid).ToArray())
            control.Dispose();
        layout.Controls.Remove(grid);
        layout.RowCount = 4;
        layout.RowStyles.Clear();
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 113));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Color heroColor = user.Role switch
        {
            Role.Buyer => Color.FromArgb(23, 72, 55),
            Role.Agent => Color.FromArgb(116, 68, 36),
            Role.Agency => Color.FromArgb(32, 68, 101),
            _ => Color.FromArgb(57, 50, 82)
        };
        var hero = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12), BackColor = heroColor };
        WorkspaceStyle.Round(hero, 12);
        var heading = new Label
        {
            Text = title, Font = new Font("Segoe UI", 25, FontStyle.Bold), ForeColor = Color.White,
            AutoSize = true, Location = new Point(20, 12)
        };
        var welcome = new Label
        {
            Text = offlineDashboardPreview ? "Dashboard preview - fictional sample data" : $"Welcome, {user.Name}", Font = new Font("Segoe UI", 11), ForeColor = Color.White,
            AutoSize = false, AutoEllipsis = true, Location = new Point(24, 61), Height = 26
        };
        hero.Resize += (_, _) => welcome.Width = Math.Max(100, hero.Width - 48);
        hero.Controls.Add(heading);
        hero.Controls.Add(welcome);
        layout.Controls.Add(hero, 0, 0);

        var metrics = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 3,
            Margin = new Padding(0, 0, 0, 10)
        };
        var values = new Label[3];
        var captions = new Label[3];
        for (int i = 0; i < 3; i++)
        {
            metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0, 0, i == 2 ? 0 : 10, 0) };
            WorkspaceStyle.Round(card, 10);
            captions[i] = new Label
            {
                AutoSize = false, AutoEllipsis = true, ForeColor = WorkspaceStyle.Muted,
                Location = new Point(14, 13), Height = 22, Font = new Font("Segoe UI", 10)
            };
            values[i] = new Label
            {
                Text = "...", AutoSize = false, AutoEllipsis = true, ForeColor = heroColor,
                Location = new Point(14, 38), Height = 40, Font = new Font("Segoe UI", 23, FontStyle.Bold)
            };
            Label caption = captions[i], value = values[i];
            card.Resize += (_, _) => caption.Width = value.Width = Math.Max(40, card.Width - 28);
            card.Controls.Add(caption);
            card.Controls.Add(value);
            metrics.Controls.Add(card, i, 0);
        }
        layout.Controls.Add(metrics, 0, 1);

        var commands = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 3) };
        void Link(string label, string target, bool primary = false)
        {
            var button = WorkspaceStyle.Button(label, primary);
            if (offlineDashboardPreview) button.Enabled = false;
            button.Click += async (_, _) =>
            {
                var destination = links.FirstOrDefault(pair => pair.Value.Text == target).Key;
                if (destination is not null) await Navigate(destination);
            };
            commands.Controls.Add(button);
        }
        switch (user.Role)
        {
            case Role.Buyer:
                Link("Explore properties", "Explore properties", true);
                Link("Calculate installments", "Cost calculator");
                Link("My inquiries", "Inquiries");
                break;
            case Role.Agent:
                Link("Manage my listings", "Manage listings", true);
                Link("Buyer inquiries", "Inquiries");
                Link("Explore market", "Explore properties");
                break;
            case Role.Agency:
                Link("Manage agency listings", "Manage listings", true);
                Link("Manage agents", "Accounts");
                Link("Agency inquiries", "Inquiries");
                break;
            default:
                Link("Manage listings", "Manage listings", true);
                Link("Housing schemes", "Schemes");
                if (user.Role == Role.SuperAdmin)
                {
                    Link("Manage accounts", "Accounts");
                    Link("Manage dealers", "Agencies");
                }
                break;
        }
        layout.Controls.Add(commands, 0, 2);
        var preview = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.White, Padding = new Padding(14), Margin = Padding.Empty };
        WorkspaceStyle.Round(preview, 10);
        preview.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        preview.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var previewTitle = WorkspaceStyle.Label("", true);
        previewTitle.Font = new Font("Segoe UI", 15, FontStyle.Bold);
        preview.Controls.Add(previewTitle, 0, 0);
        grid.MultiSelect = false;
        preview.Controls.Add(grid, 0, 1);
        layout.Controls.Add(preview, 0, 3);

        void Metric(int index, string label, int count)
        {
            captions[index].Text = label;
            values[index].Text = count.ToString("N0");
        }
        async Task Refresh()
        {
            if (offlineDashboardPreview)
            {
                DataTable Sample(string[] columns, params string[][] rows)
                {
                    var table = new DataTable();
                    foreach (string column in columns) table.Columns.Add(column);
                    foreach (string[] row in rows) table.Rows.Add(row);
                    return table;
                }
                DataTable data;
                switch (user.Role)
                {
                    case Role.Buyer:
                        Metric(0, "Available properties", 384); Metric(1, "Saved properties", 3); Metric(2, "My inquiries", 2);
                        previewTitle.Text = "Saved properties";
                        data = Sample(["Property", "Scheme", "Block", "Area", "Price (PKR)"],
                            ["Modern 5 Marla House", "Park View", "A", "5 marla", "18,500,000"],
                            ["Residential plot", "Green Valley", "C", "10 marla", "7,200,000"],
                            ["Two-bedroom apartment", "Lake View", "B", "4 marla", "12,000,000"]);
                        break;
                    case Role.Agent:
                        Metric(0, "Active listings", 18); Metric(1, "Archived listings", 4); Metric(2, "Buyer inquiries", 7);
                        previewTitle.Text = "Recent buyer inquiries";
                        data = Sample(["Property", "Buyer", "Message", "Status"],
                            ["Modern 5 Marla House", "Demo buyer 1", "Is a viewing available?", "New"],
                            ["Residential plot", "Demo buyer 2", "Please share payment details.", "Replied"],
                            ["Apartment", "Demo buyer 3", "Is this property still available?", "New"]);
                        break;
                    case Role.Agency:
                        Metric(0, "Active agents", 6); Metric(1, "Active agency listings", 42); Metric(2, "Agency inquiries", 13);
                        previewTitle.Text = "Agency team";
                        data = Sample(["Name", "Username", "Status"], ["Demo agent 1", "agent-demo-1", "Active"], ["Demo agent 2", "agent-demo-2", "Active"], ["Demo agent 3", "agent-demo-3", "Active"]);
                        break;
                    default:
                        Metric(0, "Active listings", 384); Metric(1, "Pending document reviews", 12);
                        Metric(2, user.Role == Role.SuperAdmin ? "User accounts" : "Housing schemes", user.Role == Role.SuperAdmin ? 58 : 8);
                        previewTitle.Text = "Pending document reviews";
                        data = Sample(["Property", "Scheme", "Document", "Status"],
                            ["Residential plot", "Green Valley", "Ownership document", "Pending"],
                            ["Five Marla House", "Park View", "Sale agreement", "Pending"],
                            ["Commercial unit", "Lake View", "Approval document", "Pending"]);
                        break;
                }
                Bind(grid, data);
                return;
            }
            if (user.Role == Role.Buyer)
            {
                var all = await store.Search(user);
                var saved = await store.Search(user, favourites: true);
                var inquiries = await store.Inquiries(user);
                Metric(0, "Available properties", all.Rows.Count);
                Metric(1, "Saved properties", saved.Rows.Count);
                Metric(2, "My inquiries", inquiries.Rows.Count);
                previewTitle.Text = saved.Rows.Count == 0 ? "Saved properties — browse to add favourites" : "Saved properties";
                Bind(grid, saved, "Id", "BlockId", "Archived", "Description");
            }
            else if (user.Role == Role.Agent)
            {
                var listings = await store.Search(user, managed: true);
                var inquiries = await store.Inquiries(user);
                int active = listings.Rows.Cast<DataRow>().Count(row => !row.Field<bool>("Archived"));
                Metric(0, "Active listings", active);
                Metric(1, "Archived listings", listings.Rows.Count - active);
                Metric(2, "Buyer inquiries", inquiries.Rows.Count);
                previewTitle.Text = inquiries.Rows.Count == 0 ? "Buyer inquiries — none yet" : "Recent buyer inquiries";
                Bind(grid, inquiries, "Id");
            }
            else if (user.Role == Role.Agency)
            {
                var listings = await store.Search(user, managed: true);
                var accounts = await store.Users(user);
                var inquiries = await store.Inquiries(user);
                Metric(0, "Active agents", accounts.Rows.Cast<DataRow>().Count(row => row.Field<bool>("Enabled")));
                Metric(1, "Active agency listings", listings.Rows.Cast<DataRow>().Count(row => !row.Field<bool>("Archived")));
                Metric(2, "Agency inquiries", inquiries.Rows.Count);
                previewTitle.Text = accounts.Rows.Count == 0 ? "Agent team — add your first agent" : "Agency team";
                Bind(grid, accounts, "Id", "Role", "Agency");
            }
            else
            {
                var listings = await store.Search(user, managed: true);
                var documents = await store.PendingDocuments(user);
                Metric(0, "Active listings", listings.Rows.Cast<DataRow>().Count(row => !row.Field<bool>("Archived")));
                Metric(1, "Pending document reviews", documents.Rows.Count);
                if (user.Role == Role.SuperAdmin)
                    Metric(2, "User accounts", (await store.Users(user)).Rows.Count);
                else
                    Metric(2, "Housing schemes", (await store.Reference("Schemes")).Rows.Count);
                previewTitle.Text = documents.Rows.Count == 0 ? "Document review queue — all clear" : "Pending document reviews";
                Bind(grid, documents, "Id", "PropertyId");
            }
        }

        grid.CellDoubleClick += async (_, e) =>
        {
            if (offlineDashboardPreview || e.RowIndex < 0) return;
            await Run(async () =>
            {
                var row = Selected(grid);
                switch (user.Role)
                {
                    case Role.Buyer:
                        await OpenMarketProperty(row);
                        break;
                    case Role.Agent:
                        MessageBox.Show(this, row.Field<string>("Message"), "Buyer inquiry");
                        break;
                    case Role.Agency:
                        MessageBox.Show(this, $"{row["Name"]} · {row["Username"]}", "Agent");
                        break;
                    default:
                        await DocumentDialog(row.Field<int>("PropertyId"));
                        await Refresh();
                        break;
                }
            });
        };
        page.Tag = (Func<Task>)Refresh;
        return page;
    }
}

