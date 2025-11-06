using Microsoft.AspNetCore.Http;

namespace SQLVault.API.Models
{
    public class DecryptRequest
    {
        public string KeyId { get; set; } = string.Empty;        // Keep for Key ID method
        public string EncryptionKey { get; set; } = string.Empty; // Add for direct key method
        public IFormFile? EncryptedFile { get; set; }
    }
}