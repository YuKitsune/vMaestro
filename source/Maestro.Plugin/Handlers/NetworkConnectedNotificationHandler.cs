using Maestro.Core.Configuration;
using Maestro.Core.Connectivity;
using Maestro.Core.Connectivity.Contracts;
using Maestro.Core.Sessions;
using MediatR;
using Serilog;

namespace Maestro.Plugin.Handlers;

/// <param name="PositionIdentifier">The callsign the controller connected to the network with.</param>
/// <param name="Environment">The environment derived from the server selected in the vatSys connect window.</param>
public record NetworkConnectedNotification(string PositionIdentifier, string Environment) : INotification;

public class NetworkConnectedNotificationHandler(
    IMaestroConnectionManager connectionManager,
    ISessionManager sessionManager,
    ServerConfiguration serverConfiguration,
    IMediator mediator,
    ILogger logger)
    : INotificationHandler<NetworkConnectedNotification>
{
    public async Task Handle(NetworkConnectedNotification notification, CancellationToken cancellationToken)
    {
        foreach (var airportIdentifier in sessionManager.ActiveSessions)
        {
            if (!connectionManager.TryGetConnection(airportIdentifier, out var connection))
            {
                if (serverConfiguration.AutoConnect)
                {
                    logger.Information(
                        "Automatically connecting {AirportIdentifier} to {ServerUrl} ({Environment})",
                        airportIdentifier,
                        connectionManager.CurrentServerUrl,
                        notification.Environment);

                    // Creates the connection and starts it, since we're connected to the network.
                    // Errors are reported by the handler.
                    await mediator.Send(
                        new CreateConnectionRequest(airportIdentifier, connectionManager.CurrentServerUrl),
                        cancellationToken);
                }

                continue;
            }

            try
            {
                if (connection!.IsConnected)
                    continue;

                logger.Information(
                    "Starting connection for {AirportIdentifier} ({Environment})",
                    airportIdentifier,
                    notification.Environment);

                await connection.Start(notification.PositionIdentifier, notification.Environment, cancellationToken);
            }
            catch (Exception e)
            {
                logger.Error(e, "Error starting connection for {AirportIdentifier}", airportIdentifier);
                throw;
            }
        }
    }
}
