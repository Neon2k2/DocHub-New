using DocHub.Core.Entities;
using DocHub.Core.Interfaces;
using DocHub.Core.Interfaces.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Data;
using System.Text.Json;

namespace DocHub.Application.Services
{
    public class DynamicTableService : IDynamicTableService
    {
        private readonly IRepository<TableSchema> _tableSchemaRepository;
        private readonly ILetterTypeDefinitionRepository _letterTypeRepository;
        private readonly ILogger<DynamicTableService> _logger;
        private readonly IConfiguration _configuration;
        private readonly IDbContext _context;

        public DynamicTableService(
            IRepository<TableSchema> tableSchemaRepository,
            ILetterTypeDefinitionRepository letterTypeRepository,
            ILogger<DynamicTableService> logger,
            IConfiguration configuration,
            IDbContext context)
        {
            _tableSchemaRepository = tableSchemaRepository;
            _letterTypeRepository = letterTypeRepository;
            _logger = logger;
            _configuration = configuration;
            _context = context;
        }

        private string GetConnectionString()
        {
            var connectionString = _configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrEmpty(connectionString))
            {
                _logger.LogError(" Connection string is null or empty!");
                throw new InvalidOperationException("Database connection string is not configured.");
            }
            _logger.LogDebug("Using connection string for dynamic table operations");
            return connectionString;
        }

