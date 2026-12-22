namespace Maestro.Core.Connectivity;

public interface IMaestroConnectionManager
{
    Uri CurrentServerUrl { get; }

    Task<IMaestroConnection> CreateConnection(
        string airportIdentifier,
        Uri serverUrl,
        CancellationToken cancellationToken);

    bool TryGetConnection(string airportIdentifier, out IMaestroConnection? connection);

    Task RemoveConnection(string airportIdentifier, CancellationToken cancellationToken);
}
