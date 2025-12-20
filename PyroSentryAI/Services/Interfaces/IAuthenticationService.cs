using System.Threading.Tasks;

namespace PyroSentryAI.Services.Interfaces
{
    /// <summary>
    /// Provides user authentication services.
    /// </summary>
    public interface IAuthenticationService
    {
        /// <summary>
        /// Authenticates a user with username and password.
        /// Automatically migrates legacy plain-text passwords to PBKDF2 on successful login.
        /// </summary>
        /// <param name="username">Username to authenticate</param>
        /// <param name="password">Plain-text password</param>
        /// <returns>True if authentication succeeds, false otherwise</returns>
        Task<bool> AuthenticateAsync(string username, string password);
    }
}
