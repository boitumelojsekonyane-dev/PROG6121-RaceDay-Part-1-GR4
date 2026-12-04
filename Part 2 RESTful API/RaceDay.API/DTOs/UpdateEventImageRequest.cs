
using System.ComponentModel.DataAnnotations;

namespace RaceDay.API.DTOs
{
    public class UpdateEventImageRequest
    {
        [Required]
        [StringLength(255)]
        public string ImageBlobName { get; set; } = string.Empty;
    }
}
