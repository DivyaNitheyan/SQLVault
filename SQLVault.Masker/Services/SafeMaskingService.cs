using Microsoft.Data.SqlClient;
using SQLVault.Masker.Models.Entities;

namespace SQLVault.Masker.Services
{
    public class WorkingSafeMaskingService
    {
        private readonly string _masterConnectionString;
        private readonly string _serverName;

        public WorkingSafeMaskingService(string serverName)
        {
            _serverName = serverName;
            _masterConnectionString = $"Server={serverName};Database=master;Integrated Security=True;TrustServerCertificate=True;";
        }

        public async Task<MaskingResult> SafeMaskDatabaseWithCustomRulesAsync(
    string sourceDatabase,
    List<MaskingRule> customRules,
    string? targetDatabase = null)
        {
            var result = new MaskingResult
            {
                SourceDatabase = sourceDatabase,
                StartTime = DateTime.UtcNow,
                Status = "Started"
            };

            // Use SEPARATE connections for different operations
            SqlConnection? masterConnection = null;
            SqlConnection? targetConnection = null;

            try
            {
                // 1. Connect to master for database operations
                masterConnection = new SqlConnection(_masterConnectionString);
                await masterConnection.OpenAsync();

                // Backup path
                string backupPath = @"C:\SQLVaultStorage\Backups\Masked";
                Console.WriteLine($" Backup will be saved to: {backupPath}");

                // Validate source database
                Console.WriteLine($" Validating source database '{sourceDatabase}'...");
                if (!await DatabaseExistsAsync(masterConnection, sourceDatabase))
                {
                    result.Status = "Failed";
                    result.ErrorMessage = $"Source database '{sourceDatabase}' does not exist";
                    return result;
                }

                // Generate target database name
                if (string.IsNullOrEmpty(targetDatabase))
                {
                    targetDatabase = $"{sourceDatabase}_Masked_{DateTime.Now:yyyyMMdd_HHmmss}";
                }
                result.TargetDatabase = targetDatabase;

                Console.WriteLine($" Will create copy as: {targetDatabase}");

                // 2. CREATE COPY OF DATABASE
                Console.WriteLine($"\n Step 1/4: Creating database copy...");
                await CopyDatabaseWithRetry(masterConnection, sourceDatabase, targetDatabase);
                result.DatabaseCopied = true;

                // 3. APPLY CUSTOM MASKING RULES
                Console.WriteLine($"\n Step 2/4: Applying custom masking rules...");

                // Create SEPARATE connection for target database operations
                string targetConnectionString = $"Server={_serverName};Database={targetDatabase};Integrated Security=True;TrustServerCertificate=True;";
                targetConnection = new SqlConnection(targetConnectionString);
                await targetConnection.OpenAsync();

                var maskingService = new SimpleDataMaskingService(targetConnectionString);
                int successCount = 0;

                // Group rules by table for better organization
                var groupedRules = customRules.GroupBy(r => $"{r.SchemaName}.{r.TableName}");

                foreach (var group in groupedRules)
                {
                    Console.WriteLine($"\n    Table: {group.Key}");
                    Console.WriteLine($"   {new string('-', 40)}");

                    foreach (var rule in group)
                    {
                        Console.Write($"     • {rule.ColumnName} ({rule.MaskingType})... ");
                        try
                        {
                            var job = await maskingService.MaskDataAsync(rule);

                            if (job.Status == "Completed")
                            {
                                Console.WriteLine($"✅ {job.RowsMasked} rows");
                                result.RowsMasked += job.RowsMasked ?? 0;
                                successCount++;
                            }
                            else
                            {
                                Console.WriteLine($"❌ Failed: {job.ErrorMessage}");
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"❌ Error: {ex.Message}");
                        }
                    }
                }

                result.MaskedColumns = successCount;
                Console.WriteLine($"\n✅ Successfully masked {successCount} out of {customRules.Count} columns");
        
                // 4. CREATE BACKUP
                Console.WriteLine($"\n Step 4/5: Creating backup file...");

                // CLOSE target connection before backup to release locks
                if (targetConnection != null)
                {
                    await targetConnection.CloseAsync();
                    targetConnection = null;
                    await Task.Delay(1000); // Wait for connections to close
                }

                // Ensure MULTI_USER mode before backup
                await EnsureMultiUserMode(masterConnection, targetDatabase!);

                string backupFile = await CreateBackupWithRetry(masterConnection, targetDatabase!, backupPath);
                result.BackupFilePath = backupFile;
                result.BackupCreated = true;

                Console.WriteLine($"✅ Backup created: {backupFile}");

                // Verify backup exists
                if (File.Exists(backupFile))
                {
                    var fileInfo = new FileInfo(backupFile);
                    Console.WriteLine($" Backup size: {fileInfo.Length / 1024 / 1024:N2} MB");
                    Console.WriteLine($" Created: {fileInfo.CreationTime}");
                }

                // 5. CLEANUP - Use AGGRESSIVE method
                Console.WriteLine($"\n Step 5/5: Cleaning up temporary database...");
                await ForceDropDatabase(masterConnection, targetDatabase!);
                result.TempDatabaseDropped = true;

                result.Status = "Completed";
                result.EndTime = DateTime.UtcNow;
                result.ProcessingTimeSeconds = (decimal)(result.EndTime.Value - result.StartTime).TotalSeconds;

                return result;
            }
            catch (Exception ex)
            {
                result.Status = "Failed";
                result.ErrorMessage = ex.Message;
                result.EndTime = DateTime.Now;

                Console.WriteLine($"\n❌ Error: {ex.Message}");
                return result;
            }
            finally
            {
                // Ensure all connections are closed
                if (targetConnection != null)
                {
                    await targetConnection.CloseAsync();
                }
                if (masterConnection != null)
                {
                    await masterConnection.CloseAsync();
                }
            }
        }

