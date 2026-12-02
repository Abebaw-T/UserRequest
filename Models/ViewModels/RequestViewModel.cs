using System.ComponentModel.DataAnnotations;
using System.Collections.Generic;

namespace UserRequest.Models.ViewModels
{
    public class RequestViewModel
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

        [StringLength(50)]
        public string BranchCode { get; set; } = string.Empty;

        [StringLength(100)]
        public string BranchName { get; set; } = string.Empty;

        [StringLength(50)]
        public string EmployeeId { get; set; } = string.Empty;

        [StringLength(20)]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required]
        public List<RequestType> SelectedRequestTypes { get; set; } = new List<RequestType>();

        [Required]
        public AccessType AccessType { get; set; }

        [DataType(DataType.Date)]
        public DateTime? StartDate { get; set; }

        [DataType(DataType.Date)]
        public DateTime? EndDate { get; set; }

        // NEW: System Type
        [Required]
        public SystemType SystemType { get; set; }

        // NEW: Requested Role as string
        [Required]
        public string RequestedRole { get; set; } = string.Empty;

        public DateTime RequestDate { get; set; } = DateTime.Now;

        // For dropdowns
        public List<RequestType> RequestTypes { get; set; } = new List<RequestType>();
        public List<AccessType> AccessTypes { get; set; } = new List<AccessType>();
        public List<SystemType> SystemTypes { get; set; } = new List<SystemType>();
    }
}