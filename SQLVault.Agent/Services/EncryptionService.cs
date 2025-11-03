using System.Security.Cryptography;
using System.Text;

namespace SQLVault.Agent.Services
{
    public class EncryptionService
    {
        public async Task EncryptFileAsync(string inputFile, string outputFile, string password)
        {
            using var aes = Aes.Create();
            aes.Key = DeriveKey(password, aes.KeySize / 8);
            aes.IV = new byte[16]; // Simple IV for demo - use random in production

            using var inputStream = File.OpenRead(inputFile);
            using var outputStream = File.Create(outputFile);
            
            // Write IV to beginning of file
            await outputStream.WriteAsync(aes.IV, 0, aes.IV.Length);
            
            using var cryptoStream = new CryptoStream(outputStream, aes.CreateEncryptor(), CryptoStreamMode.Write);
            await inputStream.CopyToAsync(cryptoStream);
        }

        public async Task DecryptFileAsync(string inputFile, string outputFile, string password)
        {
            using var aes = Aes.Create();
            
            using var inputStream = File.OpenRead(inputFile);
            
            // Read IV from beginning of file
            var iv = new byte[16];
            await inputStream.ReadAsync(iv, 0, iv.Length);
            aes.IV = iv;
            aes.Key = DeriveKey(password, aes.KeySize / 8);

            using var outputStream = File.Create(outputFile);
            using var cryptoStream = new CryptoStream(inputStream, aes.CreateDecryptor(), CryptoStreamMode.Read);
            await cryptoStream.CopyToAsync(outputStream);
        }

        private byte[] DeriveKey(string password, int keySize)
        {
            using var deriveBytes = new Rfc2898DeriveBytes(password, Encoding.UTF8.GetBytes("SQLVaultSalt"), 10000);
            return deriveBytes.GetBytes(keySize);
        }
    }
}