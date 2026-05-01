using Microsoft.Data.SqlClient;
using SQLVault.Masker.Models.Entities;
using System.Data;
using System.Text.RegularExpressions;

namespace SQLVault.Masker.Services
{
    public class ColumnDiscoveryService
    {
        private readonly string _connectionString;

        // PII patterns and keywords
        private readonly Dictionary<string, List<string>> _piiPatterns = new()
        {
            ["name"] = new List<string>
            {
                "name", "fullname", "firstname", "lastname", "custname",
                "customer_name", "empname", "person_name", "full_name",
                "givenname", "surname", "nickname", "displayname"
            },

            ["email"] = new List<string>
            {
                "email", "e_mail", "mail", "emailaddress", "email_addr",
                "electronicmail", "useremail", "custemail", "contactemail"
            },

            ["phone"] = new List<string>
            {
                "phone", "telephone", "mobile", "cellphone", "cell_phone",
                "phonenumber", "phone_no", "contactno", "contactnumber",
                "telephonenumber", "mobilenumber", "homephone", "workphone"
            },

            ["ssn"] = new List<string>
            {
                "ssn", "socialsecurity", "social_security", "taxid",
                "tax_id", "nationalid", "national_id", "identitynumber",
                "identity_number", "personalid", "personal_id"
            },

            ["address"] = new List<string>
            {
                "address", "street", "city", "state", "zipcode",
                "postalcode", "country", "location", "addr", "residence",
                "homeaddress", "mailingaddress", "billingaddress"
            },

            ["creditcard"] = new List<string>
            {
                "creditcard", "credit_card", "cardnumber", "card_no",
                "ccnumber", "cc_no", "paymentcard", "debitcard",
                "bankcard", "card", "cc", "pan", "primaryaccountnumber"
            },

            ["dob"] = new List<string>
            {
                "dob", "dateofbirth", "birthdate", "birth_day",
                "birthdate", "age", "birth_year", "date_of_birth"
            },

            ["salary"] = new List<string>
            {
                "salary", "income", "wage", "pay", "compensation",
                "earnings", "revenue", "annualincome", "monthlysalary",
                "hourlywage", "stipend", "remuneration"
            }
        };

        // Data type to masking type mapping
        private readonly Dictionary<string, string> _dataTypeMapping = new()
        {
            ["nvarchar"] = "Partial",
            ["varchar"] = "Partial",
            ["char"] = "Partial",
            ["nchar"] = "Partial",
            ["text"] = "Partial",
            ["ntext"] = "Partial",
            ["datetime"] = "Date",
            ["date"] = "Date",
            ["datetime2"] = "Date",
            ["smalldatetime"] = "Date",
            ["int"] = "Numeric",
            ["bigint"] = "Numeric",
            ["smallint"] = "Numeric",
            ["tinyint"] = "Numeric",
            ["decimal"] = "Numeric",
            ["numeric"] = "Numeric",
            ["money"] = "Numeric",
            ["float"] = "Numeric",
            ["real"] = "Numeric"
        };

        public ColumnDiscoveryService(string connectionString)
        {
            _connectionString = connectionString;
        }

        // NEW: Get all tables in database
        public async Task<List<TableInfo>> GetTablesAsync(string databaseName, string schemaName = "dbo")
        {
            var tables = new List<TableInfo>();

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            // Switch to target database
            await using var useDbCommand = new SqlCommand($"USE [{databaseName}]", connection);
            await useDbCommand.ExecuteNonQueryAsync();

            string query = @"
                SELECT 
                    TABLE_SCHEMA,
                    TABLE_NAME,
                    TABLE_TYPE,
                    (SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS c 
                     WHERE c.TABLE_SCHEMA = t.TABLE_SCHEMA 
                     AND c.TABLE_NAME = t.TABLE_NAME) as ColumnCount
                FROM INFORMATION_SCHEMA.TABLES t
                WHERE TABLE_TYPE = 'BASE TABLE'
                AND TABLE_SCHEMA = @SchemaName
                ORDER BY TABLE_NAME";

            await using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@SchemaName", schemaName);

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(new TableInfo
                {
                    SchemaName = reader.GetString(0),
                    TableName = reader.GetString(1),
                    TableType = reader.GetString(2),
                    ColumnCount = reader.GetInt32(3)
                });
            }

            return tables;
        }

