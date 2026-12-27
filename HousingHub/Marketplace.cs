using System.Data;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace HousingHub;

internal sealed partial class MainForm
{
    private const int PropertiesPerPage = 12;

    private Panel Marketplace()
    {
        var (page, toolbar, grid) = Page("Explore properties", showHeading: false);
        var layout = (TableLayoutPanel)grid.Parent!;
        layout.Controls.Remove(grid);
        grid.Dispose();
        layout.Controls.Remove(toolbar);
        toolbar.Dispose();
        foreach (Control old in layout.Controls.Cast<Control>().ToArray()) old.Dispose();
        page.Padding = new Padding(22, 16, 22, 12);
        layout.RowStyles[0] = new RowStyle(SizeType.Absolute, 174);
        layout.RowStyles[1] = new RowStyle(SizeType.AutoSize);

        var hero = new Panel
        {
            Dock = DockStyle.Fill, BackColor = WorkspaceStyle.Forest,
            Margin = new Padding(0, 0, 0, 14)
        };
        WorkspaceStyle.Round(hero, 13);
        var banner = MarketAsset("neighborhood");
        if (banner is not null) hero.Disposed += (_, _) => banner.Dispose();
        hero.Paint += (_, e) =>
        {
            Rectangle bounds = hero.ClientRectangle;
            if (bounds.Width == 0 || bounds.Height == 0) return;
            if (banner is not null) DrawCover(e.Graphics, banner, bounds);
            using var shade = new LinearGradientBrush(bounds, Color.FromArgb(245, 19, 42, 58),
                Color.FromArgb(50, 19, 42, 58), LinearGradientMode.Horizontal);
            e.Graphics.FillRectangle(shade, bounds);
        };
        var place = new Label
        {
            Text = "LAHORE  /  PROPERTY MARKETPLACE", AutoSize = true, BackColor = Color.Transparent,
            ForeColor = Color.FromArgb(195, 235, 230), Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Location = new Point(23, 20)
        };
        var headline = new Label
        {
            Text = "Find a place to call yours", AutoSize = true, BackColor = Color.Transparent,
            ForeColor = Color.White, Font = new Font("Segoe UI", 27, FontStyle.Bold),
            Location = new Point(21, 40)
        };
        var search = new TextBox
        {
            PlaceholderText = "Search by property, scheme or block", AccessibleName = "Search properties",
            MaxLength = 120, Font = new Font("Segoe UI", 12), Width = 310, Margin = new Padding(0, 6, 10, 0)
        };
        var kind = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Property type",
            Width = 132, Margin = new Padding(0, 7, 10, 0)
        };
        kind.Items.AddRange(["Any type", "Residential Plot", "House", "Apartment", "Commercial"]);
        kind.SelectedIndex = 0;
        var searchBar = new FlowLayoutPanel
        {
            Location = new Point(24, 103), BackColor = Color.White, AutoSize = true,
            WrapContents = false, Padding = new Padding(10, 6, 2, 0)
        };
        WorkspaceStyle.Round(searchBar, 8);
        searchBar.Controls.Add(search);
        searchBar.Controls.Add(kind);
        hero.Controls.Add(place);
        hero.Controls.Add(headline);
        hero.Controls.Add(searchBar);
        layout.Controls.Add(hero, 0, 0);
        hero.Resize += (_, _) => search.Width = Math.Clamp(hero.Width - 340, 185, 510);

