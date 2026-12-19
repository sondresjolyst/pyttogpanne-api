using System.ComponentModel.DataAnnotations;

namespace pyttogpanne_api.Models.About
{
    /// <summary>The single row (Id 1) that holds the intro line under the logo.</summary>
    public class AboutPage
    {
        public int Id { get; set; }

        [MaxLength(200)]
        public string? Intro { get; set; }
    }
}
