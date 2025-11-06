using System.Security.Cryptography;
using System.Text;

namespace SQLVault.Agent.Services
{
    public class DynamicKeyService
    {
        public (string Key, string KeyId) GenerateBackupKey()
        {
            // Generate a random 32-character key
            string key = GenerateRandomString(32);
            
            // Generate unique key ID (timestamp + random)
            string keyId = $"{DateTime.UtcNow:yyyyMMddHHmmss}_{GenerateRandomString(8)}";
            
            return (key, keyId);
        }

        public string GenerateKeyFromPassphrase(string passphrase, string backupId)
        {
            // Derive consistent key from passphrase + backup ID
            using var deriveBytes = new Rfc2898DeriveBytes(
                passphrase, 
                Encoding.UTF8.GetBytes(backupId), 
                10000, 
                HashAlgorithmName.SHA256);
                
            byte[] keyBytes = deriveBytes.GetBytes(32);
            return Convert.ToBase64String(keyBytes);
        }

        private string GenerateRandomString(int length)
        {
            const string validChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789!@#$%^&*";
            StringBuilder result = new StringBuilder();
            
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                byte[] randomBytes = new byte[length];
                rng.GetBytes(randomBytes);
                
                for (int i = 0; i < length; i++)
                {
                    result.Append(validChars[randomBytes[i] % validChars.Length]);
                }
            }
            
            return result.ToString();
        }
    }
}