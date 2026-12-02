using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UserRequest.Models
{
    public class Request
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(50)]
        public string RequestNumber { get; set; } = string.Empty;

        [Required]
        public int RequesterId { get; set; }

        [ForeignKey("RequesterId")]
        public virtual User? Requester { get; set; }

        [Required]
        [StringLength(50)]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string FathersName { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string GFatherName { get; set; } = string.Empty;

        [StringLength(50)]
        public string BranchCode { get; set; } = string.Empty;


        [StringLength(100)]
        public string BranchName { get; set; } = string.Empty;

        [StringLength(50)]
        public string? DistrictCode { get; set; } 

        [StringLength(50)]
        public string EmployeeId { get; set; } = string.Empty;

        [StringLength(20)]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required]
        public string RequestTypes { get; set; } = string.Empty;

        [Required]
        public AccessType AccessType { get; set; }

        [DataType(DataType.Date)]
        public DateTime? StartDate { get; set; }

        [DataType(DataType.Date)]
        public DateTime? EndDate { get; set; }

        [Required]
        public SystemType SystemType { get; set; } = SystemType.MobileBanking;

        // KEEP THIS ONE - DELETE THE OLD ONE
        [Required]
        public string RequestedRole { get; set; } = string.Empty;

        public RequestStatus Status { get; set; } = RequestStatus.Pending;

        public SystemRole CurrentLevel { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }
    }

    public enum RequestType
    {
        NewUser,
        RoleChange,
        LockUser,
        DeactivateUser,
        ReactivateUser,
        BranchChange,
        MobileNumberChange,
        PasswordReset
    }

    public enum AccessType
    {
        Permanent,
        Temporary
    }

    public enum RequestStatus
    {
        Pending,
        Approved,
        Rejected,
        Completed
    }
}