using System;
using System.Security.Cryptography;

namespace PyroSentryAI.Services.Security
{
    /// <summary>
    /// PBKDF2-based password hashing with SHA256.
    /// Provides secure password storage and automatic migration from legacy plain-text passwords.
    /// </summary>
    public static class PasswordHasher
    {
        private const int SaltSize = 16;
        private const int KeySize = 32;
        private const int DefaultIterations = 100_000;

        /// <summary>
        /// Hashes a password using PBKDF2 with a random salt.
        /// </summary>
        /// <param name="password">Plain-text password to hash</param>
        /// <param name="iterationsOverride">Optional iteration count (default: 100,000)</param>
        /// <returns>Hashed password in format: PBKDF2|{iterations}|{base64Salt}|{base64Hash}</returns>
        /// <exception cref="ArgumentException">Thrown when password is null or empty</exception>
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

        /// <summary>
        /// Verifies a password against a stored hash using constant-time comparison.
        /// </summary>
        /// <param name="password">Plain-text password to verify</param>
        /// <param name="storedHash">Stored hash in PBKDF2 format</param>
        /// <returns>True if password matches, false otherwise</returns>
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

        /// <summary>
        /// Checks if a stored hash is in the PBKDF2 format.
        /// Used to identify legacy plain-text passwords that need migration.
        /// </summary>
        /// <param name="storedHash">Hash string to check</param>
        /// <returns>True if hash is in PBKDF2 format</returns>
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
