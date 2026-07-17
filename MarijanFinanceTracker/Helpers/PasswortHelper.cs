using System;
using System.Security.Cryptography;
using System.Text;

namespace MarijanFinanceTracker.Helpers;

public static class PasswortHelper
{
    public static string Hash(string passwort)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(passwort));
        return Convert.ToHexString(bytes);
    }

    public static bool Verify(string passwort, string hash) =>
        Hash(passwort).Equals(hash, StringComparison.OrdinalIgnoreCase);
}
