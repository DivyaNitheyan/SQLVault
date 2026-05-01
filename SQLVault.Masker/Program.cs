using Microsoft.Data.SqlClient;
using SQLVault.Masker.Models.Entities;
using SQLVault.Masker.Services;
using System.Text;

Console.WriteLine(" SQLVault SMART Data Masker");
Console.WriteLine("===============================\n");
Console.WriteLine("  SAFETY: Original database remains untouched\n");

string serverName = "APT04-201L234";

try
{
    // 1. CONNECT TO SQL SERVER
    Console.WriteLine($"Connecting to {serverName}...");
    string masterConnectionString = $"Server={serverName};Database=master;Integrated Security=True;TrustServerCertificate=True;";
    
    using var connection = new SqlConnection(masterConnectionString);
    await connection.OpenAsync();
    
    // 2. LIST DATABASES
    Console.WriteLine("\n AVAILABLE DATABASES:");
    Console.WriteLine(new string('-', 50));
    
    string getDbsQuery = @"
        SELECT name 
        FROM sys.databases 
        WHERE database_id > 4 
        AND state = 0 
        AND name NOT LIKE 'ReportServer%'
        AND name NOT LIKE '%_Masked_%'
        ORDER BY name";
    
    await using var command = new SqlCommand(getDbsQuery, connection);
    await using var reader = await command.ExecuteReaderAsync();
    
    var databases = new List<string>();
    int index = 1;
    
    while (await reader.ReadAsync())
    {
        string dbName = reader.GetString(0);
        databases.Add(dbName);
        Console.WriteLine($"{index,3}. {dbName}");
        index++;
    }
    
    await reader.CloseAsync();
    
    if (databases.Count == 0)
    {
        Console.WriteLine("No user databases found!");
        Console.ReadKey();
        return;
    }
    
    // 3. SELECT DATABASE
    Console.WriteLine(new string('-', 50));
    Console.Write($"\nSelect database (1-{databases.Count}): ");
    
    string input = Console.ReadLine()?.Trim() ?? "";
    
    if (!int.TryParse(input, out int choice) || choice < 1 || choice > databases.Count)
    {
        Console.WriteLine("Invalid selection!");
        Console.ReadKey();
        return;
    }
    
    string selectedDatabase = databases[choice - 1];
    Console.WriteLine($"\nSelected: {selectedDatabase}");
    
    // 4. SELECT MODE
    Console.WriteLine("\n SELECT MASKING MODE:");
    Console.WriteLine("1. Auto-discover and mask all PII");
    Console.WriteLine("2. Custom table/column selection");
    Console.WriteLine("3. Both (Auto + Custom)");
    Console.Write("\nSelect mode (1-3): ");
    
    string modeInput = Console.ReadLine()?.Trim() ?? "1";
    
    var allMaskingRules = new List<MaskingRule>();
    
    if (modeInput == "1" || modeInput == "3")
    {
        // Auto-discover mode
        Console.WriteLine($"\n Scanning {selectedDatabase} for PII columns...");
        
        var discoveryService = new ColumnDiscoveryService($"Server={serverName};Database={selectedDatabase};Integrated Security=True;TrustServerCertificate=True;");
        var autoRules = await discoveryService.DiscoverColumnsAsync(selectedDatabase);
        
        if (autoRules.Count > 0)
        {
            Console.WriteLine($"\n Auto-discovered {autoRules.Count} PII columns:");
            Console.WriteLine(new string('-', 60));
            
            foreach (var rule in autoRules)
            {
                Console.WriteLine($"   • {rule.TableName}.{rule.ColumnName} → {rule.MaskingType}");
            }
            
            Console.WriteLine(new string('-', 60));
            
            Console.Write($"\nInclude these {autoRules.Count} auto-discovered columns? (yes/no): ");
            if (Console.ReadLine()?.ToLower() == "yes")
            {
                allMaskingRules.AddRange(autoRules);
                Console.WriteLine($"✅ Added {autoRules.Count} auto-discovered rules");
            }
        }
        else
        {
            Console.WriteLine("  No PII columns auto-discovered.");
        }
    }
    
    if (modeInput == "2" || modeInput == "3")
    {
        // Custom selection mode
        Console.WriteLine($"\n CUSTOM COLUMN SELECTION FOR: {selectedDatabase}");
        
        var discoveryService = new ColumnDiscoveryService($"Server={serverName};Database={selectedDatabase};Integrated Security=True;TrustServerCertificate=True;");
        
        // Get all tables
        var tables = await discoveryService.GetTablesAsync(selectedDatabase);
        
        if (tables.Count == 0)
        {
            Console.WriteLine("No tables found in database!");
        }
        else
        {
            bool addMoreColumns = true;
            var customRules = new List<CustomRule>();
            
            while (addMoreColumns)
            {
                Console.WriteLine($"\n TABLES IN {selectedDatabase}:");
                Console.WriteLine(new string('-', 60));
                
                for (int i = 0; i < tables.Count; i++)
                {
                    Console.WriteLine($"{i + 1,3}. {tables[i].TableName} ({tables[i].ColumnCount} columns)");
                }
                
                Console.WriteLine(new string('-', 60));
                Console.Write($"\nSelect table (1-{tables.Count}): ");
                
                if (int.TryParse(Console.ReadLine(), out int tableChoice) && 
                    tableChoice >= 1 && tableChoice <= tables.Count)
                {
                    var selectedTable = tables[tableChoice - 1];
                    
                    // Get columns for selected table
                    var columns = await discoveryService.GetColumnsAsync(selectedDatabase, selectedTable.SchemaName, selectedTable.TableName);
                    
                    Console.WriteLine($"\n COLUMNS IN {selectedTable.TableName}:");
                    Console.WriteLine(new string('-', 60));
                    
                    for (int i = 0; i < columns.Count; i++)
                    {
                        var col = columns[i];
                        Console.WriteLine($"{i + 1,3}. {col.ColumnName} ({col.DataType}) {(col.IsNullable ? "NULL" : "NOT NULL")}");
                    }
                    
                    Console.WriteLine(new string('-', 60));
                    
                    // Allow multiple column selection
                    Console.WriteLine("\nSELECT COLUMNS TO MASK:");
                    Console.WriteLine("   • Enter column numbers (e.g., 1,3,5)");
                    Console.WriteLine("   • Enter range (e.g., 1-5)");
                    Console.WriteLine("   • Enter 'all' for all columns");
                    Console.WriteLine("   • Enter 'none' to skip");
                    Console.Write("\nYour selection: ");
                    
                    string columnInput = Console.ReadLine()?.Trim() ?? "";
                    var selectedColumnIndices = new List<int>();
                    
                    if (columnInput.ToLower() == "all")
                    {
                        selectedColumnIndices = Enumerable.Range(1, columns.Count).ToList();
                    }
                    else if (columnInput.ToLower() != "none")
                    {
                        // Parse input like "1,3,5" or "1-5"
                        var parts = columnInput.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        
                        foreach (var part in parts)
                        {
                            if (part.Contains("-"))
                            {
                                // Handle range
                                var rangeParts = part.Split('-');
                                if (rangeParts.Length == 2 && 
                                    int.TryParse(rangeParts[0], out int start) && 
                                    int.TryParse(rangeParts[1], out int end))
                                {
                                    for (int i = start; i <= end; i++)
                                    {
                                        if (i >= 1 && i <= columns.Count)
                                            selectedColumnIndices.Add(i);
                                    }
                                }
                            }
                            else if (int.TryParse(part, out int colNum))
                            {
                                if (colNum >= 1 && colNum <= columns.Count)
                                    selectedColumnIndices.Add(colNum);
                            }
                        }
                    }
                    
                    if (selectedColumnIndices.Count > 0)
                    {
                        Console.WriteLine($"\n SELECT MASKING TYPE FOR {selectedColumnIndices.Count} COLUMNS:");
                        Console.WriteLine("1. Partial (First 2, *, Last 1) - Default for names");
                        Console.WriteLine("2. Email (jo**@domain.com)");
                        Console.WriteLine("3. Phone (12*******9)");
                        Console.WriteLine("4. SSN (***-**-1234)");
                        Console.WriteLine("5. Credit Card (4111********1111)");
                        Console.WriteLine("6. Full (**********)");
                        Console.Write("\nSelect masking type (1-6): ");
                        
                        string maskingTypeInput = Console.ReadLine()?.Trim() ?? "1";
                        string maskingType = maskingTypeInput switch
                        {
                            "2" => "Email",
                            "3" => "Phone",
                            "4" => "SSN",
                            "5" => "CreditCard",
                            "6" => "Full",
                            _ => "Partial"
                        };
                        
                        // Create custom rules
                        foreach (var colIndex in selectedColumnIndices.Distinct())
                        {
                            var column = columns[colIndex - 1];
                            
                            var customRule = new CustomRule
                            {
                                DatabaseName = selectedDatabase,
                                SchemaName = selectedTable.SchemaName,
                                TableName = selectedTable.TableName,
                                ColumnName = column.ColumnName,
                                MaskingType = maskingType,
                                UnmaskedPrefix = maskingType == "Partial" ? 2 : null,
                                UnmaskedSuffix = maskingType == "Partial" ? 1 : null,
                                MaskCharacter = '*'
                            };
                            
                            customRules.Add(customRule);
                            Console.WriteLine($"    Added: {column.ColumnName} → {maskingType}");
                        }
                    }
                }
                
                Console.Write($"\n Add more columns from other tables? (yes/no): ");
                addMoreColumns = Console.ReadLine()?.ToLower() == "yes";
            }
            
            // Convert custom rules to masking rules
            if (customRules.Count > 0)
            {
                var discoveryService2 = new ColumnDiscoveryService($"Server={serverName};Database={selectedDatabase};Integrated Security=True;TrustServerCertificate=True;");
                var customMaskingRules = discoveryService2.ConvertCustomRulesToMaskingRules(customRules);
                allMaskingRules.AddRange(customMaskingRules);
                
                Console.WriteLine($"\n✅ Added {customRules.Count} custom masking rules");
            }
        }
    }
    
    // 5. SUMMARY AND CONFIRMATION
    if (allMaskingRules.Count == 0)
    {
        Console.WriteLine("\n  No masking rules selected. Operation cancelled.");
        Console.ReadKey();
        return;
    }
    
    Console.WriteLine("\n" + new string('=', 70));
    Console.WriteLine(" MASKING SUMMARY");
    Console.WriteLine(new string('=', 70));
    
    // Group by table
    var groupedRules = allMaskingRules.GroupBy(r => r.TableName);
    
    foreach (var group in groupedRules)
    {
        Console.WriteLine($"\n Table: {group.Key}");
        Console.WriteLine(new string('-', 50));
        
        foreach (var rule in group)
        {
            Console.WriteLine($"   • {rule.ColumnName} → {rule.MaskingType}");
        }
    }
    
    Console.WriteLine($"\n Total: {allMaskingRules.Count} columns to mask");
    Console.WriteLine(new string('=', 70));
    
    // 6. FINAL CONFIRMATION
    Console.Write($"\n PROCEED with safe masking? Type 'MASK' to confirm: ");
    string confirmation = Console.ReadLine()?.ToUpper() ?? "";
    
    if (confirmation != "MASK")
    {
        Console.WriteLine("Operation cancelled.");
        Console.ReadKey();
        return;
    }
    
    // 7. EXECUTE MASKING
    Console.WriteLine("\n" + new string('=', 70));
    Console.WriteLine(" STARTING SAFE DATA MASKING PROCESS");
    Console.WriteLine(new string('=', 70));
    
    var masker = new WorkingSafeMaskingService(serverName);
    var result = await masker.SafeMaskDatabaseWithCustomRulesAsync(selectedDatabase, allMaskingRules);
    
    // 8. SHOW RESULTS
    Console.WriteLine("\n" + new string('=', 70));
    Console.WriteLine(" MASKING RESULTS");
    Console.WriteLine(new string('=', 70));
    
    if (result.Status == "Completed")
    {
        Console.WriteLine(" SUCCESS! Data masking completed successfully.");
        Console.WriteLine(new string('-', 70));
        
        Console.WriteLine($" Source Database:    {result.SourceDatabase}");
        Console.WriteLine($" Database Copied:    Yes");
        Console.WriteLine($" Columns Masked:     {result.MaskedColumns}");
        Console.WriteLine($" Rows Affected:      {result.RowsMasked:N0}");
        Console.WriteLine($" Processing Time:    {result.ProcessingTimeSeconds:F2} seconds");
        Console.WriteLine($" Temp DB Cleaned:    {(result.TempDatabaseDropped ? "Yes" : "No")}");
        
        Console.WriteLine(new string('-', 70));
        
        if (result.BackupCreated && !string.IsNullOrEmpty(result.BackupFilePath))
        {
            Console.WriteLine($" BACKUP CREATED SUCCESSFULLY:");
            Console.WriteLine($"    Location: {result.BackupFilePath}");
            
            if (File.Exists(result.BackupFilePath))
            {
                var fileInfo = new FileInfo(result.BackupFilePath);
                Console.WriteLine($"    Size: {fileInfo.Length / 1024 / 1024:N2} MB");
                Console.WriteLine($"    Created: {fileInfo.CreationTime:yyyy-MM-dd HH:mm:ss}");
                
                Console.WriteLine($"\n To restore:");
                Console.WriteLine($"   .\\restore-verify.ps1 -BackupFile \"{result.BackupFilePath}\"");
            }
        }
        
        Console.WriteLine(new string('=', 70));
        Console.WriteLine("\n✅ YOUR ORIGINAL DATABASE IS COMPLETELY UNTOUCHED AND SAFE!");
    }
    else
    {
        Console.WriteLine("❌ MASKING FAILED");
        Console.WriteLine(new string('-', 70));
        Console.WriteLine($"Error: {result.ErrorMessage}");
        Console.WriteLine(new string('=', 70));
    }
}
catch (Exception ex)
{
    Console.WriteLine($"\n❌ UNEXPECTED ERROR: {ex.Message}");
    if (ex.InnerException != null)
    {
        Console.WriteLine($"Inner Exception: {ex.InnerException.Message}");
    }
}

Console.WriteLine("\nPress any key to exit...");
Console.ReadKey();