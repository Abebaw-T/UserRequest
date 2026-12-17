using System.ComponentModel.DataAnnotations;

namespace UserRequest.Models
{
    public class Branch
    {
        public int Id { get; set; }

        [Required]
        public string BranchCode { get; set; } = string.Empty;

        [Required]
        public string BranchName { get; set; } = string.Empty;

        public string? DistrictCode { get; set; }

        public string? DistrictName { get; set; }
    }
}