using System.ComponentModel.DataAnnotations;

namespace UserRequest.Models.ViewModels
{
    public class BranchMappingViewModel
    {
        [Required]
        [StringLength(50)]
        public string BranchCode { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string BranchName { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string DistrictCode { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string DistrictName { get; set; } = string.Empty;
    }
}
