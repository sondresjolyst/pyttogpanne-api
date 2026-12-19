using Microsoft.EntityFrameworkCore;
using pyttogpanne_api.Constants;
using pyttogpanne_api.Helpers;
using pyttogpanne_api.Infrastructure;
using pyttogpanne_api.Models;
using pyttogpanne_api.Models.About;

namespace pyttogpanne_api.Features.About
{
    /// <summary>The editable About screen: public read, admin replaces the whole list.</summary>
    public static class AboutEndpoints
    {
        public static async Task<IResult> Get(ApplicationDbContext db, CancellationToken ct)
        {
            var sections = await db.AboutSections.AsNoTracking()
                .Include(s => s.Links)
                .OrderBy(s => s.SortOrder)
                .ToListAsync(ct);

            return TypedResults.Ok(ToDto(sections));
        }

        public static async Task<IResult> Put(AboutInput dto, ApplicationDbContext db, CancellationToken ct)
        {
            db.AboutLinks.RemoveRange(await db.AboutLinks.ToListAsync(ct));
            db.AboutSections.RemoveRange(await db.AboutSections.ToListAsync(ct));

            var sections = dto.Sections.Select((s, i) => new AboutSection
            {
                SortOrder = i,
                Title = Text.Trimmed(s.Title),
                BodyMarkdown = Text.Trimmed(s.BodyMarkdown),
                Links = s.Links.Select((l, j) =>
                {
                    if (!HttpsUrl.TryNormalize(l.Url, out var url))
                        throw new InvalidOperationException("Link url was not validated.");
                    return new AboutLink { SortOrder = j, Label = l.Label.Trim(), Url = url };
                }).ToList()
            }).ToList();

            db.AboutSections.AddRange(sections);
            await db.SaveChangesAsync(ct);

            return TypedResults.Ok(ToDto(sections));
        }

        private static AboutDto ToDto(IEnumerable<AboutSection> sections) => new()
        {
            Sections = sections.OrderBy(s => s.SortOrder).Select(s => new AboutSectionDto
            {
                Id = s.Id,
                Title = s.Title,
                BodyMarkdown = s.BodyMarkdown,
                Links = s.Links.OrderBy(l => l.SortOrder).Select(l => new AboutLinkDto
                {
                    Id = l.Id,
                    Label = l.Label,
                    Url = l.Url
                }).ToList()
            }).ToList()
        };

        public class Endpoints : IEndpoint
        {
            public void Map(IEndpointRouteBuilder app)
            {
                var group = app.MapGroup("/api/about");
                group.MapGet("", Get).AllowAnonymous();
                group.MapPut("", Put).RequireAuthorization(Policies.Admin).WithValidation<AboutInput>();
            }
        }
    }
}
