using System.Data;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;

namespace HousingHub;

internal sealed class HubStore(string connectionString)
{
    private const string Location = """
        FROM dbo.Properties p JOIN dbo.Blocks b ON b.Id=p.BlockId
        JOIN dbo.Phases ph ON ph.Id=b.PhaseId JOIN dbo.Schemes s ON s.Id=ph.SchemeId
        """;
    private const string Columns = """
        SELECT p.Id, p.Title, s.Name AS Scheme, ph.Name AS Phase, b.Name AS Block,
        p.PropertyType AS Type, p.SizeMarla AS Marla, p.Price AS [Price (PKR)], p.Description
        """;
    private const string OwnerScope = """
        (p.OwnerId=@user OR @admin=1 OR EXISTS
        (SELECT 1 FROM dbo.Users u WHERE u.Id=p.OwnerId AND u.AgencyId=@agency AND u.Role='Agent'))
        """;

    private async Task<SqlConnection> Open()
    {
        var connection = new SqlConnection(connectionString);
        try { await connection.OpenAsync(); return connection; }
        catch { await connection.DisposeAsync(); throw; }
    }

    private static SqlCommand Command(SqlConnection c, string sql, (string, object?)[] args,
        SqlTransaction? transaction = null)
    {
        var command = new SqlCommand(sql, c, transaction);
        foreach (var (key, value) in args)
        {
            if (value is byte[] bytes)
                command.Parameters.Add(key, SqlDbType.VarBinary, -1).Value = bytes;
            else if (value is null)
                command.Parameters.Add(key, SqlDbType.Int).Value = DBNull.Value;
            else if (value is decimal amount)
            {
                var parameter = command.Parameters.Add(key, SqlDbType.Decimal);
                parameter.Precision = 18;
                parameter.Scale = 2;
                parameter.Value = amount;
            }
            else
                command.Parameters.AddWithValue(key, value);
        }
        return command;
    }

    private async Task<DataTable> Query(string sql, params (string, object?)[] args)
    {
        await using var c = await Open();
        await using var cmd = Command(c, sql, args);
        await using var reader = await cmd.ExecuteReaderAsync();
        var table = new DataTable();
        table.Load(reader);
        return table;
    }

    private async Task<int> Execute(string sql, params (string, object?)[] args)
    {
        await using var c = await Open();
        await using var command = Command(c, sql, args);
        return await command.ExecuteNonQueryAsync();
    }

    public async Task Initialize()
    {
        using var resource = typeof(HubStore).Assembly.GetManifestResourceStream("HousingHub.Schema.sql")
            ?? throw new InvalidOperationException("Database schema is missing.");
        using var reader = new StreamReader(resource);
        var schema = await reader.ReadToEndAsync();
        await using var c = await Open();
        await using var tx = (SqlTransaction)await c.BeginTransactionAsync();
        await using var cmd = Command(c, "DECLARE @r int; EXEC @r=sp_getapplock @Resource='HousingHub.Schema', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r<0 THROW 51000,'Could not initialize database.',1;\n" + schema, [], tx);
        await cmd.ExecuteNonQueryAsync();
        await tx.CommitAsync();
    }

    public async Task<bool> NeedsSetup() =>
        (await Query("SELECT TOP (1) Id FROM dbo.Users")).Rows.Count == 0;

    private static byte[] Hash(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, 600_000, HashAlgorithmName.SHA256, 32);

    public async Task<User?> SignIn(string username, string password)
    {
        var data = await Query("SELECT Id,Name,Role,AgencyId,Salt,PasswordHash FROM dbo.Users WHERE Username=@name AND Enabled=1",
            ("@name", username));
        var row = data.Rows.Cast<DataRow>().SingleOrDefault();
        var computed = Hash(password, row is null ? new byte[16] : (byte[])row["Salt"]);
        if (row is null || !CryptographicOperations.FixedTimeEquals(computed, (byte[])row["PasswordHash"]))
            return null;
        return new(row.Field<int>("Id"), row.Field<string>("Name")!,
            Enum.Parse<Role>(row.Field<string>("Role")!), row.Field<int?>("AgencyId"));
    }