        public async Task<string> CreateDynamicTableAsync(Guid letterTypeId, Guid excelUploadId, List<ColumnDefinition> columns, List<Dictionary<string, object>> data)
        {
            try
            {
                // Check if a table already exists for this letter type
                var existingTableName = await GetTableNameForLetterTypeAsync(letterTypeId);
                string tableName;
                
                if (!string.IsNullOrEmpty(existingTableName))
                {
                    _logger.LogInformation("🔄 [DYNAMIC-TABLE] Using existing table for letter type {LetterTypeId}: {TableName}", letterTypeId, existingTableName);
                    tableName = existingTableName;
                }
                else
                {
                    tableName = await GenerateTableNameAsync(letterTypeId);
                    _logger.LogDebug("Creating new dynamic table: {TableName}", tableName);
                }

                // Check if table exists in database
                var tableExists = await TableExistsAsync(tableName);
                
                if (!tableExists)
                {
                    // Generate CREATE TABLE SQL
                    var createTableSql = GenerateCreateTableSql(tableName, columns);
                    _logger.LogDebug("Generated CREATE TABLE SQL for {TableName}", tableName);

                    // Execute CREATE TABLE
                    await ExecuteRawSqlAsync(createTableSql);
                    _logger.LogInformation("Dynamic table created successfully: {TableName}", tableName);
                }
                else
                {
                    _logger.LogInformation("🔄 [DYNAMIC-TABLE] Table already exists in database: {TableName}", tableName);
                }

                // Insert data
                if (data.Any())
                {
                    _logger.LogDebug("Starting data insertion for {RowCount} rows", data.Count);
                    await InsertOrUpdateDataAsync(tableName, data);
                    _logger.LogInformation("Inserted {RowCount} rows into {TableName}", data.Count, tableName);
                }
                else
                {
                    _logger.LogWarning(" No data to insert into {TableName}", tableName);
                }

                // Save table schema metadata only if we created a new table
                if (!tableExists)
                {
                    var tableSchema = new TableSchema
                    {
                        Id = Guid.NewGuid(),
                        TableName = tableName,
                        LetterTypeDefinitionId = letterTypeId,
                        ExcelUploadId = excelUploadId == Guid.Empty ? null : excelUploadId, // Allow null for tables created without Excel upload
                        ColumnDefinitions = JsonSerializer.Serialize(columns),
                        TotalRows = data.Count,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                        IsActive = true
                    };

                    await _tableSchemaRepository.AddAsync(tableSchema);
                    // Save changes to database
                    await _context.SaveChangesAsync();

                    _logger.LogInformation("💾 [DYNAMIC-TABLE] Table schema saved to metadata");
                }
                else
                {
                    // Update existing table schema with new data count
                    var existingSchema = await _tableSchemaRepository.GetFirstIncludingAsync(
                        ts => ts.TableName == tableName && ts.IsActive
                    );
                    
                    if (existingSchema != null)
                    {
                        existingSchema.TotalRows = data.Count;
                        existingSchema.UpdatedAt = DateTime.UtcNow;
                        await _context.SaveChangesAsync();
                        _logger.LogInformation("🔄 [DYNAMIC-TABLE] Updated existing table schema with new data count: {TotalRows}", data.Count);
                    }
                }
                return tableName;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, " Error creating dynamic table for letter type {LetterTypeId}", letterTypeId);
                throw;
            }
        }

        public async Task<bool> InsertOrUpdateDataAsync(string tableName, List<Dictionary<string, object>> data)
        {
            try
            {
                _logger.LogInformation("🔄 [DYNAMIC-TABLE] Starting insert/update for {RowCount} rows in {TableName}", data.Count, tableName);

                if (!data.Any()) 
                {
                    _logger.LogWarning("⚠️ [DYNAMIC-TABLE] No data to insert/update in {TableName}", tableName);
                    return true;
                }

                var columns = data.First().Keys.ToList();
                _logger.LogInformation("📋 [DYNAMIC-TABLE] Columns: {Columns}", string.Join(", ", columns));
            
            // BUGFIX: Find the employee ID column using fuzzy matching
            var employeeIdColumn = FindEmployeeIdColumn(columns);
            if (string.IsNullOrEmpty(employeeIdColumn))
            {
                _logger.LogWarning("⚠️ [DYNAMIC-TABLE] No employee ID column found. Will insert all rows without deduplication.");
            }
            else
            {
                _logger.LogInformation("🔍 [DYNAMIC-TABLE] Identified employee ID column: {EmployeeIdColumn}", employeeIdColumn);
            }
                
                using var connection = new SqlConnection(GetConnectionString());
                await connection.OpenAsync();

                using var transaction = connection.BeginTransaction();
                var rowIndex = 0;
            var insertedCount = 0;
            var updatedCount = 0;
            
                try
                {
                    foreach (var row in data)
                    {
                        _logger.LogInformation("🔄 [DYNAMIC-TABLE] Processing row {RowIndex}/{TotalRows}", rowIndex + 1, data.Count);
                    _logger.LogInformation("📊 Row data: {RowData}", string.Join(", ", row.Select(kv => $"{kv.Key}={kv.Value}")));
                    
                    if (!string.IsNullOrEmpty(employeeIdColumn) && row.ContainsKey(employeeIdColumn))
                    {
                        var employeeId = row[employeeIdColumn]?.ToString() ?? string.Empty;
                        
                        // Check if employee exists
                        var existsQuery = $"SELECT COUNT(*) FROM [{tableName}] WHERE [{employeeIdColumn}] = @EmployeeId";
                        using var checkCommand = new SqlCommand(existsQuery, connection, transaction);
                        checkCommand.Parameters.AddWithValue("@EmployeeId", employeeId);
                        var countResult = await checkCommand.ExecuteScalarAsync();
                        var count = countResult != null ? Convert.ToInt32(countResult) : 0;
                        
                        if (count > 0)
                        {
                            // UPDATE existing record
                            await UpdateRowAsync(connection, transaction, tableName, columns, row, employeeIdColumn, employeeId);
                            updatedCount++;
                            _logger.LogInformation("✅ [DYNAMIC-TABLE] Updated existing employee: {EmployeeId}", employeeId);
                        }
                        else
                        {
                            // INSERT new record
                            await InsertRowAsync(connection, transaction, tableName, columns, row);
                            insertedCount++;
                            _logger.LogInformation("✅ [DYNAMIC-TABLE] Inserted new employee: {EmployeeId}", employeeId);
                        }
                    }
                    else
                    {
                        // No employee ID found, just insert
                        await InsertRowAsync(connection, transaction, tableName, columns, row);
                        insertedCount++;
                        _logger.LogInformation("✅ [DYNAMIC-TABLE] Inserted row {RowIndex} (no employee ID)", rowIndex + 1);
                    }
                        
                        rowIndex++;
                    }

                    transaction.Commit();
                _logger.LogInformation("✅ [DYNAMIC-TABLE] Successfully processed {RowCount} rows in {TableName} (Inserted: {InsertedCount}, Updated: {UpdatedCount})", 
                    data.Count, tableName, insertedCount, updatedCount);
                    return true;
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    _logger.LogError(ex, "❌ [DYNAMIC-TABLE] Error during transaction, rolling back. Row {RowIndex}, Error: {ErrorMessage}", rowIndex + 1, ex.Message);
                    throw;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ [DYNAMIC-TABLE] Error inserting/updating data in table {TableName}", tableName);
                return false;
            }
        }

        // Removed duplicate InsertDataIntoDynamicTableAsync method - using InsertOrUpdateDataAsync instead

        public async Task<bool> DropDynamicTableAsync(string tableName)
        {
            try
            {
                var dropSql = $"DROP TABLE IF EXISTS [{tableName}]";
                await ExecuteRawSqlAsync(dropSql);
                
                // Mark table schema as inactive
                var tableSchema = await _tableSchemaRepository.GetFirstIncludingAsync(ts => ts.TableName == tableName);
                if (tableSchema != null)
                {
                    tableSchema.IsActive = false;
                    tableSchema.UpdatedAt = DateTime.UtcNow;
                    // Repository methods handle saving automatically
                }

                _logger.LogInformation("🗑️ [DYNAMIC-TABLE] Dropped table: {TableName}", tableName);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, " Error dropping table {TableName}", tableName);
                return false;
            }
        }

        public async Task<List<Dictionary<string, object>>> GetDataFromDynamicTableAsync(string tableName, int skip = 0, int take = 100)
        {
            try
            {
                var selectSql = $"SELECT * FROM [{tableName}] ORDER BY (SELECT NULL) OFFSET {skip} ROWS FETCH NEXT {take} ROWS ONLY";
                
                using var connection = new SqlConnection(GetConnectionString());
                await connection.OpenAsync();

                using var command = new SqlCommand(selectSql, connection);
                using var reader = await command.ExecuteReaderAsync();

                var results = new List<Dictionary<string, object>>();
                while (await reader.ReadAsync())
                {
                    var row = new Dictionary<string, object>();
                    for (int i = 0; i < reader.FieldCount; i++)
                    {
                        var columnName = reader.GetName(i);
                        var value = reader.IsDBNull(i) ? null : reader.GetValue(i);
                        
                        // Generic value handling - no hardcoded column logic
                        
                        row[columnName] = value ?? string.Empty;
                    }
                    results.Add(row);
                }

                _logger.LogInformation(" Retrieved {RowCount} rows from {TableName}", results.Count, tableName);
                return results;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, " Error retrieving data from table {TableName}", tableName);
                return new List<Dictionary<string, object>>();
            }
        }

        public async Task<TableSchema?> GetTableSchemaAsync(Guid letterTypeId, Guid excelUploadId)
        {
            return await _tableSchemaRepository.GetFirstIncludingAsync(ts => 
                ts.LetterTypeDefinitionId == letterTypeId && 
                ts.ExcelUploadId == excelUploadId && 
                ts.IsActive);
        }

        public Task<List<ColumnDefinition>> DetectColumnTypesAsync(List<Dictionary<string, object>> sampleData)
        {
            if (!sampleData.Any()) return Task.FromResult(new List<ColumnDefinition>());

            var columns = new List<ColumnDefinition>();
            var firstRow = sampleData.First();

            foreach (var column in firstRow.Keys)
            {
                var sanitizedColumnName = SanitizeColumnName(column);
                var columnDef = new ColumnDefinition
                {
                    ColumnName = sanitizedColumnName,
                    DataType = DetectDataType(sampleData.Select(row => row.ContainsKey(column) ? row[column] : null).ToList()),
                    MaxLength = DetectMaxLength(sampleData.Select(row => row.ContainsKey(column) ? row[column] : null).ToList()),
                    IsNullable = true, // All columns are nullable to handle missing data
                    DefaultValue = "" // Empty string as default for missing values
                };

                columns.Add(columnDef);
            }

            _logger.LogInformation("🔍 [DYNAMIC-TABLE] Detected {ColumnCount} columns with types", columns.Count);
            return Task.FromResult(columns);
        }

        public async Task<bool> TableExistsAsync(string tableName)
        {
            try
            {
                var checkSql = "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = @tableName";
                
                using var connection = new SqlConnection(GetConnectionString());
                await connection.OpenAsync();

                using var command = new SqlCommand(checkSql, connection);
                command.Parameters.AddWithValue("@tableName", tableName);
                
                var result = await command.ExecuteScalarAsync();
                var count = result != null ? (int)result : 0;
                return count > 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, " Error checking if table exists: {TableName}", tableName);
                return false;
            }
        }

        public async Task<string> GenerateTableNameAsync(Guid letterTypeId, string prefix = "Data")
        {
            // Get the letter type definition to use its display name as the base
            var letterType = await _letterTypeRepository.GetByIdAsync(letterTypeId);
            string baseName;
            
            if (letterType != null && !string.IsNullOrEmpty(letterType.DisplayName))
            {
                // Use the display name from the letter type definition (tab name)
                baseName = System.Text.RegularExpressions.Regex.Replace(letterType.DisplayName, @"[^a-zA-Z0-9_]", "_");
            }
            else
            {
                // Fallback to using the letter type ID
                baseName = $"{prefix}_{letterTypeId.ToString("N")[..8]}";
            }
            
            var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            var tableName = $"{baseName}_{timestamp}";
            
            // Ensure table name is unique
            var counter = 1;
            var originalTableName = tableName;
            while (await TableExistsAsync(tableName))
            {
                tableName = $"{originalTableName}_{counter}";
                counter++;
            }

            return tableName;
        }

        private string GenerateCreateTableSql(string tableName, List<ColumnDefinition> columns)
        {
            var columnDefinitions = columns.Select(col =>
            {
                var dataType = GetSqlDataType(col);
                // Make all columns nullable to handle missing data gracefully
                var nullable = "NULL";
                var defaultValue = !string.IsNullOrEmpty(col.DefaultValue) ? $"DEFAULT '{col.DefaultValue}'" : "";
                
                // Use the column name as-is (preserve original case)
                var columnName = col.ColumnName.Trim();
                return $"[{columnName}] {dataType} {nullable} {defaultValue}".Trim();
            });

            return $"CREATE TABLE [{tableName}] (\n    " +
                   string.Join(",\n    ", columnDefinitions) +
                   "\n)";
        }

        private string GetSqlDataType(ColumnDefinition column)
        {
            // Use the detected data type from the column definition
            return column.DataType.ToLower() switch
            {
                "int" => "INT",
                "decimal" => "DECIMAL(18,2)",
                "datetime" => "DATETIME",
                "bit" => "BIT",
                _ => $"NVARCHAR({Math.Max(column.MaxLength, 255)})"
            };
        }

        private string DetectDataType(List<object?> values)
        {
            var nonNullValues = values.Where(v => v != null).ToList();
            if (!nonNullValues.Any()) return "nvarchar";

            // Check for integers
            if (nonNullValues.All(v => IsInteger(v)))
                return "int";

            // Check for decimals
            if (nonNullValues.All(v => IsDecimal(v)))
                return "decimal";

            // Check for dates
            if (nonNullValues.All(v => IsDateTime(v)))
                return "datetime";

            // Check for booleans
            if (nonNullValues.All(v => IsBoolean(v)))
                return "bit";

            // Default to string
            return "nvarchar";
        }

        private int DetectMaxLength(List<object?> values)
        {
            var nonNullValues = values.Where(v => v != null).ToList();
            if (!nonNullValues.Any()) return 255;

            var maxLength = nonNullValues.Max(v => v?.ToString()?.Length ?? 0);
            return Math.Max(maxLength, 50); // Minimum 50 characters
        }

        private string SanitizeColumnName(string columnName)
        {
            // Remove special characters and replace spaces with underscores
            var sanitized = System.Text.RegularExpressions.Regex.Replace(columnName, @"[^a-zA-Z0-9_]", "_");
            
            // Ensure it starts with a letter or underscore
            if (char.IsDigit(sanitized[0]))
                sanitized = "_" + sanitized;

            return sanitized;
        }

        private bool IsInteger(object? value)
        {
            return value switch
            {
                int => true,
                long => true,
                short => true,
                byte => true,
                string str => int.TryParse(str, out _),
                _ => false
            };
        }

        private bool IsDecimal(object? value)
        {
            return value switch
            {
                decimal => true,
                double => true,
                float => true,
                string str => decimal.TryParse(str, out _),
                _ => false
            };
        }

        private bool IsDateTime(object? value)
        {
            return value switch
            {
                DateTime => true,
                string str => DateTime.TryParse(str, out _),
                _ => false
            };
        }

        private bool IsBoolean(object? value)
        {
            return value switch
            {
                bool => true,
                string str => bool.TryParse(str, out _),
                _ => false
            };
        }

        private async Task ExecuteRawSqlAsync(string sql)
        {
            using var connection = new SqlConnection(GetConnectionString());
            await connection.OpenAsync();
            using var command = new SqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync();
        }

        // Removed hardcoded EMP_ID logic - now using generic dynamic approach

        private async Task InsertRowAsync(SqlConnection connection, SqlTransaction transaction, string tableName, List<string> columns, Dictionary<string, object> row)
        {
            var columnNames = string.Join(", ", columns.Select(c => $"[{c}]"));
            var parameterMappings = columns.Select((c, index) => new { 
                Column = c, 
                Parameter = $"@param{index}" 
            }).ToList();
            var parameterNames = string.Join(", ", parameterMappings.Select(p => p.Parameter));

            var insertSql = $"INSERT INTO [{tableName}] ({columnNames}) VALUES ({parameterNames})";
            
            _logger.LogDebug("🔧 [INSERT] SQL: {InsertSql}", insertSql);
            _logger.LogDebug("🔧 [INSERT] Row keys: {RowKeys}", string.Join(", ", row.Keys));
            _logger.LogDebug("🔧 [INSERT] Columns: {Columns}", string.Join(", ", columns));
            
            using var command = new SqlCommand(insertSql, connection, transaction);
            
            foreach (var mapping in parameterMappings)
            {
                // The row already contains the correct column names from the mapping process
                var value = row.ContainsKey(mapping.Column) 
                    ? row[mapping.Column] 
                    : DBNull.Value;
                
                _logger.LogDebug("🔧 [INSERT] Column: {Column}, Value: {Value}", mapping.Column, value);
                
                command.Parameters.AddWithValue(mapping.Parameter, value ?? DBNull.Value);
            }

            await command.ExecuteNonQueryAsync();
        }

        private async Task UpdateRowAsync(SqlConnection connection, SqlTransaction transaction, string tableName, List<string> columns, Dictionary<string, object> row, string employeeIdColumn, string employeeId)
        {
            // Build UPDATE statement: UPDATE table SET col1 = @val1, col2 = @val2 WHERE empId = @empId
            var columnsToUpdate = columns.Where(c => c != employeeIdColumn).ToList();
            
            var setClause = string.Join(", ", columnsToUpdate.Select((c, index) => $"[{c}] = @param{index}"));
            var updateSql = $"UPDATE [{tableName}] SET {setClause} WHERE [{employeeIdColumn}] = @EmployeeId";
            
            _logger.LogDebug("🔧 [UPDATE] SQL: {UpdateSql}", updateSql);
            _logger.LogDebug("🔧 [UPDATE] Employee ID: {EmployeeId}", employeeId);
            
            using var command = new SqlCommand(updateSql, connection, transaction);
            
            // Add parameters for columns to update
            for (int i = 0; i < columnsToUpdate.Count; i++)
            {
                var column = columnsToUpdate[i];
                var value = row.ContainsKey(column) ? row[column] : DBNull.Value;
                command.Parameters.AddWithValue($"@param{i}", value ?? DBNull.Value);
                _logger.LogDebug("🔧 [UPDATE] Column: {Column}, Value: {Value}", column, value);
            }
            
            // Add WHERE parameter
            command.Parameters.AddWithValue("@EmployeeId", employeeId);
            
            await command.ExecuteNonQueryAsync();
        }

        /// <summary>
        /// Finds the employee ID column using fuzzy matching.
        /// Matches: emp.code, emp_code, empcode, emp.id, emp_id, empid, employeeid, employeecode, etc.
        /// </summary>
        private string? FindEmployeeIdColumn(List<string> columns)
        {
            // Normalize column names for matching
            var normalizedColumns = columns.Select(c => new 
            { 
                Original = c, 
                Normalized = c.ToLowerInvariant().Replace(" ", "").Replace(".", "").Replace("_", "").Replace("-", "")
            }).ToList();

            // Employee ID patterns (in order of preference)
            var patterns = new[]
            {
                "empcode",      // Emp. Code, emp_code, emp.code
                "employeecode", // Employee Code
                "empid",        // Emp ID, emp_id
                "employeeid",   // Employee ID
                "empno",        // Emp No, emp_no
                "employeeno",   // Employee No
                "staffid",      // Staff ID
                "personnelid",  // Personnel ID
                "workerid"      // Worker ID
            };

            // Try to find exact matches first
            foreach (var pattern in patterns)
            {
                var match = normalizedColumns.FirstOrDefault(c => c.Normalized == pattern);
                if (match != null)
                {
                    _logger.LogInformation("🔍 [EMPLOYEE-ID-MATCH] Found exact match: '{Original}' → normalized: '{Normalized}'", 
                        match.Original, match.Normalized);
                    return match.Original;
                }
            }

            // Try partial matches
            foreach (var pattern in patterns)
            {
                var match = normalizedColumns.FirstOrDefault(c => c.Normalized.Contains(pattern) || pattern.Contains(c.Normalized));
                if (match != null)
                {
                    _logger.LogInformation("🔍 [EMPLOYEE-ID-MATCH] Found partial match: '{Original}' → normalized: '{Normalized}' (pattern: {Pattern})", 
                        match.Original, match.Normalized, pattern);
                    return match.Original;
                }
            }

            _logger.LogWarning("⚠️ [EMPLOYEE-ID-MATCH] No employee ID column found in: {Columns}", string.Join(", ", columns));
            return null;
        }

        /// <summary>
        /// Gets the actual column names from a database table.
        /// </summary>
        private async Task<List<string>> GetTableColumnsAsync(SqlConnection connection, string tableName)
        {
            var columns = new List<string>();
            
            // Query to get column names from the table
            var query = @"
                SELECT COLUMN_NAME 
                FROM INFORMATION_SCHEMA.COLUMNS 
                WHERE TABLE_NAME = @TableName 
                ORDER BY ORDINAL_POSITION";
            
            using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@TableName", tableName);
            
            using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                columns.Add(reader.GetString(0));
            }
            
            return columns;
        }

        // Removed UpdateEmployeeRowAsync - using simple insert approach for dynamic tables

        public async Task<string> GetTableNameForLetterTypeAsync(Guid letterTypeId)
        {
            try
            {
                var tableSchema = await _tableSchemaRepository.GetFirstIncludingAsync(
                    t => t.LetterTypeDefinitionId == letterTypeId && t.IsActive,
                    t => t.LetterTypeDefinition
                );

                if (tableSchema == null)
                {
                    _logger.LogWarning("No active table schema found for letter type {LetterTypeId}", letterTypeId);
                    return string.Empty;
                }

                _logger.LogInformation("Found table schema for letter type {LetterTypeId}: {TableName}", 
                    letterTypeId, tableSchema.TableName);
                
                return tableSchema.TableName;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting table name for letter type {LetterTypeId}", letterTypeId);
                return string.Empty;
            }
        }

        public async Task<bool> UpdateEmployeeDataAsync(string tableName, string employeeId, string field, string value)
        {
            try
            {
                using var connection = new SqlConnection(GetConnectionString());
                await connection.OpenAsync();
                
                // Get actual column names from the database dynamically
                var actualColumns = await GetTableColumnsAsync(connection, tableName);
                _logger.LogDebug("🔍 [UPDATE] Found {ColumnCount} columns in table {TableName}: {Columns}", 
                    actualColumns.Count, tableName, string.Join(", ", actualColumns));
                
                // Find the employee ID column dynamically
                var employeeIdColumn = FindEmployeeIdColumn(actualColumns);
                if (string.IsNullOrEmpty(employeeIdColumn))
                {
                    _logger.LogError("❌ [UPDATE] No employee ID column found in table {TableName}", tableName);
                    throw new InvalidOperationException($"No employee ID column found in table {tableName}");
                }
                _logger.LogDebug("✅ [UPDATE] Using employee ID column: {EmployeeIdColumn}", employeeIdColumn);
                
                // Find the actual column name (case-insensitive match)
                var actualFieldName = actualColumns.FirstOrDefault(c => 
                    c.Equals(field, StringComparison.OrdinalIgnoreCase));
                
                if (string.IsNullOrEmpty(actualFieldName))
                {
                    _logger.LogError("❌ [UPDATE] Field '{Field}' does not exist in table {TableName}. Available columns: {Columns}", 
                        field, tableName, string.Join(", ", actualColumns));
                    throw new InvalidOperationException($"Field '{field}' does not exist in the table");
                }
                
                _logger.LogDebug("✅ [UPDATE] Field '{Field}' matched to column '{ActualFieldName}'", field, actualFieldName);
                
                // Build the UPDATE query with actual column names
                var query = $"UPDATE [{tableName}] SET [{actualFieldName}] = @Value WHERE [{employeeIdColumn}] = @EmployeeId";
                _logger.LogDebug("🔧 [UPDATE] Executing query: {Query}", query);
                
                using var command = new SqlCommand(query, connection);
                
                var valueParameter = command.CreateParameter();
                valueParameter.ParameterName = "@Value";
                valueParameter.Value = value ?? string.Empty;
                command.Parameters.Add(valueParameter);
                
                var employeeIdParameter = command.CreateParameter();
                employeeIdParameter.ParameterName = "@EmployeeId";
                employeeIdParameter.Value = employeeId;
                command.Parameters.Add(employeeIdParameter);

                _logger.LogDebug("🔧 [UPDATE] Parameters - Value: {Value}, EmployeeId: {EmployeeId}", value, employeeId);
                
                var rowsAffected = await command.ExecuteNonQueryAsync();
                _logger.LogDebug("✅ [UPDATE] Query executed, rows affected: {RowsAffected}", rowsAffected);
                
                if (rowsAffected == 0)
                {
                    _logger.LogWarning("⚠️ [UPDATE] No rows were updated for EmployeeId: {EmployeeId} in table: {TableName}", employeeId, tableName);
                    return false;
                }

                _logger.LogInformation("✅ [UPDATE] Successfully updated employee {EmployeeId} field {Field} in table {TableName}", employeeId, field, tableName);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ [UPDATE] Error updating employee data for EmployeeId: {EmployeeId} in table: {TableName}", employeeId, tableName);
                throw;
            }
        }

        public async Task<Dictionary<string, object>?> GetEmployeeDataAsync(string tableName, string employeeId)
        {
            try
            {
                using var connection = new SqlConnection(GetConnectionString());
                await connection.OpenAsync();
                
                // Get actual column names from the database dynamically
                var actualColumns = await GetTableColumnsAsync(connection, tableName);
                _logger.LogDebug("🔍 [GET-EMPLOYEE] Found {ColumnCount} columns in table {TableName}", actualColumns.Count, tableName);
                
                // Find the employee ID column dynamically
                var employeeIdColumn = FindEmployeeIdColumn(actualColumns);
                if (string.IsNullOrEmpty(employeeIdColumn))
                {
                    _logger.LogError("❌ [GET-EMPLOYEE] No employee ID column found in table {TableName}", tableName);
                    throw new InvalidOperationException($"No employee ID column found in table {tableName}");
                }
                _logger.LogDebug("✅ [GET-EMPLOYEE] Using employee ID column: {EmployeeIdColumn}", employeeIdColumn);
                
                var query = $"SELECT * FROM [{tableName}] WHERE [{employeeIdColumn}] = @EmployeeId";
                _logger.LogDebug("🔧 [GET-EMPLOYEE] Executing query: {Query}", query);
                
                using var command = new SqlCommand(query, connection);
                
                var parameter = command.CreateParameter();
                parameter.ParameterName = "@EmployeeId";
                parameter.Value = employeeId;
                command.Parameters.Add(parameter);

                using var reader = await command.ExecuteReaderAsync();
                
                if (await reader.ReadAsync())
                {
                    var employeeData = new Dictionary<string, object>();
                    for (int i = 0; i < reader.FieldCount; i++)
                    {
                        var columnName = reader.GetName(i);
                        var value = reader.IsDBNull(i) ? null : reader.GetValue(i);
                        employeeData[columnName] = value ?? string.Empty;
                    }

                    _logger.LogDebug("✅ [GET-EMPLOYEE] Retrieved employee data for EmployeeId: {EmployeeId} from table: {TableName}", employeeId, tableName);
                    return employeeData;
                }

                _logger.LogWarning("⚠️ [GET-EMPLOYEE] No employee found with EmployeeId: {EmployeeId} in table: {TableName}", employeeId, tableName);
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ [GET-EMPLOYEE] Error getting employee data for EmployeeId: {EmployeeId} from table: {TableName}", employeeId, tableName);
                throw;
            }
        }

        public async Task<TableSchema?> GetTableSchemaByLetterTypeAsync(Guid letterTypeId)
        {
            try
            {
                var tableSchema = await _tableSchemaRepository.FirstOrDefaultAsync(ts => ts.LetterTypeDefinitionId == letterTypeId);
                return tableSchema;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting table schema for letter type: {LetterTypeId}", letterTypeId);
                throw;
            }
        }

        public async Task<Dictionary<string, string>> GetFieldMappingAsync(Guid letterTypeId)
        {
            try
            {
                // Get the table schema to find column definitions
                var tableSchema = await GetTableSchemaByLetterTypeAsync(letterTypeId);
                if (tableSchema == null || string.IsNullOrEmpty(tableSchema.ColumnDefinitions))
                {
                    return new Dictionary<string, string>();
                }

                var columns = JsonSerializer.Deserialize<List<ColumnDefinition>>(tableSchema.ColumnDefinitions);
                if (columns == null)
                {
                    return new Dictionary<string, string>();
                }

                // Create mapping from sanitized column names back to original field names
                var mapping = new Dictionary<string, string>();
                foreach (var column in columns)
                {
                    // The column name is sanitized, we need to find the original field name
                    // This is a simplified approach - in a real scenario, you'd store this mapping
                    mapping[column.ColumnName] = column.ColumnName; // For now, assume they're the same
                }

                return mapping;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting field mapping for letter type: {LetterTypeId}", letterTypeId);
                return new Dictionary<string, string>();
            }
        }

        public async Task<bool> DeleteEmployeeDataAsync(string tableName, string employeeId)
        {
            try
            {
                _logger.LogInformation("🗑️ [DELETE-EMPLOYEE] Deleting employee data from table {TableName}, employeeId: {EmployeeId}", 
                    tableName, employeeId);

                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                // Get the actual columns from the table
                var columns = await GetTableColumnsAsync(connection, tableName);
                
                // Find the employee ID column (handles various naming conventions)
                var employeeIdColumn = FindEmployeeIdColumn(columns);
                
                if (string.IsNullOrEmpty(employeeIdColumn))
                {
                    _logger.LogError("❌ [DELETE-EMPLOYEE] Could not find employee ID column in table {TableName}. Available columns: {Columns}", 
                        tableName, string.Join(", ", columns));
                    return false;
                }

                _logger.LogInformation("✅ [DELETE-EMPLOYEE] Using employee ID column: '{EmployeeIdColumn}'", employeeIdColumn);

                // Delete the row
                var deleteQuery = $"DELETE FROM [{tableName}] WHERE [{employeeIdColumn}] = @EmployeeId";
                
                using var deleteCommand = new SqlCommand(deleteQuery, connection);
                deleteCommand.Parameters.AddWithValue("@EmployeeId", employeeId);

                var rowsAffected = await deleteCommand.ExecuteNonQueryAsync();

                if (rowsAffected > 0)
                {
                    _logger.LogInformation("✅ [DELETE-EMPLOYEE] Successfully deleted {RowsAffected} row(s) for employeeId: {EmployeeId}", 
                        rowsAffected, employeeId);
                    return true;
                }
                else
                {
                    _logger.LogWarning("⚠️ [DELETE-EMPLOYEE] No rows deleted for employeeId: {EmployeeId} in table: {TableName}", 
                        employeeId, tableName);
                    return false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ [DELETE-EMPLOYEE] Error deleting employee data from table: {TableName}, employeeId: {EmployeeId}", 
                    tableName, employeeId);
                return false;
            }
        }
    }
}
