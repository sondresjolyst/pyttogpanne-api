using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using pyttogpanne_api.Constants;
using pyttogpanne_api.Features.About;
using pyttogpanne_api.Models;
using pyttogpanne_api.Models.About;
using Xunit;

namespace pyttogpanne_api.Tests;

public class AboutSlicesTests : TestBase
{
    private static AboutInput Valid() => new()
    {
        Sections =
        [
            new AboutSectionInput { Title = "Om oss", BodyMarkdown = "Se [her](https://a.no).", Links = [] }
        ]
    };

    private static AboutDto Body(IResult result) => Assert.IsType<Ok<AboutDto>>(result).Value!;

    [Fact]
    public async Task Get_returns_intro_and_null_when_row_is_missing()
    {
        using var db = CreateDbContext();
        var ct = TestContext.Current.CancellationToken;
        Assert.Null(Body(await AboutEndpoints.Get(db, ct)).Intro);

        db.AboutPages.Add(new AboutPage { Id = 1, Intro = "Hei" });
        await db.SaveChangesAsync(ct);
        Assert.Equal("Hei", Body(await AboutEndpoints.Get(db, ct)).Intro);
    }

    [Fact]
    public async Task Put_stores_trimmed_intro_and_updates_it_later()
    {
        using var db = CreateDbContext();
        var ct = TestContext.Current.CancellationToken;

        var first = Body(await AboutEndpoints.Put(new AboutInput { Intro = "  Hei  " }, db, ct));
        Assert.Equal("Hei", first.Intro);
        await AboutEndpoints.Put(new AboutInput { Intro = "Nytt" }, db, ct);

        Assert.Equal("Nytt", Body(await AboutEndpoints.Get(db, ct)).Intro);
        Assert.Equal(1, await db.AboutPages.CountAsync(ct));
    }

    [Theory]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Put_stores_blank_intro_as_null(string? intro)
    {
        using var db = CreateDbContext();
        var ct = TestContext.Current.CancellationToken;
        db.AboutPages.Add(new AboutPage { Id = 1, Intro = "Gammel" });
        await db.SaveChangesAsync(ct);

        var dto = Body(await AboutEndpoints.Put(new AboutInput { Intro = intro }, db, ct));

        Assert.Null(dto.Intro);
        Assert.Null((await db.AboutPages.SingleAsync(ct)).Intro);
    }

    [Fact]
    public void Long_intro_fails_with_norwegian_message()
    {
        var input = Valid();
        input.Intro = new string('a', 201);
        var result = new AboutValidator().Validate(input);
        Assert.Contains(result.Errors, e => e.PropertyName == "Intro" && e.ErrorMessage == "Introteksten kan ha maks 200 tegn");
    }

    [Fact]
    public void Intro_length_is_checked_after_trimming()
    {
        var input = Valid();
        input.Intro = "  " + new string('a', 200) + "  ";
        Assert.True(new AboutValidator().Validate(input).IsValid);
    }

    [Fact]
    public void Title_length_is_checked_after_trimming()
    {
        var input = Valid();
        input.Sections[0].Title = " " + new string('a', 100) + " ";
        Assert.True(new AboutValidator().Validate(input).IsValid);
    }

