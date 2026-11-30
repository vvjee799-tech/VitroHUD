using Windows.Management.Deployment;

namespace VitroHUD.Desktop;

internal static class BackgroundLauncher
{
    internal static void DiscoverInstalledClients()
    {
        foreach (var provider in Clients.All)
        {
            try { FindExecutable(provider); } catch { }
        }
    }
    public static string? FindExecutable(string provider)
    {
        var discovered = ClientDiscovery.FindExecutable(provider);
        if (discovered != null) { ClientDiscovery.TryRemember(provider, discovered); return discovered; }
        if (provider is not ("Claude" or "ChatGPT")) return null;
        try
        {
            var packages = new PackageManager().FindPackagesForUser("");
            var package = packages.Where(p => provider == "Claude" ? p.Id.Name == "Claude" : p.Id.Name is "OpenAI.Codex" or "OpenAI.ChatGPT-Desktop").OrderByDescending(p => p.Id.Version.Major).ThenByDescending(p => p.Id.Version.Build).FirstOrDefault();
            if (package != null)
            {
                foreach (var name in ClientDiscovery.ExecutableNames(provider))
                {
                    foreach (var candidate in new[] { Path.Combine(package.InstalledLocation.Path, "app", name), Path.Combine(package.InstalledLocation.Path, name) })
                    {
                        if (ClientDiscovery.IsExecutable(provider, candidate)) { ClientDiscovery.TryRemember(provider, candidate); return candidate; }
                    }
                }
            }
        }
        catch { }
        return null;
    }
    public static bool IsRunning(string path) => Clients.All.Any(p => ClientDiscovery.IsRunning(p, path));
    public static void Start(string path)
    {
        ClientActivation.Start(path);
    }
}
