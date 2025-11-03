using System.ComponentModel.DataAnnotations;

namespace SQLVault.Models.Entities
{
    public class SqlInstance
    {
        [Key]
        public Guid InstanceId { get; set; } = Guid.NewGuid();

        [Required]
        [StringLength(255)]
        public string InstanceName { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }

        [Required]
        [StringLength(128)]
        public string ServerName { get; set; } = string.Empty;

        public int? Port { get; set; } = 1433;

        [Required]
        public bool UseWindowsAuthentication { get; set; } = true;

        [StringLength(128)]
        public string? Username { get; set; }

        [StringLength(256)]
        public string? EncryptedPassword { get; set; }

        // Foreign key to Policy
        public Guid? PolicyId { get; set; }

        // Status
        [Required]
        public bool IsActive { get; set; } = true;

        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
        public DateTime? LastConnectedDate { get; set; }

        // Navigation properties
        public virtual BackupPolicy? Policy { get; set; }
        public virtual ICollection<BackupJob> BackupJobs { get; set; } = new List<BackupJob>();
    }
}