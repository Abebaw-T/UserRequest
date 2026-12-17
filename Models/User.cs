using System.ComponentModel.DataAnnotations;

namespace UserRequest.Models
{
    public class User
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(50)]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string FathersName { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string GFatherName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string PasswordHash { get; set; } = string.Empty;

        [StringLength(64)]
        public string? PasswordResetTokenHash { get; set; }

        public DateTime? PasswordResetTokenExpiresAt { get; set; }

        [StringLength(50)]
        public string EmployeeId { get; set; } = string.Empty;

        [StringLength(50)]
        public string BranchCode { get; set; } = string.Empty;

        [StringLength(100)]
        public string BranchName { get; set; } = string.Empty;
        [StringLength(50)]
        public string? DistrictCode { get; set; }

        [StringLength(100)]
        public string? DistrictName { get; set; }

        [StringLength(20)]
        public string PhoneNumber { get; set; } = string.Empty;


        [Required]
        public SystemRole SystemRole { get; set; }

        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }
    }


    public enum SystemRole
    {
        BranchUser,
        BranchManager,
        District,
        HOIT_MB,      // ← NEW: HOIT - Mobile Banking Team
        HOIT_CBS,     // ← NEW: HOIT - CBS Team
        HOIT,
        HOIT_SYS,
        Admin
    }


    public enum InternalRole
    {
        Admin,
        Administrator,
        BusinessChecker,
        BusinessMaker,
        CustomerCareChecker,
        CustomerCareMaker,
        DistrictChecker,
        DistrictMaker,
        Maker,
        SAdmin,
        View,
        BranchMaker,
        BranchChecker
    }
}
