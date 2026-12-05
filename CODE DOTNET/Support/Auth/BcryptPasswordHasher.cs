
using Microsoft.AspNetCore.Identity;

namespace TruckLink.Support.Auth;





public class BcryptPasswordHasher : IPasswordHasher<object>
{
    private readonly int _rounds;
    public BcryptPasswordHasher(IConfiguration config) => _rounds = config.GetValue("Hashing:BcryptRounds", 12);

    public string HashPassword(object user, string password) => BCrypt.Net.BCrypt.HashPassword(password, _rounds);

    public PasswordVerificationResult VerifyHashedPassword(object user, string hashedPassword, string providedPassword) =>
        !string.IsNullOrEmpty(hashedPassword) && BCrypt.Net.BCrypt.Verify(providedPassword, hashedPassword)
            ? PasswordVerificationResult.Success
            : PasswordVerificationResult.Failed;
}