    public async Task<string> ReserveOtp(User user)
    {
        var data = await Query("""
            UPDATE dbo.Users SET OtpSentAt=SYSUTCDATETIME()
            OUTPUT inserted.Email
            WHERE Id=@id AND Enabled=1 AND Email IS NOT NULL
                AND (OtpSentAt IS NULL OR OtpSentAt < DATEADD(minute,-1,SYSUTCDATETIME()))
            """, ("@id", user.Id));
        return data.Rows.Cast<DataRow>().SingleOrDefault()?.Field<string>("Email")
            ?? throw new InvalidOperationException("No email is configured, the account is disabled, or a code was requested within the last minute.");
    }

    public async Task ReserveRegistrationOtp(string username, string email)
    {
        email = EmailOtp.ValidateAddress(email);
        var result = await Query("""
            IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Role='SuperAdmin')
                THROW 51011,'Initial administrator setup is required.',1;
            IF EXISTS (SELECT 1 FROM dbo.Users WHERE Username=@username)
                THROW 51012,'That username is already in use.',1;
            MERGE dbo.RegistrationOtpRequests WITH (HOLDLOCK) AS existing
            USING (SELECT @email AS Email) AS requested
            ON existing.Email=requested.Email
            WHEN MATCHED AND existing.LastSentAt < DATEADD(minute,-1,SYSUTCDATETIME())
                THEN UPDATE SET LastSentAt=SYSUTCDATETIME()
            WHEN NOT MATCHED THEN INSERT(Email,LastSentAt) VALUES(requested.Email,SYSUTCDATETIME())
            OUTPUT inserted.Email;
            """, ("@username", username), ("@email", email));
        if (result.Rows.Count == 0)
            throw new InvalidOperationException("Wait one minute before requesting another registration code.");
    }

