using Microsoft.Data.SqlClient;
using SQLVault.Models.Config;

namespace SQLVault.Agent.Services
{
    public class SqlBackupService
    {
        public async Task<bool> BackupDatabaseAsync(SqlServerInstance server, BackupPolicy policy)
        {
            string connectionString = BuildConnectionString(server);

            using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();

            // Generate backup file name
            string backupFileName = $"{server.DatabaseName}_{DateTime.Now:yyyyMMdd_HHmmss}.bak";
            // Use a path that SQL Server can access
            string backupPath = $"C:\\Temp\\{backupFileName}";

            Console.WriteLine($"Starting backup of {server.DatabaseName} to {backupPath}");

            // Execute BACKUP command
            string backupCommand = $@"
                BACKUP DATABASE [{server.DatabaseName}]
                TO DISK = '{backupPath}'
                WITH FORMAT, INIT, SKIP, NOREWIND, NOUNLOAD, STATS = 10";

            using var command = new SqlCommand(backupCommand, connection);
            await command.ExecuteNonQueryAsync();

            Console.WriteLine($"Backup completed successfully: {backupPath}");
            return true;
        }
        
        public async Task<BackupResult> BackupDatabaseWithEncryptionAsync(SqlServerInstance server, BackupPolicy policy, string encryptionPassword)
        {
            var encryptionService = new EncryptionService();
    
            // First, take the basic backup
            string backupFileName = $"{server.DatabaseName}_{DateTime.Now:yyyyMMdd_HHmmss}.bak";
            string backupPath = $"C:\\Temp\\{backupFileName}";
    
            Console.WriteLine($"Starting backup of {server.DatabaseName} to {backupPath}");
    
            // Take the basic backup first
            await BackupDatabaseAsync(server, policy);
    
            // Generate integrity hash
            string integrityHash = encryptionService.GenerateIntegrityHash(backupPath);
            Console.WriteLine($"✓ Integrity hash generated: {integrityHash}");
    
            // Encrypt the backup file
            string encryptedFilePath = await encryptionService.EncryptBackupFileAsync(backupPath, encryptionPassword);
    
            // For now, just verify we can decrypt it
            string decryptedTestPath = backupPath + ".decryptedtest";
            await encryptionService.DecryptBackupFileAsync(encryptedFilePath, decryptedTestPath, encryptionPassword);
    
            // Verify the decrypted file matches original
            string originalHash = encryptionService.GenerateIntegrityHash(backupPath);
            string decryptedHash = encryptionService.GenerateIntegrityHash(decryptedTestPath);
            bool integrityVerified = originalHash == decryptedHash;
    
            Console.WriteLine($"✓ Encryption integrity verified: {integrityVerified}");
    
            // Clean up test files
            File.Delete(decryptedTestPath);
            Console.WriteLine($"✓ Encrypted backup saved: {encryptedFilePath}");
    
            return new BackupResult
            {
                Success = true,
                BackupFilePath = backupPath,
                IntegrityHash = integrityHash,
                BackupSizeMB = new FileInfo(backupPath).Length / (1024.0 * 1024.0),
                EncryptionVerified = integrityVerified
            };
        }

