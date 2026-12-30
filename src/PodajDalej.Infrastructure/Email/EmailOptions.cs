namespace PodajDalej.Infrastructure.Email;

/// <summary>
/// Settings from the "Email" section of appsettings.json or environment variables (Email__Host etc.).
/// </summary>
public sealed class EmailOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; }
    public string From { get; set; } = "";
    public bool UseSsl { get; set; }
}
