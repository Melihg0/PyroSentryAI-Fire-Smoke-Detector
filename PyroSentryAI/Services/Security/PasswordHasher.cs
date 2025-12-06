using System;
using System.Security.Cryptography;

namespace PyroSentryAI.Services.Security
{
    public static class PasswordHasher
    {
        private const int SaltSize = 16;
        private const int KeySize = 32;
        private const int DefaultIterations = 100_000;

        public static string Hash(string password, int? iterationsOverride = null)
        {
            if (string.IsNullOrWhiteSpace(password))
            {
                throw new ArgumentException("Password cannot be empty", nameof(password));
            }

            int iterations = iterationsOverride ?? DefaultIterations;
            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] key = HashPassword(password, salt, iterations);

            return $"PBKDF2|{iterations}|{Convert.ToBase64String(salt)}|{Convert.ToBase64String(key)}";
        }

        public static bool Verify(string password, string storedHash)
        {
            if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(storedHash))
            {
                return false;
            }

            // Expected format: PBKDF2|{iterations}|{base64Salt}|{base64Hash}
            if (!IsSupportedHash(storedHash))
            {
                return false;
            }

            var parts = storedHash.Split('|');
            if (parts.Length != 4)
            {
                return false;
            }

            if (!int.TryParse(parts[1], out var iterations) || iterations <= 0)
            {
                return false;
            }

            try
            {
                var salt = Convert.FromBase64String(parts[2]);
                var expectedHash = Convert.FromBase64String(parts[3]);
                var computedHash = HashPassword(password, salt, iterations, expectedHash.Length);

                return CryptographicOperations.FixedTimeEquals(computedHash, expectedHash);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        public static bool IsSupportedHash(string storedHash)
        {
            return storedHash.StartsWith("PBKDF2|", StringComparison.OrdinalIgnoreCase);
        }

        private static byte[] HashPassword(string password, byte[] salt, int iterations, int? keySize = null)
        {
            var size = keySize ?? KeySize;
            using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256);
            return pbkdf2.GetBytes(size);
        }
    }
}
