using Maestro.Contracts.Connectivity;

namespace Maestro.Core.Configuration;

public class ServerConfiguration
{
    public required Uri Uri { get; init; }
    /// <summary>
    ///     No longer used: the environment is derived from the server selected in the vatSys connect window.
    ///     Kept so that existing configuration files still load.
    /// </summary>
    [Obsolete("The environment is derived from the VATSIM server vatSys is connected to.")]
    public string[]? Environments { get; init; }

    public int TimeoutSeconds { get; init; } = 30;
    public bool AutoConnect { get; init; } = false;
    public required Dictionary<string, Role[]> Permissions { get; init; }
}

public static class ActionKeys
{
    public const string ChangeTerminalConfiguration = nameof(ChangeTerminalConfiguration);
    public const string ChangeLandingRates = nameof(ChangeLandingRates);
    public const string MoveFlight = nameof(MoveFlight);
    public const string ChangeFeederFixEstimate = nameof(ChangeFeederFixEstimate);
    public const string ChangeApproachType = nameof(ChangeApproachType);
    public const string ManageSlots = nameof(ManageSlots);
    public const string InsertFlight = nameof(InsertFlight);
    public const string MakePending = nameof(MakePending);
    public const string ChangeRunway = nameof(ChangeRunway);
    public const string ManualDelay = nameof(ManualDelay);
    public const string MakeStable = nameof(MakeStable);
    public const string Recompute = nameof(Recompute);
    public const string Desequence = nameof(Desequence);
    public const string Resequence = nameof(Resequence);
    public const string RemoveFlight = nameof(RemoveFlight);
    public const string ModifyWind = nameof(ModifyWind);
}
