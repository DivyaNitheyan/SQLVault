using System.ComponentModel.DataAnnotations;

namespace SQLVault.Masker.Models.Entities
{
    public class CustomRule
    {
        [Key]
        public Guid RuleId { get; set; } = Guid.NewGuid();
        
        [Required]
        public string DatabaseName { get; set; } = string.Empty;
        
        [Required]
        public string SchemaName { get; set; } = "dbo";
        
        [Required]
        public string TableName { get; set; } = string.Empty;
        
        [Required]
        public string ColumnName { get; set; } = string.Empty;
        
        [Required]
        public string MaskingType { get; set; } = "Partial";
        
        // For Partial masking
        public int? UnmaskedPrefix { get; set; } = 2;
        public int? UnmaskedSuffix { get; set; } = 1;
        public char MaskCharacter { get; set; } = '*';
        
        // For custom patterns
        public string? CustomPattern { get; set; }
        public string? ReplacementPattern { get; set; }
        
        // Status
        public bool IsActive { get; set; } = true;
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    }
}