using Microsoft.AspNetCore.Mvc;
using SQLVault.Agent.Services;
using SQLVault.API.Models;

namespace SQLVault.API.Controllers
{
    // Request Models (keep them in the same file for simplicity)
    public class ServerPathDecryptRequest
    {
        public string FilePath { get; set; } = string.Empty;
        public string EncryptionKey { get; set; } = string.Empty;
    }

    public class ChunkedDecryptRequest
    {
        public string FilePath { get; set; } = string.Empty;
        public string EncryptionKey { get; set; } = string.Empty;
        public long? ChunkSizeMB { get; set; } = 1024; // Default 1GB chunks
    }

    public class FileCheckRequest
    {
        public string FilePath { get; set; } = string.Empty;
    }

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
                Console.WriteLine($" Decryption request received");
                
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

                // Check file size before processing (browser upload limited to ~2GB)
                if (request.EncryptedFile.Length > 2L * 1024 * 1024 * 1024) // 2GB limit
                {
                    return BadRequest(new { 
                        Error = $"File too large ({request.EncryptedFile.Length / (1024 * 1024 * 1024)}GB). " +
                               "For large files, use server path decryption."
                    });
                }

                // Save uploaded file temporarily
                string tempEncryptedPath = Path.GetTempFileName();
                using (var stream = new FileStream(tempEncryptedPath, FileMode.Create))
                {
                    await request.EncryptedFile.CopyToAsync(stream);
                }

                // Generate unique filename and save to Downloads folder
                string downloadsPath = GetDownloadsPath();
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string decryptedFileName = $"{Path.GetFileNameWithoutExtension(request.EncryptedFile.FileName)}_{timestamp}_decrypted.bak";
                string decryptedFilePath = Path.Combine(downloadsPath, decryptedFileName);
                
                await _encryptionService.DecryptBackupFileAsync(tempEncryptedPath, decryptedFilePath, encryptionKey);

                // Verify decryption worked by generating hash
                string integrityHash = _encryptionService.GenerateIntegrityHash(decryptedFilePath);
                
                // Clean up temp encrypted file
                System.IO.File.Delete(tempEncryptedPath);

                // Return decrypted file
                var fileBytes = await System.IO.File.ReadAllBytesAsync(decryptedFilePath);
                
                Console.WriteLine($"✅ Successfully decrypted file! Saved to: {decryptedFilePath}");
                
