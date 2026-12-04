
using System.ComponentModel.DataAnnotations;

namespace RaceDay.MVC.Models
{
    public class EventCategoryViewModel
    {
        public int EventCategoryID { get; set; }

        [Required]
        public int EventID { get; set; }

        [Required(ErrorMessage = "Category name is required.")]
        [StringLength(100, MinimumLength = 1)]
        [Display(Name = "Category Name")]
        public string CategoryName { get; set; } = string.Empty;

        [StringLength(200)]
        [Display(Name = "Description")]
        public string? Description { get; set; }

        [Range(0, 120, ErrorMessage = "Enter a valid minimum age.")]
        [Display(Name = "Minimum Age")]
        public int? MinAge { get; set; }

        [Range(0, 120, ErrorMessage = "Enter a valid maximum age.")]
        [Display(Name = "Maximum Age")]
        public int? MaxAge { get; set; }

        [Range(0.01, 1000, ErrorMessage = "Distance must be greater than zero.")]
        [Display(Name = "Distance (km)")]
        public decimal? DistanceKm { get; set; }
    }
}

