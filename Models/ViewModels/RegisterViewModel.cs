using System.ComponentModel.DataAnnotations;

namespace UserRequest.Models.ViewModels
{
    public class RegisterViewModel
    {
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
        [StringLength(100, MinimumLength = 6)]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        [Compare("Password")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [StringLength(50)]
        public string EmployeeId { get; set; } = string.Empty;

        [StringLength(50)]
        public string BranchCode { get; set; } = string.Empty;

        [StringLength(100)]
        public string BranchName { get; set; } = string.Empty;
        [StringLength(50)]
        public string DistrictCode { get; set; } = string.Empty;

        [StringLength(100)]
        public string DistrictName { get; set; } = string.Empty;
        // =========================================================

        [StringLength(20)]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required]
        public SystemRole SystemRole { get; set; }

        public string? HOITTeam { get; set; }
    }
}