        private async Task ForceDropDatabase(SqlConnection masterConnection, string databaseName)
        {
            try
            {
                Console.WriteLine($"   Force dropping: {databaseName}");

                // Get current session ID
                string getSessionQuery = "SELECT @@SPID";
                await using var sessionCmd = new SqlCommand(getSessionQuery, masterConnection);
                int currentSessionId = Convert.ToInt32(await sessionCmd.ExecuteScalarAsync());

                // AGGRESSIVE cleanup script
                string cleanupScript = $@"
                    USE master;
                    
                    -- Step 1: Kill ALL connections except current session
                    DECLARE @KillSql NVARCHAR(MAX) = '';
                    
                    SELECT @KillSql = @KillSql + 'KILL ' + CAST(session_id AS NVARCHAR(10)) + '; '
                    FROM sys.dm_exec_sessions 
                    WHERE database_id = DB_ID('{databaseName}')
                    AND session_id != {currentSessionId};  -- Don't kill ourselves
                    
                    IF LEN(@KillSql) > 0
                    BEGIN
                        EXEC sp_executesql @KillSql;
                        WAITFOR DELAY '00:00:02';  -- Wait 2 seconds
                    END
                    
                    -- Step 2: Try to drop normally first
                    BEGIN TRY
                        DROP DATABASE [{databaseName}];
                        PRINT '✅ Dropped normally';
                        RETURN;
                    END TRY
                    BEGIN CATCH
                        PRINT 'Normal drop failed: ' + ERROR_MESSAGE();
                    END CATCH
                    
                    -- Step 3: Set SINGLE_USER and drop
                    BEGIN TRY
                        ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                        WAITFOR DELAY '00:00:01';
                        DROP DATABASE [{databaseName}];
                        PRINT '✅ Dropped with SINGLE_USER';
                        RETURN;
                    END TRY
                    BEGIN CATCH
                        PRINT 'SINGLE_USER drop failed: ' + ERROR_MESSAGE();
                    END CATCH
                    
                    -- Step 4: Set OFFLINE and drop
                    BEGIN TRY
                        ALTER DATABASE [{databaseName}] SET OFFLINE WITH ROLLBACK IMMEDIATE;
                        WAITFOR DELAY '00:00:02';
                        DROP DATABASE [{databaseName}];
                        PRINT '✅ Dropped with OFFLINE';
                        RETURN;
                    END TRY
                    BEGIN CATCH
                        PRINT 'OFFLINE drop failed: ' + ERROR_MESSAGE();
                    END CATCH
                    
                    -- Step 5: EMERGENCY mode (last resort)
                    BEGIN TRY
                        ALTER DATABASE [{databaseName}] SET EMERGENCY;
                        ALTER DATABASE [{databaseName}] SET SINGLE_USER;
                        DROP DATABASE [{databaseName}];
                        PRINT '✅ Dropped with EMERGENCY';
                        RETURN;
                    END TRY
                    BEGIN CATCH
                        PRINT '❌ ALL METHODS FAILED: ' + ERROR_MESSAGE();
                        PRINT 'Database needs manual cleanup in SSMS.';
                    END CATCH";

                await using var cmd = new SqlCommand(cleanupScript, masterConnection);
                await cmd.ExecuteNonQueryAsync();

                Console.WriteLine($"   ✅ Database cleanup completed");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"    Force drop failed: {ex.Message}");
                Console.WriteLine($"    Manual cleanup required for: {databaseName}");
                throw;
            }
        }