        var filters = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 1, 0, 6) };
        var counts = WorkspaceStyle.Label("Loading properties...");
        counts.Margin = new Padding(0, 7, 14, 8);
        counts.Font = new Font("Segoe UI", 12, FontStyle.Bold);
        counts.ForeColor = WorkspaceStyle.Ink;
        filters.Controls.Add(counts);
        var sort = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Sort properties",
            Width = 140, Margin = new Padding(0, 6, 8, 0)
        };
        sort.Items.AddRange(["Catalog order", "Price: low to high", "Price: high to low", "Largest first"]);
        sort.SelectedIndex = 0;
        filters.Controls.Add(sort);
        var tools = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoSize = true };
        var shortcuts = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 0, 0, 2) };
        tools.Controls.Add(shortcuts);
        tools.Controls.Add(filters);
        layout.Controls.Add(tools, 0, 1);
        var results = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        results.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 214));
        results.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.Controls.Add(results, 0, 2);
        var filterPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, BackColor = Color.White,
            Padding = new Padding(13, 13, 10, 10), Margin = new Padding(0, 0, 12, 0)
        };
        WorkspaceStyle.Round(filterPanel, 10);
        var filterTitle = WorkspaceStyle.Label("Refine search", true);
        filterTitle.Font = new Font("Segoe UI", 14, FontStyle.Bold);
        filterPanel.Controls.Add(filterTitle);
        TextBox FilterField(string label, string placeholder)
        {
            var caption = WorkspaceStyle.Label(label);
            caption.ForeColor = WorkspaceStyle.Ink;
            caption.Margin = new Padding(1, 8, 0, 3);
            filterPanel.Controls.Add(caption);
            var input = new TextBox { Width = 164, PlaceholderText = placeholder, AccessibleName = label, MaxLength = 120, Margin = new Padding(0, 0, 0, 3) };
            filterPanel.Controls.Add(input);
            return input;
        }
        var schemeInput = FilterField("Housing scheme", "Any scheme");
        var blockInput = FilterField("Block", "Any block");
        var sizeInput = FilterField("Area (marla)", "Any size");
        var minInput = FilterField("Minimum price (PKR)", "No minimum");
        var maxInput = FilterField("Maximum price (PKR)", "No maximum");
        results.Controls.Add(filterPanel, 0, 0);
        var gallery = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 0, 10, 0), BackColor = WorkspaceStyle.Canvas
        };
        results.Controls.Add(gallery, 1, 0);

        bool savedOnly = false;
        decimal? min = null, max = null, size = null;
        string scheme = "", block = "";
        int offset = 0;
        int total = 0;
        var selection = new Dictionary<int, DataRow>();
        var compare = WorkspaceStyle.Button("Compare (0)");
        compare.Enabled = false;
        compare.Click += async (_, _) => await Run(() =>
        {
            ShowMarketComparison(selection.Values);
            return Task.CompletedTask;
        });
        var savedButton = WorkspaceStyle.Button("Saved");
        var previous = WorkspaceStyle.Button("‹");
        var next = WorkspaceStyle.Button("›");
        previous.Padding = next.Padding = new Padding(4, 0, 4, 0);
        previous.MinimumSize = next.MinimumSize = new Size(34, 36);
        previous.AccessibleName = "Previous page";
        next.AccessibleName = "Next page";
        var quickTypes = new List<Button>();
        foreach (string name in new[] { "All properties", "Plots", "Houses", "Apartments", "Commercial" })
        {
            int index = quickTypes.Count;
            var shortcut = WorkspaceStyle.Button(name);
            shortcut.FlatAppearance.BorderSize = 0;
            WorkspaceStyle.Round(shortcut, 7);
            shortcut.Click += async (_, _) => await Run(async () => { kind.SelectedIndex = index; await Search(); });
            quickTypes.Add(shortcut);
            shortcuts.Controls.Add(shortcut);
        }

        void SetCardSizes()
        {
            int width = gallery.ClientSize.Width - gallery.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth;
            int columns = width >= 880 ? 3 : width >= 470 ? 2 : 1;
            foreach (Control card in gallery.Controls)
                if (card is MarketCard) card.Width = Math.Max(190, width / columns - card.Margin.Horizontal - 1);
        }
        gallery.Resize += (_, _) => SetCardSizes();

        async Task Refresh()
        {
            var data = await store.Search(user, scheme, block,
                kind.SelectedIndex > 0 ? kind.Text : "", size, min, max, favourites: savedOnly,
                keyword: search.Text.Trim());
            var saved = savedOnly ? data : user.Role == Role.Buyer ? await store.Search(user, favourites: true) : data.Clone();
            var savedIds = saved.Rows.Cast<DataRow>().Select(r => r.Field<int>("Id")).ToHashSet();
            total = data.Rows.Count;
            offset = Math.Min(offset, Math.Max(0, (total - 1) / PropertiesPerPage * PropertiesPerPage));
            var rows = data.Rows.Cast<DataRow>();
            var ordered = sort.SelectedIndex switch
            {
                1 => rows.OrderBy(r => r.Field<decimal>("Price (PKR)")),
                2 => rows.OrderByDescending(r => r.Field<decimal>("Price (PKR)")),
                3 => rows.OrderByDescending(r => r.Field<decimal>("Marla")),
                _ => rows.GroupBy(r => r.Field<string>("Type"))
                    .SelectMany((group, index) => group.Select((row, rank) => (Row: row, Rank: rank, Group: index)))
                    .OrderBy(item => item.Rank).ThenBy(item => item.Group).Select(item => item.Row)
            };
            var visible = ordered.Skip(offset).Take(PropertiesPerPage).ToArray();
            var photos = await Task.WhenAll(visible.Select(r => store.ListingPhoto(user, r.Field<int>("Id"))));
            foreach (Control old in gallery.Controls.Cast<Control>().ToArray()) old.Dispose();
            counts.Text = total == 0 ? "No properties found" : $"{total:N0} properties  |  {offset + 1:N0}-{offset + visible.Length:N0} shown";
            for (int i = 0; i < quickTypes.Count; i++)
            {
                bool selected = i == kind.SelectedIndex;
                quickTypes[i].BackColor = selected ? WorkspaceStyle.Accent : WorkspaceStyle.Header;
                quickTypes[i].ForeColor = selected ? Color.White : WorkspaceStyle.Ink;
                quickTypes[i].FlatAppearance.MouseOverBackColor = selected ? WorkspaceStyle.Forest : WorkspaceStyle.Mint;
            }
            previous.Visible = next.Visible = total > PropertiesPerPage;
            previous.Enabled = offset > 0;
            next.Enabled = offset + PropertiesPerPage < total;
            if (total == 0)
                gallery.Controls.Add(WorkspaceStyle.Label(savedOnly
                    ? "Saved properties that match your search will appear here."
                    : "Try a different search or clear the filters."));

            gallery.SuspendLayout();
            for (int i = 0; i < visible.Length; i++)
            {
                DataRow row = visible[i];
                int id = row.Field<int>("Id");
                var (image, demo) = PropertyImage(row, photos[i]);
                var card = new MarketCard(row, image, demo, savedIds.Contains(id), selection.ContainsKey(id));
                card.Save.Visible = user.Role == Role.Buyer;
                card.Open.Click += async (_, _) => await Run(() => OpenMarketProperty(row));
                card.Save.Click += async (_, _) => await Run(async () =>
                {
                    bool save = !card.Saved;
                    await store.SetFavourite(user, id, save);
                    if (savedOnly) await Refresh();
                    else card.MarkSaved(save);
                });
                card.Compare.CheckedChanged += (_, _) =>
                {
                    if (card.Compare.Checked)
                    {
                        if (selection.Count == 4)
                        {
                            card.Compare.Checked = false;
                            MessageBox.Show(this, "Compare up to four properties at a time.", Text);
                            return;
                        }
                        selection[id] = row;
                    }
                    else selection.Remove(id);
                    compare.Text = $"Compare ({selection.Count})";
                    compare.Enabled = selection.Count > 1;
                };
                gallery.Controls.Add(card);
            }
            SetCardSizes();
            gallery.ResumeLayout(true);
            gallery.AutoScrollPosition = Point.Empty;
        }

        async Task Search()
        {
            offset = 0;
            await Refresh();
        }
        Action(searchBar, "Search", Search, primary: true);
        sort.SelectionChangeCommitted += async (_, _) => await Run(Search);
        kind.SelectionChangeCommitted += async (_, _) => await Run(Search);
        search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await Run(Search);
        };
        Action(filterPanel, "Apply filters", async () =>
        {
            decimal? Read(TextBox input)
            {
                if (string.IsNullOrWhiteSpace(input.Text)) return null;
                if (!decimal.TryParse(input.Text.Trim(), out decimal value) || value < 0 ||
                    value > 9_999_999_999_999_999.99m || decimal.Round(value, 2) != value)
                    throw new ArgumentException($"Enter a non-negative number for {input.AccessibleName}.");
                return value;
            }
            decimal? newSize = Read(sizeInput), newMin = Read(minInput), newMax = Read(maxInput);
            if (newMin > newMax) throw new ArgumentException("Minimum price exceeds maximum price.");
            scheme = schemeInput.Text.Trim();
            block = blockInput.Text.Trim();
            size = newSize;
            min = newMin;
            max = newMax;
            await Search();
        }, primary: true);
        Action(filterPanel, "Reset filters", async () =>
        {
            search.Clear();
            kind.SelectedIndex = 0;
            schemeInput.Clear(); blockInput.Clear(); sizeInput.Clear(); minInput.Clear(); maxInput.Clear();
            scheme = block = "";
            size = min = max = null;
            await Search();
        });
        savedButton.Click += async (_, _) => await Run(async () =>
        {
            savedOnly = !savedOnly;
            savedButton.Text = savedOnly ? "Show all" : "Saved";
            await Search();
        });
        previous.Click += async (_, _) => await Run(async () => { offset -= PropertiesPerPage; await Refresh(); });
        next.Click += async (_, _) => await Run(async () => { offset += PropertiesPerPage; await Refresh(); });
        if (user.Role == Role.Buyer) filters.Controls.Add(savedButton);
        filters.Controls.Add(compare);
        filters.Controls.Add(previous);
        filters.Controls.Add(next);
        page.Tag = (Func<Task>)Refresh;
        return page;
    }

    private void ShowMarketComparison(IEnumerable<DataRow> selection)
    {
        var rows = selection.ToArray();
        var table = new DataTable();
        table.Columns.Add("Property details");
        foreach (var row in rows) table.Columns.Add($"{row["Title"]} ({row["Id"]})");
        foreach (string name in new[] { "Scheme", "Phase", "Block", "Type", "Marla", "Price (PKR)", "Description" })
        {
            table.Rows.Add(new object[] { name }.Concat(rows.Select(r =>
                name == "Price (PKR)" ? $"PKR {r.Field<decimal>(name):N0}" : r[name])).ToArray());
        }
        ShowTable("Compare properties", table);
    }

    private async Task OpenMarketProperty(DataRow row)
    {
        int id = row.Field<int>("Id");
        var (image, demo) = PropertyImage(row, await store.ListingPhoto(user, id));
        using var dialog = new Form
        {
            Text = row.Field<string>("Title")!, StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(745, 535), Font = Font, BackColor = WorkspaceStyle.Canvas
        };
        var content = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoScroll = true, Padding = new Padding(22)
        };
        dialog.Controls.Add(content);
        if (image is not null)
        {
            var photo = new Panel { Size = new Size(675, 210), BackColor = WorkspaceStyle.Header };
            WorkspaceStyle.Round(photo, 10);
            photo.Paint += (_, e) => DrawCover(e.Graphics, image, photo.ClientRectangle);
            photo.Disposed += (_, _) => image.Dispose();
            content.Controls.Add(photo);
            if (demo) content.Controls.Add(WorkspaceStyle.Label("Illustrative photo"));
        }
        content.Controls.Add(WorkspaceStyle.Label(row.Field<string>("Title")!, true));
        content.Controls.Add(WorkspaceStyle.Label($"{row["Scheme"]}  /  {row["Phase"]}  /  {row["Block"]}   ·   {row["Type"]}   ·   {row.Field<decimal>("Marla"):0.##} marla"));
        content.Controls.Add(WorkspaceStyle.Label($"PKR {row.Field<decimal>("Price (PKR)"):N0}", true));
        var description = WorkspaceStyle.Label(row.Field<string>("Description")!);
        description.MaximumSize = new Size(675, 0);
        content.Controls.Add(description);
        var controls = new FlowLayoutPanel { AutoSize = true };
        content.Controls.Add(controls);
        void Command(string label, Func<Task> operation, bool primary = false)
        {
            var button = WorkspaceStyle.Button(label, primary);
            controls.Controls.Add(button);
            button.Click += async (_, _) =>
            {
                controls.Enabled = false;
                try { await operation(); }
                catch (Exception ex) { MessageBox.Show(dialog, ex.Message, dialog.Text); }
                finally { controls.Enabled = true; }
            };
        }
        if (user.Role == Role.Buyer) Command("Send inquiry", async () =>
        {
            using var entry = new EntryForm("Send property inquiry", "Send");
            entry.TextField("Message", length: 1000);
            entry.ValidateEntries = () => entry.Value("Message");
            entry.Finish();
            if (entry.ShowDialog(dialog) != DialogResult.OK) return;
            await store.AddInquiry(user, id, entry.Value("Message"));
            MessageBox.Show(dialog, "Your inquiry was recorded.", dialog.Text);
        }, true);
        Command("Payment plans", async () =>
        {
            var data = await store.Plans(id);
            if (data.Rows.Count == 0) { MessageBox.Show(dialog, "No payment plans have been recorded.", dialog.Text); return; }
            using var entry = new EntryForm("Select a payment plan", "View estimate");
            entry.Choice("Plan", Choices(data));
            entry.Finish();
            if (entry.ShowDialog(dialog) == DialogResult.OK)
                DisplayEstimate(data.Rows.Cast<DataRow>().Single(r => r.Field<int>("Id") == entry.Id("Plan")), dialog);
        });
        Command("Documents", () => DocumentDialog(id, dialog));
        dialog.ShowDialog(this);
    }

    private async Task ChooseListingPhoto(int property)
    {
        using var picker = new OpenFileDialog
        {
            Title = "Choose a property photo",
            Filter = "Photos (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png",
            CheckFileExists = true
        };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        using var input = File.OpenRead(picker.FileName);
        if (input.Length > 20_000_000) throw new ArgumentException("Choose a photo under 20 MB.");
        using var source = Image.FromStream(input, true, true);
        double factor = Math.Min(1, 1280d / Math.Max(source.Width, source.Height));
        using var output = new Bitmap(Math.Max(1, (int)(source.Width * factor)), Math.Max(1, (int)(source.Height * factor)));
        using (var graphics = Graphics.FromImage(output))
        {
            graphics.Clear(Color.White);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(source, 0, 0, output.Width, output.Height);
        }
        using var bytes = new MemoryStream();
        output.Save(bytes, ImageFormat.Jpeg);
        await store.SetListingPhoto(user, property, bytes.ToArray());
        MessageBox.Show(this, "The marketplace photo was updated.", Text);
    }

    private static (Image? Photo, bool Demo) PropertyImage(DataRow row, byte[]? bytes)
    {
        if (bytes is not null)
        {
            try
            {
                using var stream = new MemoryStream(bytes);
                using var image = Image.FromStream(stream);
                return (new Bitmap(image), false);
            }
            catch (ArgumentException) { return (null, false); }
        }
        string? description = row.Field<string>("Description");
        if (description != "Fictional listing for classroom demonstration." &&
            description?.StartsWith("Fictional demo listing.", StringComparison.Ordinal) != true)
            return (null, false);
        int id = row.Field<int>("Id");
        string asset = row.Field<string>("Type") switch
        {
            "House" => id % 2 == 0 ? "townhouse" : "villa",
            "Apartment" => "apartments",
            "Commercial" => "retail",
            _ => id % 2 == 0 ? "plot" : "garden-plot"
        };
        Image? demoPhoto = MarketAsset(asset);
        return (demoPhoto, demoPhoto is not null);
    }

    private static Image? MarketAsset(string name)
    {
        using var stream = typeof(MainForm).Assembly.GetManifestResourceStream($"HousingHub.Assets.{name}.jpg");
        if (stream is null) return null;
        using var photo = Image.FromStream(stream);
        return new Bitmap(photo);
    }

    private static void DrawCover(Graphics graphics, Image image, Rectangle bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        double scale = Math.Max(bounds.Width / (double)image.Width, bounds.Height / (double)image.Height);
        float width = (float)(image.Width * scale);
        float height = (float)(image.Height * scale);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.DrawImage(image, bounds.X + (bounds.Width - width) / 2, bounds.Y + (bounds.Height - height) / 2, width, height);
    }

    private sealed class MarketCard : TableLayoutPanel
    {
        public Button Open { get; } = WorkspaceStyle.Button("View property  ›", true);
        public Button Save { get; } = WorkspaceStyle.Button("♡");
        public CheckBox Compare { get; } = new() { Text = "Compare", AutoSize = true, Margin = new Padding(0, 3, 0, 0) };
        public bool Saved { get; private set; }

        public MarketCard(DataRow row, Image? image, bool demo, bool saved, bool selected)
        {
            ColumnCount = 1;
            RowCount = 3;
            Height = 354;
            BackColor = Color.White;
            Margin = new Padding(0, 0, 13, 14);
            Padding = Padding.Empty;
            WorkspaceStyle.Round(this, 11);
            RowStyles.Add(new RowStyle(SizeType.Absolute, 164));
            RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            RowStyles.Add(new RowStyle(SizeType.Absolute, 47));
            var media = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = WorkspaceStyle.Header };
            if (image is not null)
            {
                media.Paint += (_, e) => DrawCover(e.Graphics, image, media.ClientRectangle);
                media.Disposed += (_, _) => image.Dispose();
            }
            if (demo || image is null)
            {
                media.Controls.Add(new Label
                {
                    Text = demo ? "Illustrative photo" : "No photo available",
                    ForeColor = WorkspaceStyle.Ink, BackColor = Color.White, AutoSize = true,
                    Padding = new Padding(6, 3, 6, 3), Location = new Point(9, 9),
                    Font = new Font("Segoe UI", 8, FontStyle.Regular)
                });
            }
            Save.AutoSize = false;
            Save.MinimumSize = new Size(0, 0);
            Save.Size = new Size(36, 34);
            Save.Padding = Padding.Empty;
            Save.Font = new Font("Segoe UI Symbol", 15, FontStyle.Regular);
            Save.FlatAppearance.BorderSize = 0;
            WorkspaceStyle.Round(Save, 9);
            media.Controls.Add(Save);
            media.Resize += (_, _) => Save.Location = new Point(Math.Max(0, media.Width - 45), 9);
            Controls.Add(media, 0, 0);
            var text = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(13, 9, 10, 0), Margin = Padding.Empty };
            text.RowStyles.Add(new RowStyle(SizeType.Absolute, 29));
            text.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
            text.RowStyles.Add(new RowStyle(SizeType.Absolute, 21));
            text.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            text.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            void Line(string value, int fontSize, bool bold, Color color, int index)
            {
                text.Controls.Add(new Label
                {
                    Text = value, AutoEllipsis = true, Dock = DockStyle.Fill, Margin = Padding.Empty,
                    Font = new Font("Segoe UI", fontSize, bold ? FontStyle.Bold : FontStyle.Regular), ForeColor = color
                }, 0, index);
            }
            Line($"PKR {row.Field<decimal>("Price (PKR)"):N0}", 15, true, WorkspaceStyle.Accent, 0);
            Line(row.Field<string>("Title")!, 11, true, WorkspaceStyle.Ink, 1);
            Line($"{row["Scheme"]}  ·  {row["Block"]}", 9, false, WorkspaceStyle.Muted, 2);
            Line($"{row["Type"]}  ·  {row.Field<decimal>("Marla"):0.##} marla", 9, false, WorkspaceStyle.Muted, 3);
            Compare.Checked = selected;
            text.Controls.Add(Compare, 0, 4);
            Controls.Add(text, 0, 1);
            Open.AutoSize = false;
            Open.Dock = DockStyle.Fill;
            Open.Margin = new Padding(12, 0, 12, 10);
            Open.FlatAppearance.BorderSize = 0;
            WorkspaceStyle.Round(Open, 7);
            Controls.Add(Open, 0, 2);
            MarkSaved(saved);
        }

        public void MarkSaved(bool saved)
        {
            Saved = saved;
            Save.Text = saved ? "♥" : "♡";
            Save.BackColor = saved ? WorkspaceStyle.Mint : Color.White;
            Save.ForeColor = WorkspaceStyle.Accent;
            Save.AccessibleName = saved ? "Remove saved property" : "Save property";
        }
    }
}




