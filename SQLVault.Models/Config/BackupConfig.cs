namespace SQLVault.Models.Config
{
    public class BackupConfig
    {
        public List<SqlServerInstance> Servers { get; set; } = new();
        public BackupPolicy DefaultPolicy { get; set; } = new();
    }
    public class BackupResult
    {
        public bool Success { get; set; }
        public string BackupFilePath { get; set; } = string.Empty;
        public string IntegrityHash { get; set; } = string.Empty;
        public double BackupSizeMB { get; set; }
        public bool EncryptionVerified { get; set; }
        public string EncryptionKeyId { get; set; } = string.Empty;
        public string KeyFilePath { get; set; } = string.Empty;
    }

    public class SqlServerInstance
    {
        public string ServerName { get; set; } = string.Empty;
        public string InstanceName { get; set; } = string.Empty;
        public string DatabaseName { get; set; } = string.Empty;
        public bool UseWindowsAuth { get; set; } = true;
        public string? Username { get; set; }
        public string? Password { get; set; }
        public string? BackupPolicyName { get; set; }
    }

    public class BackupPolicy
    {
        public string Name { get; set; } = "Default";
        public string BackupType { get; set; } = "Full"; // Full, Differential, Log
        public string Schedule { get; set; } = "Daily";
        public int RetentionDays { get; set; } = 30;
        public bool EnableEncryption { get; set; } = true;
        public string EncryptionKey { get; set; } = string.Empty;
        public string CloudStoragePath { get; set; } = string.Empty;
    }
}