using System;
using System.ComponentModel.DataAnnotations;

namespace RaceDay.MVC.Models
{
    public class ResultViewModel
    {
        public int ResultID { get; set; }

        [Range(1, int.MaxValue)]
        public int EventID { get; set; }

        [Range(1, int.MaxValue)]
        public int EnrolmentID { get; set; }

        public string? EventTitle { get; set; }

        public string? ParticipantName { get; set; }

        public string? CategoryName { get; set; }

        [Display(Name = "Race Distance (km)")]
        public decimal? DistanceKm { get; set; }

        [Display(Name = "Category Position")]
        [Range(1, int.MaxValue,
            ErrorMessage = "Category position must be at least 1.")]
        public int? PositionCategory { get; set; }

        [Display(Name = "Overall Position")]
        [Range(1, int.MaxValue,
            ErrorMessage = "Overall position must be at least 1.")]
        public int? OverallPosition { get; set; }

        [Display(Name = "Calculated Pace (min/km)")]
        public decimal? PaceMinKm { get; set; }

        [Display(Name = "Start Time")]
        [DataType(DataType.Time)]
        public TimeOnly? StartTime { get; set; }

        [Display(Name = "Finish Time")]
        [DataType(DataType.Time)]
        [Required(ErrorMessage = "Finish time is required.")]
        public TimeOnly? FinishTime { get; set; }
    }
}