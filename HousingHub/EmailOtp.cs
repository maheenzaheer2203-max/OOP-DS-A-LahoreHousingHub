using MailKit.Security;
using MimeKit;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;

namespace HousingHub;

internal sealed class EmailOtp
{
    private readonly byte[] digest;
    private readonly DateTimeOffset expires;
    private int attempts = 5;
    private bool used;
    private bool consumed;
    private readonly string recipient;

    internal EmailOtp(string code, string recipient)
    {
        this.recipient = recipient;
        digest = SHA256.HashData(Encoding.UTF8.GetBytes(code));
        expires = DateTimeOffset.UtcNow.AddMinutes(5);
    }

    public bool CanTry => !used && attempts > 0 && DateTimeOffset.UtcNow < expires;

    public bool Verify(string code)
    {
        if (!CanTry) return false;
        attempts--;
        used = CryptographicOperations.FixedTimeEquals(digest, SHA256.HashData(Encoding.UTF8.GetBytes(code)));
        return used;
    }

    public bool ConsumeVerifiedAddress(string email)
    {
        if (!used || consumed || DateTimeOffset.UtcNow >= expires ||
            !string.Equals(recipient, email, StringComparison.OrdinalIgnoreCase)) return false;
        consumed = true;
        return true;
    }

    public static string ValidateAddress(string email)
    {
        if (email.Length > 254 || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
            throw new ArgumentException("Enter a valid email address.");
        return parsed.Address;
    }

    public static async Task<EmailOtp> Send(string recipient) =>
        await Deliver(ValidateAddress(recipient)) ?? throw new InvalidOperationException("OTP was not created.");

    public static async Task CheckConnection() => await Deliver(null);

    private static bool HasSessionCredentials =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("HOUSINGHUB_SMTP_USER")) &&
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("HOUSINGHUB_SMTP_PASSWORD"));

    public static bool IsConfigured
    {
        get
        {
            if (!HasSessionCredentials && AppMode.Live && !AppMode.Presentation)
            {
                var saved = EmailSenderSettings.Read();
                if (saved != null && saved.TryGetValue("USER", out var email) &&
                    saved.TryGetValue("PASSWORD", out var secret) &&
                    !string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(secret))
                    foreach (var (key, value) in saved)
                        if (key is "HOST" or "PORT" or "USER" or "FROM" or "PASSWORD")
                            Environment.SetEnvironmentVariable("HOUSINGHUB_SMTP_" + key, value, EnvironmentVariableTarget.Process);
            }
            return HasSessionCredentials;
        }
    }

    public static async Task ConfigureGmailForSession(string email, string appPassword, bool remember = false)
    {
        email = ValidateAddress(email.Trim());
        appPassword = string.Concat(appPassword.Where(c => !char.IsWhiteSpace(c)));
        if (appPassword.Length != 16)
            throw new ArgumentException("Enter the 16-character Google App Password, not your normal Gmail password.");

        var settings = new Dictionary<string, string>
        {
            ["HOST"] = "smtp.gmail.com", ["PORT"] = "465", ["USER"] = email,
            ["FROM"] = email, ["PASSWORD"] = appPassword
        };
        var previous = settings.Keys.ToDictionary(key => key,
            key => Environment.GetEnvironmentVariable("HOUSINGHUB_SMTP_" + key));
        try
        {
            foreach (var (key, value) in settings)
                Environment.SetEnvironmentVariable("HOUSINGHUB_SMTP_" + key, value, EnvironmentVariableTarget.Process);
            await CheckConnection();
            if (remember) EmailSenderSettings.Save(settings);
        }
        catch
        {
            foreach (var (key, value) in previous)
                Environment.SetEnvironmentVariable("HOUSINGHUB_SMTP_" + key, value, EnvironmentVariableTarget.Process);
            throw;
        }
    }

    private static async Task<EmailOtp?> Deliver(string? recipient)
    {
        if (!IsConfigured) throw new InvalidOperationException("Email verification is unavailable. Please contact the administrator.");
        string Setting(string key) => Environment.GetEnvironmentVariable("HOUSINGHUB_SMTP_" + key) is string value &&
            !string.IsNullOrWhiteSpace(value) ? value : throw new InvalidOperationException("Email verification is unavailable. Please contact the administrator.");
        string host = Environment.GetEnvironmentVariable("HOUSINGHUB_SMTP_HOST") ?? "smtp.gmail.com";
        if (!int.TryParse(Environment.GetEnvironmentVariable("HOUSINGHUB_SMTP_PORT") ?? "465", out int port) || port is < 1 or > 65535)
            throw new InvalidOperationException("SMTP port is invalid.");
        string username = Setting("USER");
        string password = Setting("PASSWORD");
        string from = ValidateAddress(Environment.GetEnvironmentVariable("HOUSINGHUB_SMTP_FROM") ?? username);
        string code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(from));
        if (recipient is not null) message.To.Add(MailboxAddress.Parse(recipient));
        message.Subject = "Lahore Housing Hub account verification";
        message.Body = new TextPart("plain")
        {
            Text = $"Your verification code is {code}. It expires after five minutes. Do not share this code."
        };
        // Only retry a connection before handing the message to Gmail.
        int[] ports = host.Equals("smtp.gmail.com", StringComparison.OrdinalIgnoreCase) && port is 465 or 587
            ? [port, port == 465 ? 587 : 465] : [port];
        for (int attempt = 0; attempt < ports.Length; attempt++)
        {
            int currentPort = ports[attempt];
            using var smtp = new MailKit.Net.Smtp.SmtpClient();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            string stage = "encrypted connection";
            try
            {
                await smtp.ConnectAsync(host, currentPort,
                    currentPort == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, timeout.Token);
                stage = "authentication";
                await smtp.AuthenticateAsync(username, password, timeout.Token);
            }
            catch (MailKit.Security.AuthenticationException ex)
            {
                throw new InvalidOperationException("Gmail rejected the sender credentials. Verify that the 16-character App Password belongs to the sender account. " + ex.Message, ex);
            }
            catch (Exception ex) when (ex is IOException or SslHandshakeException or MailKit.Net.Smtp.SmtpProtocolException or System.Net.Sockets.SocketException or OperationCanceledException)
            {
                if (attempt + 1 < ports.Length) continue;
                if (stage == "encrypted connection")
                    throw new InvalidOperationException("Cannot connect to Gmail SMTP. Run from Visual Studio or try a different network (ports 465/587).", ex);
                throw new InvalidOperationException("Gmail connection was interrupted during authentication. Retry with a stable internet connection.", ex);
            }

            try
            {
                if (recipient is null) return null;
                await smtp.SendAsync(new MailKit.Net.Smtp.SmtpSendRequest(message), timeout.Token);
            }
            catch (Exception ex) when (ex is IOException or MailKit.Net.Smtp.SmtpProtocolException or OperationCanceledException)
            {
                throw new InvalidOperationException("Gmail disconnected during delivery. Check your inbox before requesting a new code.", ex);
            }
            // Gmail has accepted the message. A failed QUIT must not discard the OTP.
            try { await smtp.DisconnectAsync(true, timeout.Token); }
            catch (Exception ex) when (ex is IOException or MailKit.Net.Smtp.SmtpProtocolException or OperationCanceledException) { }

            return new EmailOtp(code, recipient!);
        }
        throw new InvalidOperationException("No SMTP endpoint was available.");

    }
}









