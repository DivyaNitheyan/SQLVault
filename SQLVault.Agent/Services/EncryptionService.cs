using System.Security.Cryptography;
using System.Text;

namespace SQLVault.Agent.Services
{
    public class EncryptionService
    {
        public async Task<string> EncryptBackupFileAsync(string inputFilePath, string password)
        {
            string encryptedFilePath = inputFilePath + ".encrypted";
            
            using var aes = Aes.Create();
            
            // Generate random salt and IV
            byte[] salt = GenerateRandomBytes(16);
            byte[] iv = GenerateRandomBytes(16);
            
            // Derive key from password
            using var deriveBytes = new Rfc2898DeriveBytes(password, salt, 10000);
            aes.Key = deriveBytes.GetBytes(32); // 256-bit key
            aes.IV = iv;

            using var inputStream = File.OpenRead(inputFilePath);
            using var outputStream = File.Create(encryptedFilePath);
            
            // Write salt and IV to the beginning of the file
            await outputStream.WriteAsync(salt, 0, salt.Length);
            await outputStream.WriteAsync(iv, 0, iv.Length);
            
            using var cryptoStream = new CryptoStream(outputStream, aes.CreateEncryptor(), CryptoStreamMode.Write);
            await inputStream.CopyToAsync(cryptoStream);
            
            Console.WriteLine($"✓ File encrypted: {encryptedFilePath}");
            return encryptedFilePath;
        }

        public async Task<string> DecryptBackupFileAsync(string inputFilePath, string outputFilePath, string password)
        {
            using var inputStream = File.OpenRead(inputFilePath);
            using var outputStream = File.Create(outputFilePath);
            
            // Read salt and IV from the beginning of the file
            byte[] salt = new byte[16];
            byte[] iv = new byte[16];
            await inputStream.ReadAsync(salt, 0, salt.Length);
            await inputStream.ReadAsync(iv, 0, iv.Length);
            
            using var aes = Aes.Create();
            using var deriveBytes = new Rfc2898DeriveBytes(password, salt, 10000);
            aes.Key = deriveBytes.GetBytes(32);
            aes.IV = iv;

            using var cryptoStream = new CryptoStream(inputStream, aes.CreateDecryptor(), CryptoStreamMode.Read);
            await cryptoStream.CopyToAsync(outputStream);
            
            Console.WriteLine($"✓ File decrypted: {outputFilePath}");
            return outputFilePath;
        }

        public string GenerateIntegrityHash(string filePath)
        {
            using var sha256 = SHA256.Create();
            using var stream = File.OpenRead(filePath);
            byte[] hash = sha256.ComputeHash(stream);
            return Convert.ToBase64String(hash);
        }

        private byte[] GenerateRandomBytes(int length)
        {
            byte[] randomBytes = new byte[length];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(randomBytes);
            return randomBytes;
        }
    }
}