using System.ComponentModel.DataAnnotations;

namespace pyttogpanne_api.Models.About
{
    /// <summary>One block on the About screen. Order is SortOrder.</summary>
    public class AboutSection
    {
        public int Id { get; set; }
        public int SortOrder { get; set; }

        [MaxLength(100)]
        public string? Title { get; set; }

        [MaxLength(4000)]
        public string? BodyMarkdown { get; set; }

        public List<AboutLink> Links { get; set; } = [];
    }
}