    public async Task RegisterBuyer(string name, string username, string password, string email, EmailOtp verification)
    {
        email = EmailOtp.ValidateAddress(email);
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || string.IsNullOrWhiteSpace(username) || username.Length > 80)
            throw new ArgumentException("Enter a valid name and username.");
        if (password.Length is < 12 or > 256)
            throw new ArgumentException("Use a password of 12 to 256 characters.");
        Require(verification.ConsumeVerifiedAddress(email));
        var salt = RandomNumberGenerator.GetBytes(16);
        RequireChange(await Execute("""
            INSERT dbo.Users(Name,Username,Role,Salt,PasswordHash,AgencyId,Email)
            SELECT @name,@username,'Buyer',@salt,@hash,NULL,@email
            WHERE EXISTS (SELECT 1 FROM dbo.Users WHERE Role='SuperAdmin')
            """, ("@name", name), ("@username", username), ("@salt", salt),
            ("@hash", Hash(password, salt)), ("@email", email)));
    }

    private static void Require(bool allowed)
    {
        if (!allowed) throw new InvalidOperationException("Your role does not permit this action.");
    }

    private static void RequireChange(int changed)
    {
        if (changed == 0) throw new InvalidOperationException("The record is unavailable or you do not have permission.");
    }

    public async Task AddUser(User? actor, string name, string username, string password, Role role, int? agency, string? email = null)
    {
        Require(actor?.Role == Role.SuperAdmin ||
            (actor is null && role == Role.SuperAdmin) ||
            (actor?.Role == Role.Agency && actor.AgencyId is not null && role == Role.Agent && agency == actor.AgencyId));
        if (password.Length is < 12 or > 256) throw new ArgumentException("Use a password of 12 to 256 characters.");
        if (role == Role.Agency && agency is null) throw new ArgumentException("An agency account requires an agency.");
        if (email is not null) email = EmailOtp.ValidateAddress(email);
        var salt = RandomNumberGenerator.GetBytes(16);
        string filter = actor is null ? "WHERE NOT EXISTS (SELECT 1 FROM dbo.Users WITH (UPDLOCK,HOLDLOCK))" : "";
        RequireChange(await Execute("""
            INSERT dbo.Users(Name,Username,Role,Salt,PasswordHash,AgencyId,Email)
            SELECT @name,@username,@role,@salt,@hash,@agency,NULLIF(@email,'')
            """ + " " + filter, ("@name", name), ("@username", username), ("@role", role.ToString()),
            ("@salt", salt), ("@hash", Hash(password, salt)), ("@agency", agency), ("@email", email ?? "")));
    }

    public Task<DataTable> Users(User actor)
    {
        Require(actor.Role is Role.SuperAdmin or Role.Agency);
        return Query("""
            SELECT u.Id,u.Name,u.Username,u.Role,a.Name AS Agency,u.Enabled FROM dbo.Users u
            LEFT JOIN dbo.Agencies a ON u.AgencyId=a.Id WHERE @all=1 OR (u.Role='Agent' AND u.AgencyId=@agency)
            ORDER BY u.Name
            """, ("@all", actor.Role == Role.SuperAdmin), ("@agency", actor.AgencyId));
    }

    public async Task ToggleUser(User actor, int id)
    {
        Require(actor.Role is Role.SuperAdmin or Role.Agency);
        RequireChange(await Execute("""
            UPDATE dbo.Users SET Enabled=1-CAST(Enabled AS int)
            WHERE Id=@id AND Id<>@user AND Role<>'SuperAdmin'
            AND (@all=1 OR (Role='Agent' AND AgencyId=@agency))
            """, ("@id", id), ("@user", actor.Id), ("@all", actor.Role == Role.SuperAdmin), ("@agency", actor.AgencyId)));
    }

    public Task<DataTable> Reference(string kind) => Query(kind switch
    {
        "Schemes" => "SELECT Id,Name FROM dbo.Schemes ORDER BY Name",
        "Phases" => "SELECT ph.Id,ph.Name,s.Name AS Scheme,ph.SchemeId FROM dbo.Phases ph JOIN dbo.Schemes s ON s.Id=ph.SchemeId ORDER BY s.Name,ph.Name",
        "Blocks" => "SELECT b.Id,b.Name,CONCAT(s.Name,' / ',ph.Name,' / ',b.Name) AS Location,b.PhaseId FROM dbo.Blocks b JOIN dbo.Phases ph ON ph.Id=b.PhaseId JOIN dbo.Schemes s ON s.Id=ph.SchemeId ORDER BY Location",
        "Agencies" => "SELECT Id,Name,Contact FROM dbo.Agencies ORDER BY Name",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    });

    public async Task SaveReference(User actor, string kind, int? id, string name, int? parent, string contact)
    {
        Require(kind == "Agencies" ? actor.Role == Role.SuperAdmin : actor.ReviewsDocuments);
        var (insert, update) = kind switch
        {
            "Schemes" => ("dbo.Schemes(Name) VALUES(@name)", "dbo.Schemes SET Name=@name"),
            "Phases" => ("dbo.Phases(Name,SchemeId) VALUES(@name,@parent)", "dbo.Phases SET Name=@name,SchemeId=@parent"),
            "Blocks" => ("dbo.Blocks(Name,PhaseId) VALUES(@name,@parent)", "dbo.Blocks SET Name=@name,PhaseId=@parent"),
            "Agencies" => ("dbo.Agencies(Name,Contact) VALUES(@name,@contact)", "dbo.Agencies SET Name=@name,Contact=@contact"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        RequireChange(await Execute(id is null ? "INSERT " + insert : "UPDATE " + update + " WHERE Id=@id",
            ("@id", id), ("@name", name), ("@parent", parent), ("@contact", contact)));
    }

    public async Task DeleteReference(User actor, string kind, int id)
    {
        Require(kind == "Agencies" ? actor.Role == Role.SuperAdmin : actor.ReviewsDocuments);
        string table = kind switch
        {
            "Schemes" => "dbo.Schemes",
            "Phases" => "dbo.Phases",
            "Blocks" => "dbo.Blocks",
            "Agencies" => "dbo.Agencies",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        try
        {
            RequireChange(await Execute("DELETE " + table + " WHERE Id=@id", ("@id", id)));
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            throw new InvalidOperationException("This record is still used by other records and cannot be removed.", ex);
        }
    }

    public Task<DataTable> Search(User actor, string scheme="", string block="", string type="",
        decimal? size=null, decimal? min=null, decimal? max=null, bool favourites=false, bool managed=false, string keyword="")
    {
        Require(!managed || actor.ManagesListings);
        string sql = Columns + ",p.BlockId,p.Archived " + Location + """
             WHERE (@managed=1 OR p.Archived=0)
             AND (@scheme='' OR CHARINDEX(@scheme,s.Name)>0)
             AND (@block='' OR CHARINDEX(@block,b.Name)>0)
             AND (@keyword='' OR CHARINDEX(@keyword, CONCAT(p.Title,' ',s.Name,' ',ph.Name,' ',b.Name,' ',p.PropertyType))>0)
             AND (@type='' OR CHARINDEX(@type,p.PropertyType)>0)
             AND (@size IS NULL OR p.SizeMarla=@size)
             AND (@min IS NULL OR p.Price>=@min) AND (@max IS NULL OR p.Price<=@max)
             AND (@fav=0 OR EXISTS(SELECT 1 FROM dbo.Favourites f WHERE f.PropertyId=p.Id AND f.BuyerId=@user))
             AND (@managed=0 OR
            """ + OwnerScope + ") ORDER BY p.Title,p.Id";
        return Query(sql, ("@keyword", keyword), ("@scheme", scheme), ("@block", block), ("@type", type), ("@size", size),
            ("@min", min), ("@max", max), ("@fav", favourites), ("@managed", managed),
            ("@user", actor.Id), ("@admin", actor.ReviewsDocuments), ("@agency", actor.Role == Role.Agency ? actor.AgencyId : null));
    }

    public async Task SaveProperty(User actor, int? id, int block, string title, string type,
        decimal size, decimal price, string description, bool archived)
    {
        Require(actor.ManagesListings);
        if (size <= 0 || price < 0) throw new ArgumentException("Enter a positive size and a non-negative price.");
        string sql = id is null ? """
            INSERT dbo.Properties(OwnerId,BlockId,Title,PropertyType,SizeMarla,Price,Description)
            VALUES(@user,@block,@title,@type,@size,@price,@description)
            """ : """
            UPDATE p SET BlockId=@block,Title=@title,PropertyType=@type,SizeMarla=@size,Price=@price,
            Description=@description,Archived=@archived FROM dbo.Properties p WHERE p.Id=@id AND
            """ + OwnerScope;
        RequireChange(await Execute(sql, ("@id", id), ("@block", block), ("@title", title), ("@type", type),
            ("@size", size), ("@price", price), ("@description", description), ("@archived", archived),
            ("@user", actor.Id), ("@admin", actor.ReviewsDocuments), ("@agency", actor.Role == Role.Agency ? actor.AgencyId : null)));
    }

    public async Task<byte[]?> ListingPhoto(User actor, int property)
    {
        var data = await Query("""
            SELECT p.ListingPhoto FROM dbo.Properties p
            WHERE p.Id=@id AND (p.Archived=0 OR
            """ + OwnerScope + ")", ("@id", property), ("@user", actor.Id),
            ("@admin", actor.ReviewsDocuments), ("@agency", actor.Role == Role.Agency ? actor.AgencyId : null));
        return data.Rows.Cast<DataRow>().SingleOrDefault()?.Field<byte[]>("ListingPhoto");
    }

    public async Task SetListingPhoto(User actor, int property, byte[] photo)
    {
        Require(actor.ManagesListings);
        if (photo.Length is < 4 or > 2_000_000 || photo[0] != 255 || photo[1] != 216)
            throw new ArgumentException("The listing photo must be a JPEG under 2 MB.");
        RequireChange(await Execute("""
            UPDATE p SET ListingPhoto=@photo FROM dbo.Properties p WHERE p.Id=@id AND
            """ + OwnerScope, ("@id", property), ("@photo", photo), ("@user", actor.Id),
            ("@admin", actor.ReviewsDocuments), ("@agency", actor.Role == Role.Agency ? actor.AgencyId : null)));
    }

    public async Task SetFavourite(User actor, int property, bool add)
    {
        Require(actor.Role == Role.Buyer);
        await Execute(add ? """
            INSERT dbo.Favourites(BuyerId,PropertyId) SELECT @user,p.Id FROM dbo.Properties p
            WHERE p.Id=@id AND p.Archived=0 AND NOT EXISTS
            (SELECT 1 FROM dbo.Favourites WITH (UPDLOCK,HOLDLOCK) WHERE BuyerId=@user AND PropertyId=@id)
            """ : "DELETE dbo.Favourites WHERE BuyerId=@user AND PropertyId=@id", ("@user", actor.Id), ("@id", property));
    }

    public async Task AddInquiry(User actor, int property, string message)
    {
        Require(actor.Role == Role.Buyer);
        RequireChange(await Execute("""
            INSERT dbo.Inquiries(BuyerId,PropertyId,Message)
            SELECT @user,p.Id,@message FROM dbo.Properties p WHERE p.Id=@id AND p.Archived=0
            """, ("@user", actor.Id), ("@id", property), ("@message", message)));
    }

    public Task<DataTable> Inquiries(User actor) => Query("""
        SELECT i.Id,p.Title AS Property,u.Name AS Buyer,i.Message,i.CreatedAt AS [Created UTC] FROM dbo.Inquiries i
        JOIN dbo.Properties p ON p.Id=i.PropertyId JOIN dbo.Users u ON u.Id=i.BuyerId
        WHERE i.BuyerId=@user OR
        """ + OwnerScope + " ORDER BY i.Id DESC", ("@user", actor.Id), ("@admin", actor.ReviewsDocuments),
        ("@agency", actor.Role == Role.Agency ? actor.AgencyId : null));

    public Task<DataTable> Plans(int property) => Query("""
        SELECT a.Id,a.Name,a.BasePrice,a.Charges,a.DownPayment,a.Installments,a.Frequency
        FROM dbo.Plans a JOIN dbo.Properties p ON p.Id=a.PropertyId
        WHERE p.Id=@id AND p.Archived=0 ORDER BY a.Name
        """, ("@id", property));

    public Task AddPlan(User actor, int property, string name, decimal price, decimal charges,
        decimal down, int count, string frequency) =>
        SavePlan(actor, property, null, name, price, charges, down, count, frequency);

    public async Task SavePlan(User actor, int property, int? plan, string name, decimal price, decimal charges,
        decimal down, int count, string frequency)
    {
        Require(actor.ManagesListings);
        Estimate.Calculate(price, charges, down, count);
        if (frequency is not ("Monthly" or "Quarterly" or "Yearly"))
            throw new ArgumentException("Choose a supported installment frequency.");
        string sql = plan is null ? """
            INSERT dbo.Plans(PropertyId,Name,BasePrice,Charges,DownPayment,Installments,Frequency)
            SELECT p.Id,@name,@price,@charges,@down,@count,@frequency FROM dbo.Properties p
            WHERE p.Id=@id AND p.Archived=0 AND
            """ : """
            UPDATE a SET Name=@name,BasePrice=@price,Charges=@charges,DownPayment=@down,
                Installments=@count,Frequency=@frequency
            FROM dbo.Plans a JOIN dbo.Properties p ON p.Id=a.PropertyId
            WHERE a.Id=@plan AND p.Id=@id AND p.Archived=0 AND
            """;
        RequireChange(await Execute(sql + OwnerScope, ("@id", property), ("@plan", plan),
            ("@name", name), ("@price", price), ("@charges", charges), ("@down", down), ("@count", count),
            ("@frequency", frequency), ("@user", actor.Id), ("@admin", actor.ReviewsDocuments),
            ("@agency", actor.Role == Role.Agency ? actor.AgencyId : null)));
    }

    public async Task RemovePlan(User actor, int property, int plan)
    {
        Require(actor.ManagesListings);
        RequireChange(await Execute("""
            DELETE a FROM dbo.Plans a JOIN dbo.Properties p ON p.Id=a.PropertyId
            WHERE a.Id=@plan AND p.Id=@id AND p.Archived=0 AND
            """ + OwnerScope, ("@id", property), ("@plan", plan), ("@user", actor.Id),
            ("@admin", actor.ReviewsDocuments), ("@agency", actor.Role == Role.Agency ? actor.AgencyId : null)));
    }

    public Task<DataTable> PendingDocuments(User actor)
    {
        Require(actor.ReviewsDocuments);
        return Query("""
            SELECT d.Id, p.Id AS PropertyId, p.Title AS Property, d.Title AS Document,
                d.UploadedAt AS [Uploaded UTC], d.Status
            FROM dbo.Documents d JOIN dbo.Properties p ON p.Id=d.PropertyId
            WHERE d.Status='Pending'
            ORDER BY d.UploadedAt DESC,d.Id DESC
            """);
    }
    public Task<DataTable> Documents(User actor, int property) => Query("""
        SELECT d.Id,d.Title,d.UploadedAt AS [Uploaded UTC],d.Status
        FROM dbo.Documents d JOIN dbo.Properties p ON p.Id=d.PropertyId WHERE p.Id=@id
        AND (p.Archived=0 OR
        """ + OwnerScope + ") ORDER BY d.Id DESC", ("@id", property), ("@user", actor.Id),
        ("@admin", actor.ReviewsDocuments), ("@agency", actor.Role == Role.Agency ? actor.AgencyId : null));

    public Task<DataTable> Reviews(User actor, int document) => Query("""
        SELECT r.Status, CASE WHEN @admin=1 THEN r.Remarks END AS Remarks,r.ReviewedAt AS [Reviewed UTC]
        FROM dbo.Reviews r JOIN dbo.Documents d ON d.Id=r.DocumentId JOIN dbo.Properties p ON p.Id=d.PropertyId
        WHERE d.Id=@id AND (p.Archived=0 OR
        """ + OwnerScope + ") ORDER BY r.Id DESC", ("@id", document), ("@user", actor.Id),
        ("@admin", actor.ReviewsDocuments), ("@agency", actor.Role == Role.Agency ? actor.AgencyId : null));

    public async Task Upload(User actor, int property, string title, string fileName, byte[] content)
    {
        Require(actor.ManagesListings);
        if (content.Length is < 1 or > 10_485_760 || !content.AsSpan().StartsWith("%PDF-"u8))
            throw new ArgumentException("Choose a PDF file no larger than 10 MB.");
        RequireChange(await Execute("""
            INSERT dbo.Documents(PropertyId,Title,FileName,Content)
            SELECT p.Id,@title,@file,@content FROM dbo.Properties p WHERE p.Id=@id AND p.Archived=0 AND
            """ + OwnerScope, ("@id", property), ("@title", title), ("@file", Path.GetFileName(fileName)),
            ("@content", content), ("@user", actor.Id), ("@admin", actor.ReviewsDocuments),
            ("@agency", actor.Role == Role.Agency ? actor.AgencyId : null)));
    }

    public async Task<(string Name, byte[] Content)> Download(User actor, int document)
    {
        Require(actor.ReviewsDocuments);
        var data = await Query("SELECT FileName,Content FROM dbo.Documents WHERE Id=@id", ("@id", document));
        RequireChange(data.Rows.Count);
        return (data.Rows[0].Field<string>("FileName")!, data.Rows[0].Field<byte[]>("Content")!);
    }

    public async Task Review(User actor, int document, string status, string remarks)
    {
        Require(actor.ReviewsDocuments);
        await using var c = await Open();
        await using var tx = (SqlTransaction)await c.BeginTransactionAsync();
        await using var cmd = Command(c, """
            UPDATE dbo.Documents SET Status=@status WHERE Id=@id;
            IF @@ROWCOUNT=0 THROW 51001,'Document is unavailable.',1;
            INSERT dbo.Reviews(DocumentId,ReviewerId,Status,Remarks) VALUES(@id,@user,@status,@remarks);
            """, [("@status", status), ("@id", document), ("@user", actor.Id), ("@remarks", remarks)], tx);
        await cmd.ExecuteNonQueryAsync();
        await tx.CommitAsync();
    }

    public Task<DataTable> Updates(int block) => Query("""
        SELECT UpdateDate AS [Update date],Facilities,Possession,Source,UpdatedAt AS [Recorded UTC]
        FROM dbo.Updates WHERE BlockId=@id ORDER BY UpdateDate DESC,Id DESC
        """, ("@id", block));

    public async Task AddUpdate(User actor, int block, DateTime date, string facilities, string possession, string source)
    {
        Require(actor.ReviewsDocuments);
        await Execute("""
            INSERT dbo.Updates(BlockId,UpdateDate,Facilities,Possession,Source) VALUES(@id,@date,@facilities,@possession,@source)
            """, ("@id", block), ("@date", date.Date), ("@facilities", facilities), ("@possession", possession), ("@source", source));
    }
}




