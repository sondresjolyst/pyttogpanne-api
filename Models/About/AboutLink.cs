using System.ComponentModel.DataAnnotations;

namespace pyttogpanne_api.Models.About
{
    /// <summary>A button under a section. The URL is always https.</summary>
    public class AboutLink
    {
        public int Id { get; set; }

        public int AboutSectionId { get; set; }
        public AboutSection? AboutSection { get; set; }

        public int SortOrder { get; set; }

        [MaxLength(60)]
        public string Label { get; set; } = string.Empty;

        [MaxLength(500)]
        public string Url { get; set; } = string.Empty;
    }
}
