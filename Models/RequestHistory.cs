using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UserRequest.Models
{
    public class RequestHistory
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int RequestId { get; set; }

        [ForeignKey("RequestId")]
        public virtual Request? Request { get; set; }

        [Required]
        public int ActionBy { get; set; }

        [ForeignKey("ActionBy")]
        public virtual User? User { get; set; }

        [Required]
        public ActionType Action { get; set; }

        public string Remarks { get; set; } = string.Empty;

        public SystemRole ActionLevel { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    public enum ActionType
    {
        Submitted,
        Approved,
        Rejected,
        Forwarded,
        Completed,
        Edited
    }
}