        // NEW: Get all columns in a table
        public async Task<List<ColumnInfo>> GetColumnsAsync(string databaseName, string schemaName, string tableName)
        {
            var columns = new List<ColumnInfo>();

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            // Switch to target database
            await using var useDbCommand = new SqlCommand($"USE [{databaseName}]", connection);
            await useDbCommand.ExecuteNonQueryAsync();

            string query = @"
        SELECT 
            COLUMN_NAME,
            DATA_TYPE,
            IS_NULLABLE,
            CHARACTER_MAXIMUM_LENGTH,
            NUMERIC_PRECISION,
            NUMERIC_SCALE,
            ORDINAL_POSITION
        FROM INFORMATION_SCHEMA.COLUMNS 
        WHERE TABLE_SCHEMA = @SchemaName 
        AND TABLE_NAME = @TableName
        ORDER BY ORDINAL_POSITION";

            await using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@SchemaName", schemaName);
            command.Parameters.AddWithValue("@TableName", tableName);

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                columns.Add(new ColumnInfo
                {
                    ColumnName = reader.GetString(0),
                    DataType = reader.GetString(1),
                    IsNullable = reader.GetString(2) == "YES",
                    // FIXED: Handle different numeric types properly
                    MaxLength = reader.IsDBNull(3) ? (int?)null : Convert.ToInt32(reader[3]),
                    NumericPrecision = reader.IsDBNull(4) ? (int?)null : Convert.ToInt32(reader[4]),
                    NumericScale = reader.IsDBNull(5) ? (int?)null : Convert.ToInt32(reader[5]),
                    Position = reader.GetInt32(6)
                });
            }

