using Maestro.Core.Configuration;
using Maestro.Core.Connectivity;
using Maestro.Core.Connectivity.Contracts;
using Maestro.Core.Sessions;
using MediatR;
using Serilog;

namespace Maestro.Plugin.Handlers;

public record NetworkConnectedNotification(string PositionIdentifier) : INotification;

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
                    await AutoConnect(airportIdentifier, cancellationToken);

                continue;
            }

            try
            {
                if (connection!.IsConnected)
                    continue;

                await connection.Start(notification.PositionIdentifier, cancellationToken);
            }
            catch (Exception e)
            {
                logger.Error(e, "Error starting connection for {AirportIdentifier}", airportIdentifier);
                throw;
            }
        }
    }

    async Task AutoConnect(string airportIdentifier, CancellationToken cancellationToken)
    {
        var environment = serverConfiguration.Environments.FirstOrDefault();
        if (string.IsNullOrEmpty(environment))
        {
            logger.Warning("Cannot automatically connect {AirportIdentifier}: no environments are configured", airportIdentifier);
            return;
        }

        logger.Information(
            "Automatically connecting {AirportIdentifier} to {ServerUrl} ({Environment})",
            airportIdentifier,
            connectionManager.CurrentServerUrl,
            environment);

        // Creates the connection and starts it, since we're connected to the network.
        // Errors are reported by the handler.
        await mediator.Send(
            new CreateConnectionRequest(airportIdentifier, connectionManager.CurrentServerUrl, environment!),
            cancellationToken);
    }
}
