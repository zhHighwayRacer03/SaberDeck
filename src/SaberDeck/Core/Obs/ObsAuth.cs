using System;
using System.Security.Cryptography;
using System.Text;

namespace SaberDeck.Core.Obs
{
    /// <summary>OBS WebSocket 5 authentication string:
    /// secret = base64(sha256(password + salt)); auth = base64(sha256(secret + challenge)).</summary>
    public static class ObsAuth
    {
        public static string CreateAuthenticationString(string password, string salt, string challenge)
        {
            if (password == null) throw new ArgumentNullException(nameof(password));
            if (salt == null) throw new ArgumentNullException(nameof(salt));
            if (challenge == null) throw new ArgumentNullException(nameof(challenge));
            using (var sha = SHA256.Create())
            {
                var secret = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(password + salt)));
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(secret + challenge)));
            }
        }
    }
}
