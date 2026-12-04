
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace RaceDay.MVC.Models
{
    public class EditEventViewModel : CreateEventViewModel
    {
        public int EventID { get; set; }

        public string? ImageBlobName { get; set; }
    }


}
