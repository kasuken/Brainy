using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Xunit;

namespace Brainy.Web.Tests.ProductionSurface;

public sealed class ProductionSurfaceTests(BrainyWebApplicationFactory factory)
    : IClassFixture<BrainyWebApplicationFactory>
{
    [Fact]
    public async Task HttpLoginRedirectsToHttps()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("http://localhost")
        });

        using var response = await client.GetAsync("/Account/Login");

        response.StatusCode.Should().BeOneOf(HttpStatusCode.MovedPermanently, HttpStatusCode.TemporaryRedirect);
        response.Headers.Location.Should().NotBeNull();
        response.Headers.Location!.Scheme.Should().Be(Uri.UriSchemeHttps);
    }

    [Fact]
    public async Task HttpsLoginIncludesSecurityHeaders()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/Account/Login");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues("X-Content-Type-Options").Should().ContainSingle("nosniff");
        response.Headers.GetValues("Referrer-Policy").Should().ContainSingle("strict-origin-when-cross-origin");
        string.Join(";", response.Headers.GetValues("Content-Security-Policy"))
            .Should().Contain("object-src 'none'");
    }

    [Fact]
    public async Task AnonymousNotFoundDoesNotExposeCaptureAction()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/definitely-not-a-brainy-route");
        var content = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        content.Should().Contain("Page not found");
        content.Should().NotContain(">Capture<");
    }

    [Fact]
    public async Task ProductionRegistrationIsOpen()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/Account/Register");
        var content = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        content.Should().NotContain("Registration is closed");
        content.Should().Contain("Create account");
    }

    [Fact]
    public async Task AnonymousLandingPageRendersMarketingContent()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/");
        var content = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        content.Should().Contain("second brain");
        content.Should().MatchRegex("href=\"marketing[^\"]*\\.css\"");
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Account/Login")]
    [InlineData("/Account/Register")]
    public async Task PublicPages_ServeFingerprintedBrandingAssets(string path)
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();

        var logo = Regex.Match(content, "src=\"(?<url>img/logo\\.[a-z0-9]+\\.webp)\"");
        var favicon = Regex.Match(content, "href=\"(?<url>favicon\\.[a-z0-9]+\\.ico)\"");
        logo.Success.Should().BeTrue("the page should use the fingerprinted WebP logo");
        favicon.Success.Should().BeTrue("the page should use the fingerprinted favicon");
        content.Should().NotContain("img/logo.png");

        using var logoResponse = await client.GetAsync("/" + logo.Groups["url"].Value);
        logoResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        logoResponse.Content.Headers.ContentType?.MediaType.Should().Be("image/webp");
        (await logoResponse.Content.ReadAsByteArrayAsync()).Length.Should().BeGreaterThan(0);

        using var faviconResponse = await client.GetAsync("/" + favicon.Groups["url"].Value);
        faviconResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        faviconResponse.Content.Headers.ContentType?.MediaType.Should().BeOneOf("image/x-icon", "image/vnd.microsoft.icon");
        (await faviconResponse.Content.ReadAsByteArrayAsync()).Length.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task AnonymousFeaturesPageRendersStatically()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/features");
        var content = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        content.Should().Contain("Everything a second brain needs");
    }

    [Fact]
    public async Task AnonymousPricingPageRendersStatically()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/pricing");
        var content = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        content.Should().Contain("Most popular");
        content.Should().Contain("Priority email support for account and product questions");
        content.Should().Contain("Pro support emails are handled ahead of general feedback");
        content.Should().Contain("href=\"https://github.com/kasuken/Brainy/issues\"");
    }

    [Fact]
    public async Task AnonymousChangelogPageRendersStatically()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/changelog");
        var content = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        content.Should().Contain("Changelog");
        content.Should().Contain("5.12.4");
    }

    [Theory]
    [InlineData("/privacy", "Privacy Policy")]
    [InlineData("/terms", "Terms of Service")]
    [InlineData("/acceptable-use", "Acceptable Use Policy")]
    public async Task AnonymousTrustPagesRenderStaticallyWithDraftNotice(string path, string headingFragment)
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync(path);
        var content = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        content.Should().Contain(headingFragment);
        content.Should().Contain("Draft");
        content.Should().Contain("pending qualified legal review");
    }

    [Fact]
    public async Task PrivacyPage_LinksToTheRealExportAndDeletionFlows()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/privacy");
        var content = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        content.Should().Contain("href=\"/Account/Manage\"");
    }

    [Fact]
    public async Task MarketingFooter_LinksToAllLegalAndTrustPages()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/");
        var content = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        content.Should().Contain("href=\"/privacy\"");
        content.Should().Contain("href=\"/terms\"");
        content.Should().Contain("href=\"/acceptable-use\"");
        content.Should().Contain("href=\"mailto:support@brainy-me.com\"");
        content.Should().Contain("href=\"https://github.com/kasuken/Brainy/issues\"");
        content.Should().NotContain("/ai-transparency");
    }

    [Fact]
    public async Task RegisterPage_LinksToTermsAndPrivacyPolicy()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/Account/Register");
        var content = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        content.Should().Contain("href=\"/terms\"");
        content.Should().Contain("href=\"/privacy\"");
    }

    [Fact]
    public async Task TodayPageRequiresAuthentication()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/today");

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location?.AbsolutePath.Should().Be("/Account/Login");
        response.Headers.Location?.Query.Should().Contain("ReturnUrl=%2Ftoday");
    }

    [Fact]
    public async Task WeekPageRequiresAuthentication()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/today/week");

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location?.AbsolutePath.Should().Be("/Account/Login");
        response.Headers.Location?.Query.Should().Contain("ReturnUrl=%2Ftoday%2Fweek");
    }

    [Fact]
    public async Task CaptureSharePageRequiresAuthentication()
    {
        using var client = factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/capture/share");

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location?.AbsolutePath.Should().Be("/Account/Login");
        response.Headers.Location?.Query.Should().Contain("ReturnUrl=%2Fcapture%2Fshare");
    }

    [Fact]
    public async Task LivenessDoesNotRequireDatabase()
    {
        using var client = factory.CreateClient(new()
        {
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/health/live");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task LegacyPlatformHealthProbeDoesNotRequireDatabase()
    {
        using var client = factory.CreateClient(new()
        {
            BaseAddress = new Uri("https://localhost")
        });

        using var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
