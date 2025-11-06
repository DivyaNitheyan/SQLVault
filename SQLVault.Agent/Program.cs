using SQLVault.Agent.Services;
using SQLVault.Models.Config;

Console.WriteLine("SQLVault Backup Agent Starting...");

// Load configuration
var config = new BackupConfig
{
    Servers = new List<SqlServerInstance>
    {
        new SqlServerInstance
        {
            ServerName = "APT04-201L234",
            DatabaseName = "MaskingDemo1",
            UseWindowsAuth = true
        }
    },
    DefaultPolicy = new BackupPolicy
    {
        EnableEncryption = true,
        RetentionDays = 30,
        BackupType = "Full"
    }
};

var backupService = new SqlBackupService();

// First test connections
Console.WriteLine("Testing database connections...");
foreach (var server in config.Servers)
{
    await backupService.TestConnectionAsync(server);
}

// Then perform encrypted backups with dynamic keys
Console.WriteLine("\nStarting encrypted backups with dynamic keys...");
foreach (var server in config.Servers)
{
    Console.WriteLine($"Backing up {server.ServerName}.{server.DatabaseName}...");
    
    try
    {
        var result = await backupService.BackupDatabaseWithDynamicEncryptionAsync(server, config.DefaultPolicy);
        if (result.Success)
        {
            Console.WriteLine($"✅ ENCRYPTED BACKUP COMPLETED SUCCESSFULLY!");
            Console.WriteLine($"   Database: {server.DatabaseName}");
            Console.WriteLine($"   Size: {result.BackupSizeMB:F2} MB");
            Console.WriteLine($"   Integrity Hash: {result.IntegrityHash}");
            Console.WriteLine($"   🔑 KEY ID: {result.EncryptionKeyId}");
            Console.WriteLine($"   💡 SAVE THIS KEY ID FOR DECRYPTION!");
            Console.WriteLine($"   Portal: http://localhost:8080/portal");
        }
        else
        {
            Console.WriteLine($"✗ Backup failed for {server.DatabaseName}");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"✗ Backup failed for {server.DatabaseName}: {ex.Message}");
    }
}

Console.WriteLine("\nBackup process completed. Press any key to exit...");
Console.ReadKey();