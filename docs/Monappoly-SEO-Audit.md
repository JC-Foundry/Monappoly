# Monappoly — technical SEO audit

**22 December 2026** · [Website](https://www.monappoly.com/) · [robots.txt](https://www.monappoly.com/robots.txt) · [Sitemap](https://www.monappoly.com/sitemap.xml)

**Fix the sitemap and the bare domain first.** The five public pages worked on www, but the sitemap listed local file URLs for all five. Public DNS lookups returned no IPv4 or IPv6 address for the bare domain.

## Public page checks

| Page | HTTP | Main heading | Canonical returned |
|---|---:|---|---|
| [Home](https://www.monappoly.com/) | 200 | Monappoly: Property Pandemonium | `/` |
| [Rules](https://www.monappoly.com/Rules) | 200 | Rules | `https://www.monappoly.com/Rules` |
| [Guides](https://www.monappoly.com/Guides) | 200 | Guides | `https://www.monappoly.com/Guides` |
| [Privacy](https://www.monappoly.com/Privacy) | 200 | Privacy Policy | `https://www.monappoly.com/Privacy` |
| [Terms](https://www.monappoly.com/Terms) | 200 | Terms of Service | `https://www.monappoly.com/Terms` |

All five pages had distinct titles and descriptions. All six guide screenshots had alt attributes and returned 200. The alternate path `/rules/` correctly identified `/Rules` as its canonical.

## P1 · Repair sitemap URL generation

The sitemap returned HTTP 200 and parseable XML on both the standard request and a repeat request with a query string. Every location used the wrong scheme.

| Observed location | Expected location |
|---|---|
| `file:///` | `https://www.monappoly.com/` |
| `file:///Guides` | `https://www.monappoly.com/Guides` |
| `file:///Privacy` | `https://www.monappoly.com/Privacy` |
| `file:///Rules` | `https://www.monappoly.com/Rules` |
| `file:///Terms` | `https://www.monappoly.com/Terms` |

[Monappoly's Program.cs](https://github.com/JC-Foundry/Monappoly/blob/master/UltimateMonopoly/Program.cs#L231-L254) explicitly registers the correct five public routes and passes the configured public origin to JC.Web. Keep this allow-list because most of the application requires authentication.

The likely cause is [SitemapXmlWriter.ToAbsolute](https://github.com/JC-Foundry/JC-Packages/blob/master/JC.Web/SEO/Services/SitemapXmlWriter.cs#L102-L105). It accepts any absolute URI. On Linux, a slash-prefixed path can parse as an absolute file URI, bypassing the configured web origin. The output matches that behaviour. Google attempts to crawl the locations supplied in a sitemap. See [Google's sitemap guidance](https://developers.google.com/search/docs/crawling-indexing/sitemaps/build-sitemap).

### Proposed JC.Web patch

Use one shared resolver for sitemap locations, canonical links and social URLs. Accept fully qualified HTTP and HTTPS URLs, resolve site-relative paths against the configured origin, and reject unsupported schemes. For sitemap entries, also enforce the intended production host.

The following illustrates the key distinction for the existing root-relative inputs. Validate the configured base URL and add tests before shipping.

```csharp
private static string ToAbsolute(string baseUrl, string location)
{
    if (Uri.TryCreate(location, UriKind.Absolute, out var absolute)
        && (absolute.Scheme == Uri.UriSchemeHttps
            || absolute.Scheme == Uri.UriSchemeHttp))
    {
        return absolute.AbsoluteUri;
    }

    if (location.StartsWith("//", StringComparison.Ordinal)
        || location.Contains('\\')
        || (!location.StartsWith('/') && Uri.TryCreate(location, UriKind.Absolute, out _)))
    {
        throw new ArgumentException("Expected a web URL or site-relative path.", nameof(location));
    }

    return $"{baseUrl.TrimEnd('/')}/{location.TrimStart('/')}";
}
```

Run regression tests on Linux and Windows for `/`, `/Rules`, `Guides`, fully qualified HTTPS URLs, explicit `file:` URIs and protocol-relative URLs. Include sitemap index links if the shared library supports split sitemaps. Publish a patched JC.Web package, update the consuming application and retest the deployed XML.

## P1 · Restore the bare domain

| Test | Audit result |
|---|---|
| `https://www.monappoly.com/` | 200 |
| `http://www.monappoly.com/Rules` | 301 to the same path over HTTPS, then 200 |
| `http://monappoly.com/` and `https://monappoly.com/` | Unreachable from the test environment |
| Public DNS for `monappoly.com` | No A or AAAA answers. Cloudflare nameservers present |
| Public DNS for `www.monappoly.com` | IPv4 addresses returned |

Check the current [A](https://dns.google/resolve?name=monappoly.com&type=A) and [AAAA](https://dns.google/resolve?name=monappoly.com&type=AAAA) answers and the Cloudflare zone before editing. The test gateway reported a connection failure, which does not establish an application-level 503.

If the apex still has no web record, create a proxied redirect-only A record for `@` pointing to `192.0.2.1`. Leave the working www tunnel and unrelated DNS records alone. Configure a Cloudflare Single Redirect with these settings.

| Setting | Value |
|---|---|
| Match expression | `(http.host eq "monappoly.com")` |
| Dynamic destination | `concat("https://www.monappoly.com", http.request.uri.path)` |
| Status | 301 |
| Preserve query string | Enabled |

Check both HTTP and HTTPS using `/Rules?utm_source=test`. The final URL should be `https://www.monappoly.com/Rules?utm_source=test`. See [Cloudflare's redirect-only DNS guidance](https://developers.cloudflare.com/fundamentals/manage-domains/redirect-domain/) and [root-to-www example](https://developers.cloudflare.com/rules/url-forwarding/examples/redirect-root-to-www/).

## P2 · Canonicals and Open Graph

The homepage emitted `/` for both its canonical and `og:url`, including on a request with a tracking parameter. The other four pages returned absolute canonicals. A browser can resolve a relative canonical, but specifying the full URL removes ambiguity.

[SeoBuilder.ToAbsolute](https://github.com/JC-Foundry/JC-Packages/blob/master/JC.Web/SEO/Helpers/SeoBuilder.cs#L187-L195) uses the same broad absolute-URI check as the sitemap writer. Apply the shared fix and verify both homepage tags resolve to `https://www.monappoly.com/`. See [Google's canonicalisation guidance](https://developers.google.com/search/docs/crawling-indexing/consolidate-duplicate-urls).

## P2 · Separate unknown URLs from protected routes

Two deliberately unknown URLs returned a 302 redirect to login followed by a 200 response. Real protected routes such as `/Games/Join` and `/new-game` also redirected to login. Preserve authentication for real private endpoints and return 404 for unmatched routes. Test both cases after any middleware change.

The login and registration pages both emitted `index,follow` with a homepage canonical. Review whether they should be indexed. Where exclusion is intended, use an appropriate page-level `noindex` directive and remove misleading homepage canonicals. Crawlers blocked by robots.txt cannot read a page's noindex directive. Keep authentication in place independently of crawler policy. See [Google's robots guidance](https://developers.google.com/search/docs/crawling-indexing/robots-meta-tag) and [HTTP status guidance](https://developers.google.com/search/docs/crawling-indexing/http-network-errors).

### Observed robots.txt

```text
User-agent: *
Disallow: /Admin
Disallow: /Identity
Disallow: /Game
Disallow: /Social
Disallow: /hangfire
Disallow: /hubs
Disallow: /api

Sitemap: https://www.monappoly.com/sitemap.xml
```

This file returned 200 and advertised the correct sitemap endpoint. Review case variants and the separate `/new-game` path. The existing `/Game` prefix also matches `/Games`.

## P3 · Structured data, previews and discovery

The WebApplication JSON-LD parsed on all five public pages. It identifies a free GameApplication for the web, a GBP price of zero and JC Foundry as publisher. The output includes redundant `type` properties alongside `@type`. Review serialisation for WebApplication, Offer and Organization. Validate the deployed result with the [Schema.org validator](https://validator.schema.org/). Rich-result eligibility was not established.

The homepage has Open Graph and Twitter text but lacks a preview image. Add a dedicated social image, use its absolute HTTPS address for both platforms and verify an anonymous request returns an image.

The homepage, Rules and Guides appeared separately in public searches. Test a more descriptive homepage title such as **Monappoly | Free Monopoly Board Game Companion App**. Retain the existing independent fan-project disclaimer. Potential guide topics include three-dice play, digital banking, house rules, loans and game statistics. Use Search Console to judge demand and performance. This audit did not establish Google positions, impressions, clicks or indexed page counts.

## Release verification

- [ ] Check both bare-domain schemes redirect to the HTTPS www host with path and query intact.
- [ ] Fetch robots.txt and parse the sitemap. Assert exactly seven expected HTTPS locations for the current release (the five public pages plus Login and Register).
- [ ] Reject file URIs, unexpected hosts and duplicate locations. Check each destination returns 200 without a login redirect.
- [ ] Check each public page's canonical and Open Graph URL against its intended production URL.
- [ ] Test a missing URL for 404 and a genuine protected endpoint for authentication.
- [ ] Validate JSON-LD and fetch the social image. Repeat these checks after deployment or on a schedule.

This report records live HTTP, DNS, source and search observations from the audit date. No code, DNS or deployment changes were made.