            return columns;
        }

        // NEW: Convert custom rules to masking rules
        public List<MaskingRule> ConvertCustomRulesToMaskingRules(List<CustomRule> customRules)
        {
            var maskingRules = new List<MaskingRule>();

            foreach (var customRule in customRules)
            {
                var maskingRule = new MaskingRule
                {
                    RuleId = Guid.NewGuid(),
                    RuleName = $"Custom_Mask_{customRule.TableName}_{customRule.ColumnName}",
                    DatabaseName = customRule.DatabaseName,
                    SchemaName = customRule.SchemaName,
                    TableName = customRule.TableName,
                    ColumnName = customRule.ColumnName,
                    DataType = "nvarchar", // Will be detected during execution
                    MaskingType = customRule.MaskingType,
                    UnmaskedPrefix = customRule.UnmaskedPrefix,
                    UnmaskedSuffix = customRule.UnmaskedSuffix,
                    MaskCharacter = customRule.MaskCharacter,
                    CustomPattern = customRule.CustomPattern,
                    ReplacementPattern = customRule.ReplacementPattern,
                    BatchSize = 1000,
                    IsActive = customRule.IsActive
                };

                maskingRules.Add(maskingRule);
            }

            return maskingRules;
        }

        public async Task<List<MaskingRule>> DiscoverColumnsAsync(string databaseName, string schemaName = "dbo")
        {
            var rules = new List<MaskingRule>();

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            // Switch to target database
            await using var useDbCommand = new SqlCommand($"USE [{databaseName}]", connection);
            await useDbCommand.ExecuteNonQueryAsync();

            // Get all tables in the schema
            var tables = await GetTablesAsync(connection, schemaName);
            Console.WriteLine($"Found {tables.Count} tables in schema '{schemaName}'");

            foreach (var table in tables)
            {
                Console.WriteLine($"\n Analyzing table: {schemaName}.{table}");

                // Get columns for this table
                var columns = await GetColumnsAsync(connection, schemaName, table);

                foreach (var column in columns)
                {
                    // Analyze column name
                    var piiType = DetectPII(column.ColumnName.ToLower(), column.DataType);

                    if (!string.IsNullOrEmpty(piiType))
                    {
                        var rule = CreateMaskingRule(databaseName, schemaName, table, column, piiType);
                        rules.Add(rule);

                        Console.WriteLine($"   ✅ Found PII: {column.ColumnName} ({column.DataType}) → {piiType}");
                    }
                    else
                    {
                        Console.WriteLine($"     Skip: {column.ColumnName} ({column.DataType}) - No PII detected");
                    }
                }
            }

            return rules;
        }
        private async Task<List<string>> GetTablesAsync(SqlConnection connection, string schemaName)
        {
            var tables = new List<string>();

            string query = @"
                SELECT TABLE_NAME 
                FROM INFORMATION_SCHEMA.TABLES 
                WHERE TABLE_SCHEMA = @SchemaName 
                AND TABLE_TYPE = 'BASE TABLE'
                ORDER BY TABLE_NAME";

            await using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@SchemaName", schemaName);

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }

            return tables;
        }

        private async Task<List<ColumnInfo>> GetColumnsAsync(SqlConnection connection, string schemaName, string tableName)
        {
            var columns = new List<ColumnInfo>();

            string query = @"
        SELECT 
            COLUMN_NAME,
            DATA_TYPE,
            IS_NULLABLE,
            CHARACTER_MAXIMUM_LENGTH,
            ORDINAL_POSITION
        FROM INFORMATION_SCHEMA.COLUMNS 
        WHERE TABLE_SCHEMA = @SchemaName 
        AND TABLE_NAME = @TableName
        ORDER BY ORDINAL_POSITION";

            await using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@SchemaName", schemaName);
            command.Parameters.AddWithValue("@TableName", tableName);

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var column = new ColumnInfo
                {
                    ColumnName = reader.GetString(0),
                    DataType = reader.GetString(1),
                    IsNullable = reader.GetString(2) == "YES",
                    // FIXED: Handle different numeric types properly
                    MaxLength = reader.IsDBNull(3) ? (int?)null : Convert.ToInt32(reader[3]),
                    Position = reader.GetInt32(4)
                };

                columns.Add(column);
            }

            return columns;
        }

        private string? DetectPII(string columnName, string dataType)
        {
            // Check column name against all PII patterns
            foreach (var pattern in _piiPatterns)
            {
                var piiType = pattern.Key;
                var keywords = pattern.Value;

                // Check for exact match or contains
                foreach (var keyword in keywords)
                {
                    if (columnName == keyword ||
                        columnName.Contains(keyword) ||
                        columnName.StartsWith(keyword) ||
                        columnName.EndsWith(keyword))
                    {
                        // For certain data types, we need to be more specific
                        if (piiType == "email" && dataType.Contains("char") && columnName.Contains("mail"))
                            return "Email";

                        if (piiType == "phone" && dataType.Contains("char") &&
                            (columnName.Contains("phone") || columnName.Contains("mobile") || columnName.Contains("tel")))
                            return "Phone";

                        if (piiType == "ssn" && dataType.Contains("char"))
                            return "SSN";

                        if (piiType == "creditcard" && dataType.Contains("char") &&
                            (columnName.Contains("card") || columnName.Contains("cc") || columnName.Contains("pan")))
                            return "CreditCard";

                        if (piiType == "name" && dataType.Contains("char"))
                            return "Name";

                        if (piiType == "address" && dataType.Contains("char"))
                            return "Address";

                        if (piiType == "dob" && (dataType.Contains("date") || dataType.Contains("time")))
                            return "DateOfBirth";

                        if (piiType == "salary" && (dataType.Contains("money") || dataType.Contains("decimal") ||
                                                   dataType.Contains("numeric") || dataType.Contains("int")))
                            return "Numeric";
                    }
                }
            }

            // Check for patterns in data
            if (dataType.Contains("char") && columnName.Contains("id") &&
                (columnName.Contains("social") || columnName.Contains("security") || columnName.Contains("tax")))
                return "SSN";

            if (dataType.Contains("char") && (columnName.EndsWith("mail") || columnName.Contains("@") ||
                                             columnName.Contains("email")))
                return "Email";

            return null;
        }

        private MaskingRule CreateMaskingRule(string databaseName, string schemaName, string tableName,
                                            ColumnInfo column, string piiType)
        {
            var rule = new MaskingRule
            {
                RuleId = Guid.NewGuid(),
                RuleName = $"Auto_Mask_{schemaName}_{tableName}_{column.ColumnName}",
                DatabaseName = databaseName,
                SchemaName = schemaName,
                TableName = tableName,
                ColumnName = column.ColumnName,
                DataType = column.DataType,
                BatchSize = 1000,
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };

            // Set masking type based on PII type
            rule.MaskingType = piiType switch
            {
                "Email" => "Email",
                "Phone" => "Phone",
                "SSN" => "SSN",
                "CreditCard" => "CreditCard",
                "Name" => "Partial",
                "Address" => "Partial",
                "DateOfBirth" => "Date",
                "Numeric" => "Numeric",
                _ => "Partial"
            };

            // Set masking parameters
            switch (piiType)
            {
                case "Name":
                    rule.UnmaskedPrefix = 2;
                    rule.UnmaskedSuffix = 1;
                    rule.MaskCharacter = '*';
                    break;

                case "Email":
                    // Email masking handled by function
                    break;

                case "Phone":
                    // Phone masking handled by function
                    break;

                case "SSN":
                    // SSN masking handled by function
                    break;

                case "CreditCard":
                    rule.UnmaskedPrefix = 4;
                    rule.UnmaskedSuffix = 4;
                    rule.MaskCharacter = '*';
                    break;

                case "Address":
                    rule.UnmaskedPrefix = 5;
                    rule.UnmaskedSuffix = 0;
                    rule.MaskCharacter = '*';
                    break;

                case "Numeric":
                    rule.CustomPattern = @"\d";
                    rule.ReplacementPattern = "#";
                    break;
            }

            return rule;
        }

        // Helper classes
        public class TableInfo
        {
            public string SchemaName { get; set; } = string.Empty;
            public string TableName { get; set; } = string.Empty;
            public string TableType { get; set; } = string.Empty;
            public int ColumnCount { get; set; }
        }

        public class ColumnInfo
        {
            public string ColumnName { get; set; } = string.Empty;
            public string DataType { get; set; } = string.Empty;
            public bool IsNullable { get; set; }
            public int? MaxLength { get; set; }
            public int? NumericPrecision { get; set; }
            public int? NumericScale { get; set; }
            public int Position { get; set; }
        }
    }
}