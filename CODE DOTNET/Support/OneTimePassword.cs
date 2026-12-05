
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using TruckLink.Support.Auth;
using TruckLink.Support.Helpers;
using TruckLink.Support.Mail;
using TruckLink.Support.Rules;

namespace TruckLink.Support;


public class OtpState
{
    public string Guard { get; set; } = "";
    public int? Id { get; set; }
    public Dictionary<string, object?>? Register { get; set; }   
    public bool Reset { get; set; }
    public bool Remember { get; set; }
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Hash { get; set; } = "";
    public long ExpiresAt { get; set; }
    public int Attempts { get; set; }
    public long SentAt { get; set; }
    public string? Code { get; set; }
}







public class OneTimePassword
{
    private const string KEY = "otp";
    public const int TTL_MINUTES = 5;
    public const int MAX_ATTEMPTS = 5;
    public const int RESEND_AFTER_SECONDS = 30;

    private readonly SessionStore _session;
    private readonly Mailer _mail;
    private readonly IPasswordHasher<object> _hasher;
    private readonly IConfiguration _config;

    public OneTimePassword(SessionStore session, Mailer mail, IPasswordHasher<object> hasher, IConfiguration config)
    {
        _session = session; _mail = mail; _hasher = hasher; _config = config;
    }

    public void StartLogin(string guard, Authenticatable user, bool remember = false)
    {
        var (email, phone) = Contact(user);
        Begin(new OtpState { Guard = guard, Id = user.AuthIdentifier, Remember = remember, Email = email, Phone = phone });
    }

    
    public void StartRegistration(Dictionary<string, object?> customer)
    {
        Begin(new OtpState { Guard = "customer", Register = customer, Remember = false, Email = (string)customer["email"]!, Phone = (string)customer["phone"]! });
    }

    
    public void StartReset(string guard, Authenticatable user)
    {
        var (email, phone) = Contact(user);
        Begin(new OtpState { Guard = guard, Id = user.AuthIdentifier, Reset = true, Remember = false, Email = email, Phone = phone });
    }

    public bool IsReset() => Pending()?.Reset == true;

    public OtpState? Pending() => _session.Get<OtpState>(KEY);

    public bool IsRegistration() => Pending()?.Register != null;

    public string MaskedPhone()
    {
        var local = TruckLinkPhone.Local(Pending()?.Phone ?? "");
        return "+966 •• ••• " + (local.Length >= 4 ? local[^4..] : local);
    }

    
    public string? SimulatedCode() => _config.GetValue<bool>("TruckLink:OtpSimulation") ? Pending()?.Code : null;

    
    public string? Check(string code)
    {
        var otp = Pending();
        if (otp == null || DateTimeOffset.Now.ToUnixTimeSeconds() > otp.ExpiresAt)
            return "This code has expired. Send a new code and try again.";
        if (otp.Attempts >= MAX_ATTEMPTS)
            return "Too many wrong codes. Send a new code and try again.";
        if (_hasher.VerifyHashedPassword(null!, otp.Hash, code) == PasswordVerificationResult.Failed)
        {
            otp.Attempts++;
            _session.Put(KEY, otp);
            return "That code is not right. Check the message and try again.";
        }
        return null;
    }

    public bool Resend()
    {
        var otp = Pending();
        if (otp == null || DateTimeOffset.Now.ToUnixTimeSeconds() - otp.SentAt < RESEND_AFTER_SECONDS) return false;
        Issue(otp);
        return true;
    }

    public void Forget() => _session.Forget(KEY);

    private void Begin(OtpState payload) => Issue(payload);

    private void Issue(OtpState otp)
    {
        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        otp.Hash = _hasher.HashPassword(null!, code);
        otp.ExpiresAt = DateTimeOffset.Now.AddMinutes(TTL_MINUTES).ToUnixTimeSeconds();
        otp.Attempts = 0;
        otp.SentAt = DateTimeOffset.Now.ToUnixTimeSeconds();
        
        otp.Code = _config.GetValue<bool>("TruckLink:OtpSimulation") ? code : null;
        _session.Put(KEY, otp);
        _mail.Raw($"Your TruckLink code is {code}. It expires in {TTL_MINUTES} minutes.", otp.Email,
            "TruckLink code (SMS to " + TruckLinkPhone.Display(otp.Phone) + ")");
    }

    private static (string Email, string Phone) Contact(Authenticatable user) => user switch
    {
        Models.Customer c => (c.Email, c.Phone),
        Models.Staff s => (s.Email, s.Phone),
        Models.Admin a => (a.Email, a.Phone),
        _ => ("", ""),
    };
}
