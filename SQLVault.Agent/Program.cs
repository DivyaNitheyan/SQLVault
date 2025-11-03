using SQLVault.Agent.Services;
using SQLVault.Models.Config;

Console.WriteLine("SQLVault Backup Agent Starting...");

// Load configuration - REPLACE THESE WITH YOUR ACTUAL SERVER DETAILS
var config = new BackupConfig
{
    Servers = new List<SqlServerInstance>
    {
        new SqlServerInstance
        {
            ServerName = "APT04-201L234",  // Replace with actual server name
            DatabaseName = "MaskingDemo1", // Replace with actual database name
            UseWindowsAuth = true  // Set to false if using SQL auth
            // Username = "your_username", // Uncomment if using SQL auth
            // Password = "your_password"  // Uncomment if using SQL auth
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

// Then perform backups
Console.WriteLine("\nStarting backups...");
foreach (var server in config.Servers)
{
    Console.WriteLine($"Backing up {server.ServerName}.{server.DatabaseName}...");
    
    try
    {
        var success = await backupService.BackupDatabaseAsync(server, config.DefaultPolicy);
        if (success)
        {
            Console.WriteLine($"✓ Backup completed successfully for {server.DatabaseName}");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"✗ Backup failed for {server.DatabaseName}: {ex.Message}");
    }
}

Console.WriteLine("Backup process completed. Press any key to exit...");
Console.ReadKey();