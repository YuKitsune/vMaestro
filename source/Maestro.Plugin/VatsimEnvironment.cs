using System.Reflection;
using vatsys;

namespace Maestro.Plugin;

/// <summary>
///     Derives the Maestro environment from the server selected in the vatSys connect window.
/// </summary>
public static class VatsimEnvironment
{
    public const string Live = "VATSIM";

    /// <summary>
    ///     Gets the environment for the server vatSys is currently connected to:
    ///     <c>VATSIM</c> for the live network, the vatSys server name for the SweatBox and local servers
    ///     (e.g. <c>SweatBox-1</c>), or the server address for any other server.
    /// </summary>
    public static string Current
    {
        get
        {
            if (Network.IsOfficialServer)
                return Live;

            var serverAddress = Network.ServerIP;

            // vatSys keeps the SweatBox and local server details internal, and the profile can override the addresses
            if (Matches(serverAddress, "SweatBoxURL"))
                return GetInternalString("SweatBoxFriendlyName", "SweatBox-1");

            if (Matches(serverAddress, "SweatBox2URL"))
                return GetInternalString("SweatBox2FriendlyName", "SweatBox-2");

            if (Matches(serverAddress, "LocalServerURL"))
                return GetInternalString("LocalServerFriendlyName", "LocalHost");

            return string.IsNullOrEmpty(serverAddress) ? Live : serverAddress;
        }
    }

    static bool Matches(string serverAddress, string fieldName)
    {
        var address = GetInternalString(fieldName, string.Empty);
        return !string.IsNullOrEmpty(address) && string.Equals(serverAddress, address, StringComparison.OrdinalIgnoreCase);
    }

    static string GetInternalString(string fieldName, string fallback)
    {
        var field = typeof(Network).GetField(fieldName, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        return field?.GetValue(null) as string is { Length: > 0 } value ? value : fallback;
    }
}
