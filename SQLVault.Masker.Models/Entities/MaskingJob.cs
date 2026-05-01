using System.ComponentModel.DataAnnotations;

namespace SQLVault.Masker.Models.Entities
{
    public class MaskingJob
    {
        [Key]
        public Guid JobId { get; set; } = Guid.NewGuid();
        
        [Required]
        public Guid RuleId { get; set; }
        
        // Target database
        [Required]
        [StringLength(128)]
        public string DatabaseName { get; set; } = string.Empty;
        [Required]
        [StringLength(128)]
        public string ServerName { get; set; } = string.Empty;
        
        // Execution details
        [Required]
        public DateTime StartTime { get; set; } = DateTime.UtcNow;
        public DateTime? EndTime { get; set; }
        
        [Required]
        [StringLength(20)]
        public string Status { get; set; } = "Started"; // Started, InProgress, Completed, Failed
        
        public int? RowsProcessed { get; set; } = 0;
        public int? RowsMasked { get; set; } = 0;
        public decimal? ProcessingTimeSeconds { get; set; }
        
        [StringLength(4000)]
        public string? ErrorMessage { get; set; }
        public string? LogDetails { get; set; }
    }
}