        // NEW: Dynamic key backup method
        public async Task<BackupResult> BackupDatabaseWithDynamicEncryptionAsync(SqlServerInstance server, BackupPolicy policy)
        {
            var encryptionService = new EncryptionService();
            var keyService = new DynamicKeyService();
            var cloudStorageService = new CloudStorageService();
    
            // Generate unique key for this backup
            var (encryptionKey, keyId) = keyService.GenerateBackupKey();
    
            string connectionString = BuildConnectionString(server);
    
            using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();

            // Generate backup file name
            string backupFileName = $"{server.DatabaseName}_{DateTime.Now:yyyyMMdd_HHmmss}.bak";
            string encryptedFileName = $"{backupFileName}.encrypted";
            string backupPath = $"C:\\Temp\\{backupFileName}";

            Console.WriteLine($"Starting backup of {server.DatabaseName} to {backupPath}");
            Console.WriteLine($"🔑 Generated key ID: {keyId}");

            try
            {
                // Execute BACKUP command
                string backupCommand = $@"
                    BACKUP DATABASE [{server.DatabaseName}]
                    TO DISK = '{backupPath}'
                    WITH FORMAT, INIT, SKIP, NOREWIND, NOUNLOAD, STATS = 10";

                using var command = new SqlCommand(backupCommand, connection);
                await command.ExecuteNonQueryAsync();

                Console.WriteLine($"✓ Backup completed successfully: {backupPath}");

                // Store key securely
                string keyFileName = $"{keyId}.key";
                string keyFilePath = $"C:\\Temp\\{keyFileName}";
                await File.WriteAllTextAsync(keyFilePath, encryptionKey);
                Console.WriteLine($"🔑 Encryption key saved: {keyFilePath}");

                // Generate integrity hash
                string integrityHash = encryptionService.GenerateIntegrityHash(backupPath);
                Console.WriteLine($"✓ Integrity hash generated: {integrityHash}");

                // Encrypt the backup file with dynamic key
                string encryptedFilePath = await encryptionService.EncryptBackupFileAsync(backupPath, encryptionKey);
                Console.WriteLine($"✓ File encrypted: {encryptedFilePath}");

                // Upload encrypted file to storage (local-first, then cloud)
                bool fileUploadSuccess = await cloudStorageService.UploadBackupAsync(encryptedFilePath);
        
                // Upload key file to secure location
                bool keyUploadSuccess = await cloudStorageService.UploadBackupAsync(keyFilePath, "backup-keys");

                // Check storage locations
                string fileLocation = await cloudStorageService.GetBackupLocationAsync(Path.GetFileName(encryptedFilePath));
                string keyLocation = await cloudStorageService.GetBackupLocationAsync(keyFileName, "backup-keys");
        
                Console.WriteLine($"📁 Encrypted file location: {fileLocation}");
                Console.WriteLine($"🔑 Key file location: {keyLocation}");

                // Get file size BEFORE deleting the file
                double backupSizeMB = new FileInfo(backupPath).Length / (1024.0 * 1024.0);

                // Clean up temporary files
                File.Delete(backupPath);
                File.Delete(encryptedFilePath);
                File.Delete(keyFilePath);
                Console.WriteLine("✓ Temporary files cleaned up");

                return new BackupResult
                {
                    Success = fileUploadSuccess && keyUploadSuccess,
                    BackupFilePath = backupPath,
                    IntegrityHash = integrityHash,
                    BackupSizeMB = backupSizeMB,
                    EncryptionKeyId = keyId,
                    KeyFilePath = keyFilePath
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Backup process failed: {ex.Message}");
        
                // Clean up any temporary files that might have been created
                try
                {
                    if (File.Exists(backupPath)) File.Delete(backupPath);
                }
                catch { }
        
                return new BackupResult
                {
                    Success = false,
                    BackupFilePath = backupPath,
                    IntegrityHash = string.Empty,
                    BackupSizeMB = 0,
                    EncryptionKeyId = keyId,
                    KeyFilePath = string.Empty
                };
            }
        }       

        // NEW: Method to test decryption with a specific key
        public async Task<bool> TestDecryptionWithKeyAsync(string encryptedFilePath, string keyId)
        {
            try
            {
                var encryptionService = new EncryptionService();
                var cloudStorageService = new CloudStorageService();
                
                // Download the key file
                string tempKeyPath = Path.GetTempFileName();
                bool keyDownloaded = await cloudStorageService.DownloadBackupAsync(
                    $"{keyId}.key", 
                    tempKeyPath, 
                    "backup-keys");

                if (!keyDownloaded)
                {
                    Console.WriteLine($"❌ Key not found: {keyId}");
                    return false;
                }

                // Read the encryption key
                string encryptionKey = await File.ReadAllTextAsync(tempKeyPath);
                File.Delete(tempKeyPath);

                // Test decryption
                string testOutputPath = Path.GetTempFileName() + ".test.bak";
                await encryptionService.DecryptBackupFileAsync(encryptedFilePath, testOutputPath, encryptionKey);
                
                // Verify integrity
                string hash = encryptionService.GenerateIntegrityHash(testOutputPath);
                Console.WriteLine($"✅ Decryption successful with key: {keyId}");
                Console.WriteLine($"   Integrity hash: {hash}");
                
                // Clean up
                File.Delete(testOutputPath);
                
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Decryption test failed: {ex.Message}");
                return false;
            }
        }

        private string BuildConnectionString(SqlServerInstance server)
        {
            var builder = new SqlConnectionStringBuilder
            {
                DataSource = string.IsNullOrEmpty(server.InstanceName) 
                    ? server.ServerName 
                    : $"{server.ServerName}\\{server.InstanceName}",
                InitialCatalog = "master", // Connect to master database for backup operations
                IntegratedSecurity = server.UseWindowsAuth,
                TrustServerCertificate = true,
                ConnectTimeout = 30
            };

            if (!server.UseWindowsAuth && !string.IsNullOrEmpty(server.Username))
            {
                builder.UserID = server.Username;
                builder.Password = server.Password;
            }

            return builder.ToString();
        }

        public async Task<bool> TestConnectionAsync(SqlServerInstance server)
        {
            try
            {
                string connectionString = BuildConnectionString(server);
                using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();
                
                using var command = new SqlCommand("SELECT @@VERSION", connection);
                var result = await command.ExecuteScalarAsync();
                
                Console.WriteLine($"✓ Connection successful to {server.ServerName}");
                Console.WriteLine($"SQL Server version: {result}");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Connection failed to {server.ServerName}: {ex.Message}");
                return false;
            }
        }
    }

}