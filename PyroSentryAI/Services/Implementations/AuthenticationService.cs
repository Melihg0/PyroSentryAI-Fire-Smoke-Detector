using Microsoft.EntityFrameworkCore;
using PyroSentryAI.Models;
using PyroSentryAI.Services.Interfaces;
using PyroSentryAI.Services.Security;
using System;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace PyroSentryAI.Services.Implementations
{
    /// <summary>
    /// Handles user authentication with automatic password hash migration.
    /// Legacy plain-text passwords are automatically upgraded to PBKDF2 on successful login.
    /// </summary>
    public class AuthenticationService : IAuthenticationService
    {
        private readonly IDbContextFactory<PyroSentryAiDbContext> _contextFactory;

        public AuthenticationService(IDbContextFactory<PyroSentryAiDbContext> contextFactory)
        {
            _contextFactory = contextFactory;
        }

        /// <summary>
        /// Authenticates a user and automatically migrates legacy passwords.
        /// </summary>
        /// <param name="username">Username to authenticate</param>
        /// <param name="password">Plain-text password</param>
        /// <returns>True if authentication succeeds, false otherwise</returns>
        public async Task<bool> AuthenticateAsync(string username, string password)
        {
            await using var context = await _contextFactory.CreateDbContextAsync();
            var user = await context.TblUsers.FirstOrDefaultAsync(u => u.Username == username);

            if (user == null || string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                return false;
            }

            if (PasswordHasher.Verify(password, user.PasswordHash))
            {
                return true;
            }

            // Automatic migration: verify legacy plain-text password and upgrade to PBKDF2
            if (!PasswordHasher.IsSupportedHash(user.PasswordHash) &&
                string.Equals(user.PasswordHash, password, StringComparison.Ordinal))
            {
                user.PasswordHash = PasswordHasher.Hash(password);
                await context.SaveChangesAsync();
                return true;
            }

            return false;
        }
    }
}
