using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Volumes;

namespace PodajDalej.IntegrationTests;

/// <summary>RustFS with the same image and keys as in compose.yaml and appsettings.json.</summary>
public static class RustFsContainer
{
    private const int Port = 9000;

    public static IContainer Create(IVolume? volume = null)
    {
        var builder = new ContainerBuilder("rustfs/rustfs:1.0.7")
            .WithEnvironment("RUSTFS_ACCESS_KEY", "podajdalej")
            .WithEnvironment("RUSTFS_SECRET_KEY", "local-dev-only-change-me")
            .WithPortBinding(Port, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
                request => request.ForPort(Port).ForPath("/health")));

        return (volume is null ? builder : builder.WithVolumeMount(volume, "/data")).Build();
    }

    public static string GetAddress(IContainer container) =>
        $"http://{container.Hostname}:{container.GetMappedPublicPort(Port)}";
}
