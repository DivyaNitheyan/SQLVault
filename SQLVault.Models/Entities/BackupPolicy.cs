using System.ComponentModel.DataAnnotations;

namespace SQLVault.Models.Entities
{
    public class BackupPolicy
    {
        [Key]
        public Guid PolicyId { get; set; } = Guid.NewGuid();

        [Required]
        [StringLength(100)]
        public string PolicyName { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }

        // Schedule settings
        [Required]
        [StringLength(50)]
        public string FullBackupSchedule { get; set; } = "0 2 * * 0"; // Default: Sunday 2 AM

        [StringLength(50)]
        public string? DifferentialBackupSchedule { get; set; }

        [StringLength(50)]
        public string? TransactionLogBackupSchedule { get; set; }

        // Retention settings
        [Required]
        public int FullBackupRetentionDays { get; set; } = 30;

        public int? DifferentialBackupRetentionDays { get; set; } = 7;

        public int? TransactionLogRetentionHours { get; set; } = 24;

        // Encryption settings
        [Required]
        public bool IsEncryptionRequired { get; set; } = true;

        [StringLength(100)]
        public string? EncryptionKeyName { get; set; }

        // Destination settings
        [Required]
        [StringLength(20)]
        public string PrimaryDestinationType { get; set; } = "AzureBlob";

        [Required]
        [StringLength(500)]
        public string PrimaryDestinationPath { get; set; } = string.Empty;

        // Status
        [Required]
        public bool IsActive { get; set; } = true;

        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
        public DateTime? ModifiedDate { get; set; }

        // Navigation property
        public virtual ICollection<SqlInstance> SqlInstances { get; set; } = new List<SqlInstance>();
        public virtual ICollection<BackupJob> BackupJobs { get; set; } = new List<BackupJob>();
    }
}