namespace PodajDalej.Infrastructure;

/// <summary>
/// Settings from the "Frontend" section. Links in emails lead to this address.
/// </summary>
public sealed class FrontendOptions
{
    public string BaseUrl { get; set; } = "";
}