    [Fact]
    public async Task Get_returns_sections_and_links_in_order()
    {
        using var db = CreateDbContext();
        db.AboutSections.AddRange(
            new AboutSection
            {
                SortOrder = 1,
                Title = "Andre",
                Links = [new AboutLink { SortOrder = 1, Label = "B", Url = "https://b.no/" }, new AboutLink { SortOrder = 0, Label = "A", Url = "https://a.no/" }]
            },
            new AboutSection { SortOrder = 0, Title = "Første" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var dto = Body(await AboutEndpoints.Get(db, TestContext.Current.CancellationToken));

        Assert.Equal(["Første", "Andre"], dto.Sections.Select(s => s.Title));
        Assert.Equal(["A", "B"], dto.Sections[1].Links.Select(l => l.Label));
    }

    [Fact]
    public async Task Put_replaces_everything_and_keeps_list_order()
    {
        using var db = CreateDbContext();
        var ct = TestContext.Current.CancellationToken;
        db.AboutSections.Add(new AboutSection { SortOrder = 0, Title = "Gammel", Links = [new AboutLink { Label = "x", Url = "https://x.no/" }] });
        await db.SaveChangesAsync(ct);

        await AboutEndpoints.Put(new AboutInput
        {
            Sections =
            [
                new AboutSectionInput { Title = "En" },
                new AboutSectionInput
                {
                    Title = "To",
                    Links = [new AboutLinkInput { Label = "Først", Url = "https://a.no" }, new AboutLinkInput { Label = "Så", Url = "https://b.no" }]
                }
            ]
        }, db, ct);

        var dto = Body(await AboutEndpoints.Get(db, ct));
        Assert.Equal(["En", "To"], dto.Sections.Select(s => s.Title));
        Assert.Equal(["Først", "Så"], dto.Sections[1].Links.Select(l => l.Label));
        Assert.Equal(["https://a.no/", "https://b.no/"], dto.Sections[1].Links.Select(l => l.Url));
        Assert.Equal(2, await db.AboutSections.CountAsync(ct));
        Assert.Equal(2, await db.AboutLinks.CountAsync(ct));
    }

    [Fact]
    public async Task Put_accepts_empty_list()
    {
        using var db = CreateDbContext();
        var ct = TestContext.Current.CancellationToken;
        db.AboutSections.Add(new AboutSection { Title = "Gammel" });
        await db.SaveChangesAsync(ct);

        var dto = Body(await AboutEndpoints.Put(new AboutInput(), db, ct));

        Assert.Empty(dto.Sections);
        Assert.Empty(db.AboutSections);
    }

    [Fact]
    public async Task Put_stores_normalized_url()
    {
        using var db = CreateDbContext();
        var ct = TestContext.Current.CancellationToken;

        await AboutEndpoints.Put(new AboutInput
        {
            Sections = [new AboutSectionInput { Links = [new AboutLinkInput { Label = " Side ", Url = " HTTPS://Example.com/Side " }] }]
        }, db, ct);

        var link = await db.AboutLinks.SingleAsync(ct);
        Assert.Equal("https://example.com/Side", link.Url);
        Assert.Equal("Side", link.Label);
    }

    [Fact]
    public void Http_url_fails_on_the_link()
    {
        var input = Valid();
        input.Sections[0].Links = [new AboutLinkInput { Label = "x", Url = "http://a.no" }];
        AssertFails(input, "Sections[0].Links[0].Url");
        var message = new AboutValidator().Validate(input).Errors.Single(e => e.PropertyName == "Sections[0].Links[0].Url").ErrorMessage;
        Assert.Equal("Lenken må starte med https://", message);
    }

    [Theory]
    [InlineData("[x](/no/terms)")]
    [InlineData("[x](mailto:a@b.no)")]
    public void Non_https_markdown_link_fails_on_the_text(string markdown)
    {
        var input = Valid();
        input.Sections[0].BodyMarkdown = markdown;
        AssertFails(input, "Sections[0].BodyMarkdown");
    }

    [Theory]
    [InlineData("[a](http://x \"t\")")]
    [InlineData("[](http://x)")]
    [InlineData("<javascript:x>")]
    [InlineData("[1]: http://x")]
    public void Other_link_forms_with_bad_targets_fail(string markdown)
    {
        var input = Valid();
        input.Sections[0].BodyMarkdown = markdown;
        AssertFails(input, "Sections[0].BodyMarkdown");
    }

    [Fact]
    public void Bare_http_text_passes()
    {
        var input = Valid();
        input.Sections[0].BodyMarkdown = "Se http://x";
        Assert.True(new AboutValidator().Validate(input).IsValid);
    }

    [Fact]
    public void Url_that_grows_past_500_when_normalized_fails()
    {
        var input = Valid();
        input.Sections[0].Links = [new AboutLinkInput { Label = "x", Url = "https://a.no/" + new string('æ', 400) }];
        var result = new AboutValidator().Validate(input);
        Assert.Contains(result.Errors, e => e.PropertyName == "Sections[0].Links[0].Url" && e.ErrorMessage == "Lenken er for lang");
    }

    [Fact]
    public void Label_length_is_checked_after_trimming()
    {
        var input = Valid();
        input.Sections[0].Links = [new AboutLinkInput { Label = " " + new string('a', 60) + " ", Url = "https://a.no" }];
        Assert.True(new AboutValidator().Validate(input).IsValid);
    }

    [Fact]
    public void Null_sections_fail_without_throwing()
    {
        var result = new AboutValidator().Validate(new AboutInput { Sections = null! });
        Assert.Contains(result.Errors, e => e.PropertyName == "Sections" && e.ErrorMessage == "Seksjoner mangler");
    }

    [Fact]
    public void Null_section_item_fails_without_throwing()
    {
        var result = new AboutValidator().Validate(new AboutInput { Sections = [null!] });
        Assert.Contains(result.Errors, e => e.PropertyName == "Sections[0]");
    }

    [Fact]
    public void Null_links_fail_without_throwing()
    {
        var input = Valid();
        input.Sections[0].Links = null!;
        var result = new AboutValidator().Validate(input);
        Assert.Contains(result.Errors, e => e.PropertyName == "Sections[0].Links" && e.ErrorMessage == "Knapper mangler");
    }

    [Fact]
    public void Null_link_item_fails_without_throwing()
    {
        var input = Valid();
        input.Sections[0].Links = [null!];
        var result = new AboutValidator().Validate(input);
        Assert.Contains(result.Errors, e => e.PropertyName == "Sections[0].Links[0]");
    }

    [Fact]
    public async Task Put_throws_when_an_invalid_url_gets_past_validation()
    {
        using var db = CreateDbContext();
        var input = new AboutInput { Sections = [new AboutSectionInput { Links = [new AboutLinkInput { Label = "x", Url = "http://a.no" }] }] };
        await Assert.ThrowsAsync<InvalidOperationException>(() => AboutEndpoints.Put(input, db, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Null_label_fails_without_throwing()
    {
        var input = Valid();
        input.Sections[0].Links = [new AboutLinkInput { Label = null!, Url = "https://a.no" }];
        AssertFails(input, "Sections[0].Links[0].Label");
    }

    [Fact]
    public void Null_url_fails_without_throwing()
    {
        var input = Valid();
        input.Sections[0].Links = [new AboutLinkInput { Label = "x", Url = null! }];
        AssertFails(input, "Sections[0].Links[0].Url");
    }

    [Fact]
    public void Nested_brackets_with_bad_target_fail()
    {
        var input = Valid();
        input.Sections[0].BodyMarkdown = "[a [b]](javascript:x)";
        AssertFails(input, "Sections[0].BodyMarkdown");
    }

    [Theory]
    [InlineData("[](")]
    [InlineData("[a](<")]
    [InlineData("<a:")]
    [InlineData("[1]: <")]
    public void Adversarial_body_is_checked_quickly(string unit)
    {
        var input = Valid();
        input.Sections[0].BodyMarkdown = string.Concat(Enumerable.Repeat(unit, 4000 / unit.Length));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        new AboutValidator().Validate(input);
        Assert.True(watch.ElapsedMilliseconds < 1000, $"took {watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Body_over_4000_fails_before_the_link_check()
    {
        var input = Valid();
        input.Sections[0].BodyMarkdown = string.Concat(Enumerable.Repeat("[](", 2000));
        var result = new AboutValidator().Validate(input);
        var errors = result.Errors.Where(e => e.PropertyName == "Sections[0].BodyMarkdown").ToList();
        Assert.Single(errors);
        Assert.Equal("Teksten kan ha maks 4000 tegn", errors[0].ErrorMessage);
    }

    [Fact]
    public void Empty_section_fails()
    {
        var input = new AboutInput { Sections = [new AboutSectionInput { Title = " ", BodyMarkdown = "" }] };
        Assert.False(new AboutValidator().Validate(input).IsValid);
    }

    [Fact]
    public void Too_many_sections_fail()
    {
        var input = new AboutInput { Sections = Enumerable.Range(0, 21).Select(i => new AboutSectionInput { Title = "t" }).ToList() };
        AssertFails(input, "Sections");
    }

    [Fact]
    public void Too_many_links_fail()
    {
        var input = Valid();
        input.Sections[0].Links = Enumerable.Range(0, 11).Select(i => new AboutLinkInput { Label = "x", Url = "https://a.no" }).ToList();
        AssertFails(input, "Sections[0].Links");
    }

    [Fact]
    public void Long_label_fails()
    {
        var input = Valid();
        input.Sections[0].Links = [new AboutLinkInput { Label = new string('a', 61), Url = "https://a.no" }];
        AssertFails(input, "Sections[0].Links[0].Label");
    }

    [Fact]
    public void Valid_input_passes() => Assert.True(new AboutValidator().Validate(Valid()).IsValid);

    [Fact]
    public async Task Endpoints_require_admin_for_put_and_allow_anonymous_get()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseInMemoryDatabase("routes"));
        await using var app = builder.Build();
        new AboutEndpoints.Endpoints().Map(app);

        var endpoints = ((IEndpointRouteBuilder)app).DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>().ToList();
        var put = endpoints.Single(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains("PUT"));
        var get = endpoints.Single(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains("GET"));

        Assert.Contains(put.Metadata.GetOrderedMetadata<IAuthorizeData>(), a => a.Policy == Policies.Admin);
        Assert.NotNull(get.Metadata.GetMetadata<IAllowAnonymous>());
    }

    private static void AssertFails(AboutInput input, string key)
    {
        var result = new AboutValidator().Validate(input);
        Assert.Contains(result.Errors, e => e.PropertyName == key);
    }
}
