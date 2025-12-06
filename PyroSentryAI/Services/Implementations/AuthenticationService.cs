using Microsoft.EntityFrameworkCore;
using PyroSentryAI.Models;
using PyroSentryAI.Services.Interfaces;
using PyroSentryAI.Services.Security;
using System;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace PyroSentryAI.Services.Implementations
{
    public class AuthenticationService : IAuthenticationService
    {
        private readonly IDbContextFactory<PyroSentryAiDbContext> _contextFactory;

        public AuthenticationService(IDbContextFactory<PyroSentryAiDbContext> contextFactory)
        {
            _contextFactory = contextFactory;
        }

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

            // Legacy düz metin destekle ve başarılı girişte PBKDF2'ye yükselt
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