        private async Task EnsureMultiUserMode(SqlConnection connection, string databaseName)
        {
            try
            {
                // Always set to MULTI_USER before backup
                string multiUserQuery = $@"
                    IF EXISTS (SELECT * FROM sys.databases WHERE name = '{databaseName}')
                    BEGIN
                        ALTER DATABASE [{databaseName}] SET MULTI_USER;
                    END";

                await using var cmd = new SqlCommand(multiUserQuery, connection);
                await cmd.ExecuteNonQueryAsync();
                Console.WriteLine($"   ✅ Ensured {databaseName} is MULTI_USER");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"     Could not set MULTI_USER: {ex.Message}");
            }
        }

        private async Task<bool> DatabaseExistsAsync(SqlConnection connection, string databaseName)
        {
            string query = $"SELECT COUNT(*) FROM sys.databases WHERE name = @DatabaseName";
            await using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@DatabaseName", databaseName);

            var count = await command.ExecuteScalarAsync();
            return Convert.ToInt32(count) > 0;
        }

        private async Task CopyDatabaseWithRetry(SqlConnection connection, string sourceDb, string targetDb, int maxRetries = 3)
        {
            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    Console.WriteLine($"   Attempt {attempt}/{maxRetries}...");

                    // Create empty database
                    await using var createCmd = new SqlCommand($"CREATE DATABASE [{targetDb}]", connection);
                    await createCmd.ExecuteNonQueryAsync();
                    Console.WriteLine("   ✅ Created empty database");

                    // Get tables from source
                    await using var useSourceCmd = new SqlCommand($"USE [{sourceDb}]", connection);
                    await useSourceCmd.ExecuteNonQueryAsync();

                    string getTablesQuery = @"
                        SELECT SCHEMA_NAME(schema_id) as SchemaName, name as TableName
                        FROM sys.tables 
                        WHERE is_ms_shipped = 0
                        ORDER BY SchemaName, TableName";

                    await using var tablesCmd = new SqlCommand(getTablesQuery, connection);
                    await using var reader = await tablesCmd.ExecuteReaderAsync();

                    var tables = new List<(string Schema, string Table)>();
                    while (await reader.ReadAsync())
                    {
                        tables.Add((reader.GetString(0), reader.GetString(1)));
                    }
                    await reader.CloseAsync();

                    Console.WriteLine($"   Found {tables.Count} tables to copy");

                    // Copy each table
                    int copied = 0;
                    foreach (var table in tables)
                    {
                        try
                        {
                            // Switch to target database
                            await using var useTargetCmd = new SqlCommand($"USE [{targetDb}]", connection);
                            await useTargetCmd.ExecuteNonQueryAsync();

                            string copyQuery = $@"
                                SELECT * INTO [{table.Schema}].[{table.Table}] 
                                FROM [{sourceDb}].[{table.Schema}].[{table.Table}]";

                            await using var copyCmd = new SqlCommand(copyQuery, connection);
                            await copyCmd.ExecuteNonQueryAsync();

                            copied++;
                            if (copied % 10 == 0 || copied == tables.Count)
                                Console.WriteLine($"   Copied {copied}/{tables.Count} tables");
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"     Skipped {table.Schema}.{table.Table}: {ex.Message}");
                        }
                    }

                    Console.WriteLine($"   ✅ Successfully copied {copied} tables");
                    return;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"   Attempt {attempt} failed: {ex.Message}");

                    if (attempt < maxRetries)
                    {
                        await Task.Delay(1000);
                    }
                    else
                    {
                        throw new Exception($"Failed to copy database after {maxRetries} attempts: {ex.Message}");
                    }
                }
            }
        }

        private async Task<string> CreateBackupWithRetry(SqlConnection connection, string databaseName, string backupPath, int maxRetries = 3)
        {
            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    Console.WriteLine($"   Backup attempt {attempt}/{maxRetries}...");

                    // Ensure directory exists
                    if (!Directory.Exists(backupPath))
                    {
                        Directory.CreateDirectory(backupPath);
                        Console.WriteLine($"   Created directory: {backupPath}");
                    }

                    // Generate backup filename
                    string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    string backupFile = Path.Combine(backupPath, $"{databaseName}_{timestamp}.bak");

                    Console.WriteLine($"   Creating: {backupFile}");

                    // Backup command
                    string backupQuery = $@"
                        BACKUP DATABASE [{databaseName}] 
                        TO DISK = '{backupFile}' 
                        WITH INIT, STATS = 5";

                    await using var command = new SqlCommand(backupQuery, connection);
                    await command.ExecuteNonQueryAsync();

                    // Wait and verify
                    await Task.Delay(2000);

                    if (File.Exists(backupFile))
                    {
                        Console.WriteLine($"   ✅ Backup file verified: {backupFile}");
                        return backupFile;
                    }
                    else
                    {
                        throw new Exception("Backup file was not created");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"   Backup attempt {attempt} failed: {ex.Message}");

                    if (attempt < maxRetries)
                    {
                        await Task.Delay(2000);
                    }
                    else
                    {
                        throw new Exception($"Failed to create backup after {maxRetries} attempts: {ex.Message}");
                    }
                }
            }

            throw new Exception("Backup creation failed");
        }
    }

    public class MaskingResult
    {
        public string SourceDatabase { get; set; } = string.Empty;
        public string? TargetDatabase { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public string Status { get; set; } = "Started";
        public bool DatabaseCopied { get; set; }
        public int MaskedColumns { get; set; }
        public long RowsMasked { get; set; }
        public bool BackupCreated { get; set; }
        public string? BackupFilePath { get; set; }
        public bool TempDatabaseDropped { get; set; }
        public decimal? ProcessingTimeSeconds { get; set; }
        public string? ErrorMessage { get; set; }
    }
}