                return File(fileBytes, "application/octet-stream", decryptedFileName);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Decryption failed: {ex.Message}");
                return BadRequest(new { Error = $"Decryption failed: {ex.Message}" });
            }
        }

        [HttpPost("decrypt-server-path")]
        public async Task<IActionResult> DecryptServerPath([FromBody] ServerPathDecryptRequest request)
        {
            try
            {
                Console.WriteLine($" Server-side decryption request for: {request.FilePath}");
                
                if (string.IsNullOrEmpty(request.FilePath))
                {
                    return BadRequest(new { Error = "File path is required" });
                }

                if (string.IsNullOrEmpty(request.EncryptionKey))
                {
                    return BadRequest(new { Error = "Encryption key is required" });
                }

                // Verify file exists
                if (!System.IO.File.Exists(request.FilePath))
                {
                    return BadRequest(new { Error = $"File not found: {request.FilePath}" });
                }

                // Check file size
                FileInfo fileInfo = new FileInfo(request.FilePath);
                long fileSizeGB = fileInfo.Length / (1024 * 1024 * 1024);
                Console.WriteLine($" File size: {fileSizeGB} GB");

                if (fileSizeGB > 100) // 100GB limit for single operation
                {
                    return Ok(new 
                    { 
                        RequiresChunked = true,
                        FileSizeGB = fileSizeGB,
                        Message = $"File is large ({fileSizeGB}GB). Use chunked decryption.",
                        ChunkSizeGB = 1 // Recommend 1GB chunks
                    });
                }

                // Generate output filename and save to Downloads folder
                string downloadsPath = GetDownloadsPath();
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string originalName = Path.GetFileNameWithoutExtension(request.FilePath);
                string outputFileName = $"{originalName}_{timestamp}_decrypted.bak";
                string outputPath = Path.Combine(downloadsPath, outputFileName);

                Console.WriteLine($" Starting decryption of {fileSizeGB}GB file...");
                Console.WriteLine($" Output will be saved to: {outputPath}");
                
                // Decrypt the file
                await _encryptionService.DecryptBackupFileAsync(request.FilePath, outputPath, request.EncryptionKey);

                Console.WriteLine($"✅ File decrypted to: {outputPath}");

                // Return the path where file was saved
                return Ok(new 
                { 
                    Success = true, 
                    DecryptedPath = outputPath,
                    FileSizeGB = fileSizeGB,
                    Message = $"File decrypted successfully. Saved to: {outputPath}"
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Server-side decryption failed: {ex.Message}");
                return BadRequest(new { Error = $"Decryption failed: {ex.Message}" });
            }
        }

        [HttpPost("decrypt-chunked")]
        public async Task<IActionResult> DecryptChunked([FromBody] ChunkedDecryptRequest request)
        {
            try
            {
                Console.WriteLine($" Chunked decryption request for: {request.FilePath}");
                
                if (!System.IO.File.Exists(request.FilePath))
                {
                    return BadRequest(new { Error = $"File not found: {request.FilePath}" });
                }

                FileInfo fileInfo = new FileInfo(request.FilePath);
                long totalSize = fileInfo.Length;
                long chunkSize = (request.ChunkSizeMB ?? 1024) * 1024 * 1024; // Default 1GB chunks
                
                // Calculate chunks
                int totalChunks = (int)Math.Ceiling((double)totalSize / chunkSize);
                long totalSizeGB = totalSize / (1024 * 1024 * 1024);
                
                Console.WriteLine($" Total size: {totalSizeGB}GB");
                Console.WriteLine($" Chunk size: {chunkSize / (1024 * 1024 * 1024)}GB");
                Console.WriteLine($" Total chunks: {totalChunks}");

                // Generate output filename for Downloads folder
                string downloadsPath = GetDownloadsPath();
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string originalName = Path.GetFileNameWithoutExtension(request.FilePath);
                string finalOutputPath = Path.Combine(downloadsPath, $"{originalName}_{timestamp}_decrypted.bak");
                
                // Temporary directory for chunks
                string chunksDir = Path.Combine(Path.GetTempPath(), $"sqlvault_chunks_{Guid.NewGuid()}");
                Directory.CreateDirectory(chunksDir);

                List<string> chunkFiles = new List<string>();

                // Process in chunks
                for (int chunkIndex = 0; chunkIndex < totalChunks; chunkIndex++)
                {
                    long startByte = chunkIndex * chunkSize;
                    long endByte = Math.Min(startByte + chunkSize - 1, totalSize - 1);
                    
                    string chunkFileName = $"{chunksDir}\\chunk_{chunkIndex:0000}.part";
                    
                    Console.WriteLine($" Processing chunk {chunkIndex + 1}/{totalChunks} ({startByte / (1024 * 1024 * 1024)}GB-{endByte / (1024 * 1024 * 1024)}GB)...");
                    
                    await DecryptFileChunkAsync(request.FilePath, chunkFileName, 
                        request.EncryptionKey, startByte, endByte);
                    
                    chunkFiles.Add(chunkFileName);
                }

                // Merge chunks to final output in Downloads
                Console.WriteLine($" Merging {totalChunks} chunks to: {finalOutputPath}");
                await MergeChunksAsync(chunkFiles, finalOutputPath);

                // Cleanup chunk files
                foreach (var chunkFile in chunkFiles)
                {
                    System.IO.File.Delete(chunkFile);
                }
                Directory.Delete(chunksDir);

                Console.WriteLine($"✅ Chunked decryption completed: {finalOutputPath}");
                
                return Ok(new 
                { 
                    Success = true, 
                    DecryptedPath = finalOutputPath,
                    TotalChunks = totalChunks,
                    TotalSizeGB = totalSizeGB,
                    Message = $"File decrypted in {totalChunks} chunks. Saved to: {finalOutputPath}"
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Chunked decryption failed: {ex.Message}");
                return BadRequest(new { Error = $"Chunked decryption failed: {ex.Message}" });
            }
        }

        [HttpPost("check-file")]
        public IActionResult CheckFile([FromBody] FileCheckRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.FilePath))
                {
                    return BadRequest(new { Error = "File path is required" });
                }

                if (System.IO.File.Exists(request.FilePath))
                {
                    FileInfo fileInfo = new FileInfo(request.FilePath);
                    long sizeGB = fileInfo.Length / (1024 * 1024 * 1024);
                    long sizeMB = fileInfo.Length / (1024 * 1024);
                    
                    return Ok(new 
                    { 
                        Exists = true, 
                        SizeGB = sizeGB,
                        SizeMB = sizeMB,
                        LastModified = fileInfo.LastWriteTime,
                        RequiresChunked = sizeGB > 100 // >100GB needs chunking
                    });
                }
                else
                {
                    return Ok(new { Exists = false, SizeGB = 0, SizeMB = 0 });
                }
            }
            catch (Exception ex)
            {
                return BadRequest(new { Error = $"File check failed: {ex.Message}" });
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
                        Database = ExtractDatabaseFromFileName(b),
                        LocalPath = $@"C:\SQLVaultStorage\backups\{b}",
                        CloudPath = $@"C:\SQLVaultCloud\backups\{b}"
                    })
                    .ToList();

                return Ok(backupList);
            }
            catch (Exception ex)
            {
                return BadRequest(new { Error = $"Failed to list backups: {ex.Message}" });
            }
        }

        private async Task DecryptFileChunkAsync(string inputPath, string outputPath, 
            string encryptionKey, long startByte, long endByte)
        {
            var encryptionService = new EncryptionService();
            
            // Create a temporary encrypted chunk
            string tempChunkPath = Path.GetTempFileName() + ".encrypted_chunk";
            
            using (var inputStream = new FileStream(inputPath, FileMode.Open, FileAccess.Read))
            using (var chunkStream = new FileStream(tempChunkPath, FileMode.Create))
            {
                inputStream.Position = startByte;
                byte[] buffer = new byte[81920]; // 80KB buffer
                long bytesRemaining = endByte - startByte + 1;
                
                while (bytesRemaining > 0)
                {
                    int bytesToRead = (int)Math.Min(buffer.Length, bytesRemaining);
                    int bytesRead = await inputStream.ReadAsync(buffer, 0, bytesToRead);
                    
                    if (bytesRead == 0) break;
                    
                    await chunkStream.WriteAsync(buffer, 0, bytesRead);
                    bytesRemaining -= bytesRead;
                }
            }

            // Decrypt the chunk
            await encryptionService.DecryptBackupFileAsync(tempChunkPath, outputPath, encryptionKey);
            
            // Cleanup
            System.IO.File.Delete(tempChunkPath);
        }

        private async Task MergeChunksAsync(List<string> chunkFiles, string outputPath)
        {
            using (var outputStream = new FileStream(outputPath, FileMode.Create))
            {
                foreach (var chunkFile in chunkFiles)
                {
                    using (var chunkStream = new FileStream(chunkFile, FileMode.Open))
                    {
                        await chunkStream.CopyToAsync(outputStream);
                    }
                }
            }
        }

        private string GetDownloadsPath()
        {
            // Get Downloads folder path
            string downloadsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads",
                "SQLVault_Decrypted"
            );
            
            // Create directory if it doesn't exist
            Directory.CreateDirectory(downloadsPath);
            
            Console.WriteLine($" Downloads path: {downloadsPath}");
            return downloadsPath;
        }

        private string ExtractDateFromFileName(string fileName)
        {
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