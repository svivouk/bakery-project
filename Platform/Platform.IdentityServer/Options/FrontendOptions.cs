namespace Platform.IdentityServer.Options;

public sealed class FrontendOptions
{
    public const string SectionName = "Frontend";

    public string BaseUrl { get; set; } = "https://localhost:59796";
}
