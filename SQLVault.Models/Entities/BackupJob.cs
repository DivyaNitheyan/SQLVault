using System.ComponentModel.DataAnnotations;

namespace SQLVault.Models.Entities
{
    public class BackupJob
    {
        [Key]
        public Guid JobId { get; set; } = Guid.NewGuid();

        // Foreign keys
        [Required]
        public Guid InstanceId { get; set; }

        public Guid? PolicyId { get; set; }

        [Required]
        [StringLength(128)]
        public string DatabaseName { get; set; } = string.Empty;

        // Job execution details
        [Required]
        public DateTime StartTime { get; set; } = DateTime.UtcNow;

        public DateTime? EndTime { get; set; }

        [Required]
        [StringLength(20)]
        public string BackupType { get; set; } = "Full"; // Full, Differential, TransactionLog

        [Required]
        [StringLength(20)]
        public string Status { get; set; } = "Started"; // Started, Success, Failed, InProgress

        public decimal? BackupSizeMB { get; set; }

        public string? ErrorMessage { get; set; }

        [StringLength(1000)]
        public string? BackupFilePath { get; set; }

        [StringLength(64)]
        public string? IntegrityHash { get; set; }

        // Navigation properties
        public virtual SqlInstance SqlInstance { get; set; } = null!;
        public virtual BackupPolicy? Policy { get; set; }
    }
}