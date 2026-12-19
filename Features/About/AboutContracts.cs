using FluentValidation;
using System.Text.RegularExpressions;
using pyttogpanne_api.Helpers;

namespace pyttogpanne_api.Features.About
{
    public class AboutLinkInput
    {
        public string Label { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
    }

    public class AboutSectionInput
    {
        public string? Title { get; set; }
        public string? BodyMarkdown { get; set; }
        public List<AboutLinkInput> Links { get; set; } = [];
    }

    public class AboutInput
    {
        public string? Intro { get; set; }
        public List<AboutSectionInput> Sections { get; set; } = [];
    }

    public class AboutValidator : AbstractValidator<AboutInput>
    {
        public const int MaxSections = 20;
        public const int MaxLinks = 10;

        public AboutValidator()
        {
            RuleFor(x => x.Intro)
                .Must(i => Text.Trimmed(i) == null || Text.Trimmed(i)!.Length <= 200)
                .WithMessage("Introteksten kan ha maks 200 tegn");

            RuleFor(x => x.Sections)
                .Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Seksjoner mangler")
                .Must(s => s.Count <= MaxSections).WithMessage("Maks 20 seksjoner");

            RuleForEach(x => x.Sections).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Seksjonen mangler")
                .ChildRules(s =>
            {
                s.RuleFor(x => x.Title)
                    .Must(t => Text.Trimmed(t) == null || Text.Trimmed(t)!.Length <= 100)
                    .WithMessage("Tittelen kan ha maks 100 tegn");
                s.RuleFor(x => x.BodyMarkdown).Cascade(CascadeMode.Stop)
                    .MaximumLength(4000).WithMessage("Teksten kan ha maks 4000 tegn")
                    .Custom((body, ctx) =>
                    {
                        try
                        {
                            if (!HttpsUrl.MarkdownLinkTargets(body).All(t => HttpsUrl.TryNormalize(t, out _)))
                                ctx.AddFailure("Teksten kan bare ha lenker som starter med https://");
                        }
                        catch (RegexMatchTimeoutException)
                        {
                            ctx.AddFailure("Teksten kunne ikke sjekkes");
                        }
                    });
                s.RuleFor(x => x.Links)
                    .Cascade(CascadeMode.Stop)
                    .NotNull().WithMessage("Knapper mangler")
                    .Must(l => l.Count <= MaxLinks).WithMessage("Maks 10 knapper per seksjon");
                s.RuleFor(x => x)
                    .Must(x => Text.Trimmed(x.Title) != null || Text.Trimmed(x.BodyMarkdown) != null || (x.Links?.Count ?? 0) > 0)
                    .WithMessage("Seksjonen trenger en tittel, tekst eller minst én knapp");
                s.RuleForEach(x => x.Links).Cascade(CascadeMode.Stop)
                    .NotNull().WithMessage("Knappen mangler")
                    .ChildRules(l =>
                {
                    l.RuleFor(x => x.Label).Cascade(CascadeMode.Stop)
                        .NotEmpty().WithMessage("Knappeteksten må fylles ut")
                        .Must(v => v.Trim().Length <= 60).WithMessage("Knappeteksten kan ha maks 60 tegn");
                    l.RuleFor(x => x.Url)
                        .Cascade(CascadeMode.Stop)
                        .NotEmpty().WithMessage("Lenken må fylles ut")
                        .Must(u => HttpsUrl.TryNormalize(u, out _)).WithMessage("Lenken må starte med https://")
                        .Must(u => HttpsUrl.TryNormalize(u, out var n) && n.Length <= 500).WithMessage("Lenken er for lang");
                });
            });
        }
    }

    public class AboutLinkDto
    {
        public int Id { get; set; }
        public string Label { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
    }

    public class AboutSectionDto
    {
        public int Id { get; set; }
        public string? Title { get; set; }
        public string? BodyMarkdown { get; set; }
        public List<AboutLinkDto> Links { get; set; } = [];
    }

    public class AboutDto
    {
        public string? Intro { get; set; }
        public List<AboutSectionDto> Sections { get; set; } = [];
    }
}
