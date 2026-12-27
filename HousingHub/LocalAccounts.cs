using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.Json;

namespace HousingHub;

internal sealed class LocalAccount
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public Role Role { get; set; }
    public string Salt { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool Active { get; set; } = true;
    public DateTime Created { get; set; } = DateTime.Now;
    public User ToUser() => new(Id, Name, Role, null);
}

// Classroom-only accounts. The password is hashed, never saved as plain text.
internal sealed class LocalAccountStore
{
    public const string DemoAdminEmail = "admin@housinghub.demo";
    public const string DemoAdminPassword = "Lahore@2026";
    private readonly string path;
    private List<LocalAccount> accounts;
    public IReadOnlyList<LocalAccount> Accounts => accounts.AsReadOnly();
    public bool NeedsAdministrator => !accounts.Any(a=>a.Role==Role.SuperAdmin);

    public LocalAccountStore(string? accountPath = null)
    {
        path = accountPath ?? Path.Combine(AppMode.DataDirectory, "local-accounts.json");
        if (File.Exists(path))
            accounts = JsonSerializer.Deserialize<List<LocalAccount>>(File.ReadAllText(path)) ?? throw new InvalidDataException("Account file is invalid.");
        else
        {
            if(AppMode.Live){accounts=new();string old=Path.Combine(AppContext.BaseDirectory,"local-accounts.json");if(accountPath==null&&File.Exists(old))accounts=(JsonSerializer.Deserialize<List<LocalAccount>>(File.ReadAllText(old))??new()).Where(a=>a.Role!=Role.SuperAdmin).ToList();}else accounts = new List<LocalAccount> { NewAccount(1, "Demo administrator", DemoAdminEmail, DemoAdminPassword, Role.SuperAdmin) };
            Save();
        }
    }

    public void ValidateRegistration(string name, string email, string password, Role role)
    {
        name = name.Trim(); email = email.Trim().ToLowerInvariant();
        if (name.Length < 2 || name.Length > 80) throw new ArgumentException("Enter your full name (2–80 characters).");
        if (!MailAddress.TryCreate(email, out var address) || address.Address != email || email.Length > 254)
            throw new ArgumentException("Enter a valid email address.");
        if (password.Length < 8 || password.Length > 128) throw new ArgumentException("Use a password with 8–128 characters.");
        if (role is not (Role.Buyer or Role.Agent or Role.Agency) && !(AppMode.Live&&role==Role.SuperAdmin&&NeedsAdministrator)) throw new ArgumentException("Select a valid account type. Only the first verified account setup may create an administrator.");
        if (accounts.Any(a => a.Email.Equals(email,StringComparison.OrdinalIgnoreCase))) throw new ArgumentException("An account with this email already exists. Sign in instead.");
    }
    public User Register(string name,string email,string password,Role role)
    {
        ValidateRegistration(name,email,password,role);
        var account = NewAccount(accounts.Select(a=>a.Id).DefaultIfEmpty(0).Max()+1, name.Trim(), email.Trim().ToLowerInvariant(), password, role);
        accounts.Add(account); try{Save();}catch{accounts.Remove(account);throw;}return account.ToUser();
    }

    public User SignIn(string email,string password)
    {
        var a = accounts.FirstOrDefault(a=>a.Email.Equals(email.Trim(),StringComparison.OrdinalIgnoreCase));
        if(a==null || password.Length>128 || !MatchesPassword(a,password)) throw new ArgumentException("Email or password is incorrect.");
        if(!a.Active)throw new ArgumentException("This account has been suspended. Contact the administrator.");
        return a.ToUser();
    }
    public void SetActive(int id, bool active)
    {
        var account=accounts.FirstOrDefault(a=>a.Id==id) ?? throw new ArgumentException("Account not found.");
        if(account.Role==Role.SuperAdmin)throw new ArgumentException("The administrator cannot be suspended.");
        bool old=account.Active;account.Active=active;try{Save();}catch{account.Active=old;throw;}
    }
    private static LocalAccount NewAccount(int id,string name,string email,string password,Role role)
    {
        byte[] salt=RandomNumberGenerator.GetBytes(16);
        return new LocalAccount{Id=id,Name=name,Email=email,Role=role,Salt=Convert.ToBase64String(salt),PasswordHash=Convert.ToBase64String(Hash(password,salt))};
    }
    private static byte[] Hash(string password,byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(password,salt,120000,HashAlgorithmName.SHA256,32);
    private static bool MatchesPassword(LocalAccount account,string password) => CryptographicOperations.FixedTimeEquals(Hash(password,Convert.FromBase64String(account.Salt)),Convert.FromBase64String(account.PasswordHash));
    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary=path+".tmp";
        File.WriteAllText(temporary,JsonSerializer.Serialize(accounts,new JsonSerializerOptions{WriteIndented=true}));
        File.Move(temporary,path,true);
    }
    public static string ProfilePath(User user,string filename)
    {
        if(user.Id==0||user.Role==Role.SuperAdmin) return Path.Combine(AppMode.DataDirectory,filename);
        string directory=Path.Combine(AppMode.DataDirectory,"account-data",user.Id.ToString());
        Directory.CreateDirectory(directory);return Path.Combine(directory,filename);
    }
    public static string RoleName(Role role)=>role switch{Role.Buyer=>"Buyer",Role.Agent=>"Seller",Role.Agency=>"Property dealer",Role.SuperAdmin=>"Administrator",_=>"Moderator"};
}
