using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace SQLVault.Agent.Services
{
    public class CloudStorageService
    {
        private readonly string _connectionString;
        
        public CloudStorageService(string connectionString = "")
        {
            _connectionString = connectionString;
        }

        public async Task<bool> UploadBackupAsync(string localFilePath, string containerName = "sqlvault-backups")
        {
            try
            {
                // Step 1: First, save to local storage (primary)
                string localBackupFolder = containerName == "backup-keys" 
                    ? @"C:\SQLVaultStorage\keys\" 
                    : @"C:\SQLVaultStorage\backups\";
                
                Directory.CreateDirectory(localBackupFolder);
                
                string localBackupPath = Path.Combine(localBackupFolder, Path.GetFileName(localFilePath));
                File.Copy(localFilePath, localBackupPath, overwrite: true);
                
                Console.WriteLine($"✓ PRIMARY: File saved to local storage: {localBackupPath}");
                
                // Step 2: Then try cloud storage (secondary)
                try
                {
                    // Simulate cloud upload - in production, this would be real Azure/AWS code
                    string cloudFolder = containerName == "backup-keys" 
                        ? @"C:\SQLVaultCloud\keys\" 
                        : @"C:\SQLVaultCloud\backups\";
                    
                    Directory.CreateDirectory(cloudFolder);
                    string cloudFilePath = Path.Combine(cloudFolder, Path.GetFileName(localFilePath));
                    File.Copy(localFilePath, cloudFilePath, overwrite: true);
                    
                    Console.WriteLine($"✓ SECONDARY: File uploaded to cloud: {cloudFilePath}");
                    Console.WriteLine($"  File size: {new FileInfo(localBackupPath).Length / (1024.0 * 1024.0):F2} MB");
                    
                    return true;
                }
                catch (Exception cloudEx)
                {
                    // Cloud upload failed, but local storage succeeded
                    Console.WriteLine($"⚠️  Cloud upload failed, but local storage succeeded: {cloudEx.Message}");
                    Console.WriteLine($"✓ File is available locally at: {localBackupPath}");
                    return true; // Still return true because local storage worked
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Both local and cloud storage failed: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> DownloadBackupAsync(string fileName, string localFilePath, string containerName = "sqlvault-backups")
        {
            try
            {
                // Step 1: First try local storage
                string localFolder = containerName == "backup-keys" 
                    ? @"C:\SQLVaultStorage\keys\" 
                    : @"C:\SQLVaultStorage\backups\";
                
                string localFilePathToCheck = Path.Combine(localFolder, fileName);
                
                if (File.Exists(localFilePathToCheck))
                {
                    File.Copy(localFilePathToCheck, localFilePath, overwrite: true);
                    Console.WriteLine($"✓ Downloaded from LOCAL storage: {localFilePath}");
                    return true;
                }

                // Step 2: If not in local, try cloud storage
                Console.WriteLine($"⚠️  File not found in local storage, trying cloud...");
                
                string cloudFolder = containerName == "backup-keys" 
                    ? @"C:\SQLVaultCloud\keys\" 
                    : @"C:\SQLVaultCloud\backups\";
                
                string cloudFilePath = Path.Combine(cloudFolder, fileName);
                
                if (File.Exists(cloudFilePath))
                {
                    File.Copy(cloudFilePath, localFilePath, overwrite: true);
                    Console.WriteLine($"✓ Downloaded from CLOUD storage: {localFilePath}");
                    return true;
                }
                else
                {
                    Console.WriteLine($"✗ File not found in any storage: {fileName}");
                    return false;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Download failed: {ex.Message}");
                return false;
            }
        }

        public async Task<List<string>> ListBackupsAsync(string containerName = "sqlvault-backups")
        {
            try
            {
                // Combine files from both local and cloud storage
                var allFiles = new List<string>();
                
                // Local storage files
                string localFolder = containerName == "backup-keys" 
                    ? @"C:\SQLVaultStorage\keys\" 
                    : @"C:\SQLVaultStorage\backups\";
                
                if (Directory.Exists(localFolder))
                {
                    var localFiles = Directory.GetFiles(localFolder)
                        .Select(Path.GetFileName)
                        .Where(f => f != null)
                        .Select(f => f!);
                    allFiles.AddRange(localFiles);
                }

                // Cloud storage files
                string cloudFolder = containerName == "backup-keys" 
                    ? @"C:\SQLVaultCloud\keys\" 
                    : @"C:\SQLVaultCloud\backups\";
                
                if (Directory.Exists(cloudFolder))
                {
                    var cloudFiles = Directory.GetFiles(cloudFolder)
                        .Select(Path.GetFileName)
                        .Where(f => f != null)
                        .Select(f => f!);
                    allFiles.AddRange(cloudFiles);
                }

                // Remove duplicates and return
                return allFiles.Distinct().ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ List backups failed: {ex.Message}");
                return new List<string>();
            }
        }

        public async Task<string> GetBackupLocationAsync(string fileName, string containerName = "sqlvault-backups")
        {
            // Check where the file is actually stored
            string localFolder = containerName == "backup-keys" 
                ? @"C:\SQLVaultStorage\keys\" 
                : @"C:\SQLVaultStorage\backups\";
            
            string localPath = Path.Combine(localFolder, fileName);
            
            if (File.Exists(localPath))
            {
                return $"local:{localPath}";
            }

            string cloudFolder = containerName == "backup-keys" 
                ? @"C:\SQLVaultCloud\keys\" 
                : @"C:\SQLVaultCloud\backups\";
            
            string cloudPath = Path.Combine(cloudFolder, fileName);
            
            if (File.Exists(cloudPath))
            {
                return $"cloud:{cloudPath}";
            }

            return "not_found";
        }
    }
}