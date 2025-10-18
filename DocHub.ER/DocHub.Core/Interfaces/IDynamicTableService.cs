using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces
{
    public interface IDynamicTableService
    {
        Task<string> CreateDynamicTableAsync(Guid letterTypeId, Guid excelUploadId, List<ColumnDefinition> columns, List<Dictionary<string, object>> data);
        Task<bool> InsertOrUpdateDataAsync(string tableName, List<Dictionary<string, object>> data);
        Task<Dictionary<string, string>> GetFieldMappingAsync(Guid letterTypeId);
        Task<bool> DropDynamicTableAsync(string tableName);
        Task<List<Dictionary<string, object>>> GetDataFromDynamicTableAsync(string tableName, int skip = 0, int take = 100);
        Task<TableSchema?> GetTableSchemaAsync(Guid letterTypeId, Guid excelUploadId);
        Task<TableSchema?> GetTableSchemaByLetterTypeAsync(Guid letterTypeId);
        Task<List<ColumnDefinition>> DetectColumnTypesAsync(List<Dictionary<string, object>> sampleData);
        Task<bool> TableExistsAsync(string tableName);
        Task<string> GenerateTableNameAsync(Guid letterTypeId, string prefix = "Data");
        Task<string> GetTableNameForLetterTypeAsync(Guid letterTypeId);
        
        // Employee Data Operations
        Task<bool> UpdateEmployeeDataAsync(string tableName, string employeeId, string field, string value);
        Task<Dictionary<string, object>?> GetEmployeeDataAsync(string tableName, string employeeId);
        Task<bool> DeleteEmployeeDataAsync(string tableName, string employeeId);
    }
}
