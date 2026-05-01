using Microsoft.Data.SqlClient;
using SQLVault.Masker.Models.Entities;
using System.Text.RegularExpressions;

namespace SQLVault.Masker.Services
{
    public class SimpleDataMaskingService
    {
        private readonly string _connectionString;
        
        public SimpleDataMaskingService(string connectionString)
        {
            _connectionString = connectionString;
        }
        
        public async Task<MaskingJob> MaskDataAsync(MaskingRule rule)
        {
            var job = new MaskingJob
            {
                RuleId = rule.RuleId,
                DatabaseName = rule.DatabaseName,
                ServerName = ExtractServerName(_connectionString),
                Status = "Started",
                StartTime = DateTime.UtcNow
            };
            
            try
            {
                Console.WriteLine($"   Executing {rule.MaskingType} masking on {rule.TableName}.{rule.ColumnName}");
                
                using var connection = new SqlConnection(_connectionString);
                await connection.OpenAsync();
                
                // Get primary key column
                string primaryKey = await GetPrimaryKeyColumn(connection, rule.SchemaName, rule.TableName);
                
                string updateQuery = GetUpdateQuery(rule, null);
                
                await using var command = new SqlCommand(updateQuery, connection);
                int rowsAffected = await command.ExecuteNonQueryAsync();
                
                job.RowsMasked = rowsAffected;
                job.Status = "Completed";
                job.EndTime = DateTime.UtcNow;
                job.ProcessingTimeSeconds = (decimal)(job.EndTime.Value - job.StartTime).TotalSeconds;
                
                return job;
            }
            catch (Exception ex)
            {
                job.Status = "Failed";
                job.EndTime = DateTime.UtcNow;
                job.ErrorMessage = ex.Message;
                
                Console.WriteLine($"   ❌ Error: {ex.Message}");
                return job;
            }
        }
        
        private string GetUpdateQuery(MaskingRule rule, string? whereClause)
        {
            string maskExpression = GetMaskExpression(rule);
            
            // Replace {0} placeholder with actual column name
            maskExpression = maskExpression.Replace("{0}", rule.ColumnName);
            
            string query = $@"
                UPDATE [{rule.SchemaName}].[{rule.TableName}]
                SET [{rule.ColumnName}] = {maskExpression}
                WHERE [{rule.ColumnName}] IS NOT NULL
                AND LTRIM(RTRIM([{rule.ColumnName}])) != ''";
            
            if (!string.IsNullOrEmpty(whereClause))
            {
                query += $" AND {whereClause}";
            }
            
            return query;
        }
        
        private string GetMaskExpression(MaskingRule rule)
        {
            return rule.MaskingType.ToLower() switch
            {
                "email" => GetEmailMaskExpression(),
                "phone" => GetPhoneMaskExpression(rule.ColumnName),  // Fixed phone masking
                "ssn" => GetSSNMaskExpression(rule.ColumnName),
                "creditcard" => GetCreditCardMaskExpression(rule.ColumnName),
                _ => GetPartialMaskExpression(rule.ColumnName) // Default for Name, Address, etc.
            };
        }
        
        private string GetEmailMaskExpression()
        {
            // Working email masking
            return @"
                CASE 
                    WHEN [{0}] LIKE '%@%'
                    THEN 
                        LEFT([{0}], 2) + 
                        REPLICATE('*', 
                            CASE 
                                WHEN CHARINDEX('@', [{0}]) > 3 THEN CHARINDEX('@', [{0}]) - 3
                                ELSE 1 
                            END
                        ) + 
                        SUBSTRING([{0}], CHARINDEX('@', [{0}]), LEN([{0}]))
                    ELSE 
                        LEFT([{0}], 2) + REPLICATE('*', LEN([{0}]) - 2)
                END";
        }
        
        private string GetPhoneMaskExpression(string columnName)
        {
            // FIXED: First 2 characters, asterisks, last 1 character
            return $@"
                CASE 
                    WHEN [{columnName}] IS NULL OR LTRIM(RTRIM([{columnName}])) = '' 
                    THEN [{columnName}]
                    WHEN LEN([{columnName}]) <= 3 
                    THEN REPLICATE('*', LEN([{columnName}]))
                    ELSE 
                        -- Keep first 2 characters and last 1 character
                        LEFT([{columnName}], 2) + 
                        REPLICATE('*', LEN([{columnName}]) - 3) + 
                        RIGHT([{columnName}], 1)
                END";
        }
        
        private string GetSSNMaskExpression(string columnName)
        {
            return $@"
                CASE 
                    WHEN [{columnName}] LIKE '%[0-9]%'
                    THEN '***-**-' + RIGHT(REPLACE(REPLACE([{columnName}], '-', ''), ' ', ''), 4)
                    ELSE '***-**-****'
                END";
        }
        
        private string GetCreditCardMaskExpression(string columnName)
        {
            return $@"
                CASE 
                    WHEN [{columnName}] LIKE '%[0-9]%'
                    THEN 
                        CASE 
                            WHEN LEN(REPLACE(REPLACE([{columnName}], '-', ''), ' ', '')) >= 16
                            THEN LEFT([{columnName}], 4) + REPLICATE('*', 8) + RIGHT([{columnName}], 4)
                            ELSE LEFT([{columnName}], 4) + REPLICATE('*', LEN([{columnName}]) - 8) + RIGHT([{columnName}], 4)
                        END
                    ELSE REPLICATE('*', LEN([{columnName}]))
                END";
        }
        
        private string GetPartialMaskExpression(string columnName)
        {
            // For names, addresses: First 2, asterisks, last 1
            return $@"
                CASE 
                    WHEN LEN([{columnName}]) <= 4
                    THEN REPLICATE('*', LEN([{columnName}]))
                    ELSE LEFT([{columnName}], 2) + REPLICATE('*', LEN([{columnName}]) - 3) + RIGHT([{columnName}], 1)
                END";
        }
        
        private async Task<string?> GetPrimaryKeyColumn(SqlConnection connection, string schema, string table)
        {
            string query = @"
                SELECT COLUMN_NAME
                FROM INFORMATION_SCHEMA.KEY_COLUMN_USAGE
                WHERE OBJECTPROPERTY(OBJECT_ID(CONSTRAINT_SCHEMA + '.' + CONSTRAINT_NAME), 'IsPrimaryKey') = 1
                AND TABLE_SCHEMA = @Schema
                AND TABLE_NAME = @Table";
            
            await using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@Schema", schema);
            command.Parameters.AddWithValue("@Table", table);
            
            var result = await command.ExecuteScalarAsync();
            return result?.ToString();
        }
        
        private string ExtractServerName(string connectionString)
        {
            var builder = new SqlConnectionStringBuilder(connectionString);
            return builder.DataSource;
        }
    }
}