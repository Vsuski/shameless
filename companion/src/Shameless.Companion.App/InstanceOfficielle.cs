using System.Reflection;

namespace Shameless.Companion.App;

/// <summary>L'Instance et la version de cet exécutable. Seule une version Debug laisse changer son adresse.</summary>
public static class InstanceOfficielle
{
    public static string Url { get; } = typeof(InstanceOfficielle).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "UrlInstance").Value!;

    /// <summary>Le numéro de la Release, donné par la CI ; v0.0.0 : compilé à la main.</summary>
    public static string Version { get; } = $"v{typeof(InstanceOfficielle).Assembly.GetName().Version!.ToString(3)}";

#if DEBUG
    public static bool Modifiable => true;
#else
    public static bool Modifiable => false;
#endif
}
