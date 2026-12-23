using JC.Web.SEO.Helpers.JsonLd;

namespace UltimateMonopoly.Models.Seo;

/// <summary>schema.org <c>WebApplication</c> — JC.Web ships no built-in for it. Declares the site as a free web
/// game app for rich results.</summary>
public sealed class WebApplicationSchema : SchemaObject
{
    public override string Type => "WebApplication";

    public string? Name { get; set; }
    public string? Url { get; set; }
    public string? Description { get; set; }
    public string? ApplicationCategory { get; set; }
    public string? OperatingSystem { get; set; }
    public OfferSchema? Offers { get; set; }
    public OrganisationSchema? Publisher { get; set; }
}
