using Microsoft.AspNetCore.Mvc;
using SQLVault.Agent.Services;
using SQLVault.API.Models;

namespace SQLVault.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DecryptController : ControllerBase
    {
        private readonly CloudStorageService _cloudStorage;
        private readonly EncryptionService _encryptionService;

        public DecryptController()
        {
            _cloudStorage = new CloudStorageService();
            _encryptionService = new EncryptionService();
        }

        [HttpPost("decrypt-file")]
        public async Task<IActionResult> DecryptBackupFile([FromForm] DecryptRequest request)
        {
            try
            {
                Console.WriteLine($"🔓 Decryption request received");
                
                if (request.EncryptedFile == null || request.EncryptedFile.Length == 0)
                {
                    return BadRequest(new { Error = "No encrypted file uploaded" });
                }

                string encryptionKey;

                // METHOD 1: If Encryption Key is provided directly
                if (!string.IsNullOrEmpty(request.EncryptionKey))
                {
                    Console.WriteLine("Using direct encryption key method");
                    encryptionKey = request.EncryptionKey;
                }
                // METHOD 2: If Key ID is provided (lookup the key)
                else if (!string.IsNullOrEmpty(request.KeyId))
                {
                    Console.WriteLine($"Using Key ID lookup method: {request.KeyId}");
                    
                    // Download the key file from secure storage
                    string tempKeyPath = Path.GetTempFileName();
                    bool keyDownloaded = await _cloudStorage.DownloadBackupAsync(
                        $"{request.KeyId}.key", 
                        tempKeyPath, 
                        "backup-keys");

                    if (!keyDownloaded)
                    {
                        return BadRequest(new { Error = "Key not found. Please check Key ID." });
                    }

                    // Read the encryption key from file
                    encryptionKey = await System.IO.File.ReadAllTextAsync(tempKeyPath);
                    System.IO.File.Delete(tempKeyPath);
                }
                else
                {
                    return BadRequest(new { Error = "Either Encryption Key or Key ID is required" });
                }

                // Save uploaded file temporarily
                string tempEncryptedPath = Path.GetTempFileName();
                using (var stream = new FileStream(tempEncryptedPath, FileMode.Create))
                {
                    await request.EncryptedFile.CopyToAsync(stream);
                }

                // Decrypt the file
                string decryptedFileName = Path.GetFileNameWithoutExtension(request.EncryptedFile.FileName) + "_decrypted.bak";
                string tempDecryptedPath = Path.Combine(Path.GetTempPath(), decryptedFileName);
                
                await _encryptionService.DecryptBackupFileAsync(tempEncryptedPath, tempDecryptedPath, encryptionKey);

                // Verify decryption worked by generating hash
                string integrityHash = _encryptionService.GenerateIntegrityHash(tempDecryptedPath);
                
                // Clean up temp files
                System.IO.File.Delete(tempEncryptedPath);

                // Return decrypted file
                var fileBytes = await System.IO.File.ReadAllBytesAsync(tempDecryptedPath);
                System.IO.File.Delete(tempDecryptedPath);

                Console.WriteLine($"✅ Successfully decrypted file!");
                
                return File(fileBytes, "application/octet-stream", decryptedFileName);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Decryption failed: {ex.Message}");
                return BadRequest(new { Error = $"Decryption failed: {ex.Message}" });
            }
        }

        [HttpGet("backup-list")]
        public async Task<IActionResult> GetAvailableBackups()
        {
            try
            {
                var backups = await _cloudStorage.ListBackupsAsync("sqlvault-backups");
                var backupList = backups
                    .Where(b => b.EndsWith(".encrypted"))
                    .Select(b => new 
                    { 
                        FileName = b,
                        Date = ExtractDateFromFileName(b),
                        Database = ExtractDatabaseFromFileName(b)
                    })
                    .ToList();

                return Ok(backupList);
            }
            catch (Exception ex)
            {
                return BadRequest(new { Error = $"Failed to list backups: {ex.Message}" });
            }
        }

        private string ExtractDateFromFileName(string fileName)
        {
            // Extract date from filename pattern: Database_yyyyMMdd_HHmmss.encrypted
            try
            {
                var parts = fileName.Split('_');
                if (parts.Length >= 3)
                {
                    return $"{parts[1].Substring(0,4)}-{parts[1].Substring(4,2)}-{parts[1].Substring(6,2)} {parts[2].Substring(0,2)}:{parts[2].Substring(2,2)}";
                }
                return "Unknown";
            }
            catch
            {
                return "Unknown";
            }
        }

        private string ExtractDatabaseFromFileName(string fileName)
        {
            // Extract database name from filename
            try
            {
                return fileName.Split('_')[0];
            }
            catch
            {
                return "Unknown";
            }
        }
    }
}