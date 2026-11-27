// PasswordService — PBKDF2-HMAC-SHA256 password hashing.
// This is the method that matches the seed admin's (admin@fir.local / Admin@123) hash:
//   100,000 iterations, 32-byte hash, salt+hash are both stored as hex strings.
using System.Security.Cryptography;

namespace FIRManagementSystem.Services;

public static class PasswordService
{
    private const int Iterations = 100_000;
    private const int HashBytes = 32;   // 256-bit hash
    private const int SaltBytes = 16;   // 128-bit salt

    // Generate a new random salt (hex) — every user gets a different salt
    public static string CreateSalt()
        => Convert.ToHexString(RandomNumberGenerator.GetBytes(SaltBytes));

    // Make the hash from password + salt (hex)
    public static string HashPassword(string password, string saltHex)
    {
        byte[] salt = Convert.FromHexString(saltHex);
        using var pbkdf2 = new Rfc2898DeriveBytes(
            password, salt, Iterations, HashAlgorithmName.SHA256);
        return Convert.ToHexString(pbkdf2.GetBytes(HashBytes));
    }

    // Verify at login: hash again and compare with the stored hash
    public static bool VerifyPassword(string password, string saltHex, string hashHex)
    {
        if (string.IsNullOrEmpty(saltHex) || string.IsNullOrEmpty(hashHex))
            return false;
        try
        {
            string computed = HashPassword(password, saltHex);
            // Constant-time compare (protection against timing attacks)
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(computed),
                Convert.FromHexString(hashHex));
        }
        catch
        {
            return false;
        }
    }

    // Is the seed admin still using the default password (Admin@123)?
    // Check this to force a password change on first login.
    public static bool IsSeededAdminPassword(string saltHex, string hashHex)
        => VerifyPassword("Admin@123", saltHex, hashHex);
}
