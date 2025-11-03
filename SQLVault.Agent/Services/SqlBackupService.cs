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

           // Or use SQL Server's default backup path (more reliable)
           // string backupPath = $@"C:\Program Files\Microsoft SQL Server\MSSQL16.SQLEXPRESS\MSSQL\Backup\{backupFileName}";

            Console.WriteLine($"Starting backup of {server.DatabaseName} to {backupPath}");

            // Execute BACKUP command
            string backupCommand = $@"
                BACKUP DATABASE [{server.DatabaseName}]
                TO DISK = '{backupPath}'
                WITH FORMAT, INIT, SKIP, NOREWIND, NOUNLOAD, STATS = 10";

           /* if (policy.EnableEncryption)
            {
                backupCommand += $", ENCRYPTION (ALGORITHM = AES_256, SERVER CERTIFICATE = [BackupCertificate])";
            }*/

            using var command = new SqlCommand(backupCommand, connection);
            await command.ExecuteNonQueryAsync();

            Console.WriteLine($"Backup completed successfully: {backupPath}");

            // TODO: Add encryption, cloud upload, verification here

            return true;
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