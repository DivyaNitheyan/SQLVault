using System.ComponentModel.DataAnnotations;

namespace SQLVault.Masker.Models.Entities
{
    public class MaskingRule
    {
        [Key]
        public Guid RuleId { get; set; } = Guid.NewGuid();
        
        [Required]
        [StringLength(100)]
        public string RuleName { get; set; } = string.Empty;
        
        // Target configuration
        [Required]
        [StringLength(128)]
        public string DatabaseName { get; set; } = string.Empty;
        
        [Required]
        [StringLength(128)]
        public string SchemaName { get; set; } = "dbo";
        
        [Required]
        [StringLength(128)]
        public string TableName { get; set; } = string.Empty;
        
        [Required]
        [StringLength(128)]
        public string ColumnName { get; set; } = string.Empty;
        
        [Required]
        [StringLength(50)]
        public string DataType { get; set; } = string.Empty;
        
        // Masking configuration
        [Required]
        [StringLength(50)]
        public string MaskingType { get; set; } = "Partial"; // Full, Partial, Email, Phone, SSN, Custom
        
        // For Partial masking
        public int? UnmaskedPrefix { get; set; } = 2;
        public int? UnmaskedSuffix { get; set; } = 2;
        public char MaskCharacter { get; set; } = 'X';
        
        // For custom patterns
        [StringLength(100)]
        public string? CustomPattern { get; set; }
        [StringLength(100)]
        public string? ReplacementPattern { get; set; }
        
        // Execution settings
        public int BatchSize { get; set; } = 1000;
        public bool PreserveNulls { get; set; } = true;
        public bool PreserveEmptyStrings { get; set; } = true;
        
        // Status
        public bool IsActive { get; set; } = true;
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
        public DateTime? LastExecutedDate { get; set; }
        public int? RowsMasked { get; set; } = 0;
    }
}