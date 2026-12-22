using Maestro.Core.Configuration;
using Maestro.Core.Sessions;
using Maestro.Core.Sessions.Contracts;
using Maestro.Wpf.ViewModels;
using Maestro.Wpf.Views;
using MediatR;
using Serilog;
using VatSysExtensions.Core;
using VatSysExtensions.Windows;
using vatsys;

namespace Maestro.Plugin.Handlers;

public class MaestroSessionCreatedNotificationHandler(
    IAirportConfigurationProvider airportConfigurationProvider,
    ISessionManager sessionManager,
    LabelsConfiguration labelsConfiguration,
    WindowManager windowManager,
    IMediator mediator,
    IErrorWindow errorWindow,
    ILogger logger)
    : INotificationHandler<MaestroSessionCreatedNotification>
{
    public async Task Handle(MaestroSessionCreatedNotification notification, CancellationToken cancellationToken)
    {
        var airportConfiguration = airportConfigurationProvider.GetAirportConfiguration(notification.AirportIdentifier);

        var runwayModes = airportConfiguration.RunwayModes
            .Select(rm => new RunwayModeViewModel(rm, airportConfiguration.DefaultOffModeSeparationSeconds))
            .ToArray();

        windowManager.OpenOrFocus(
            WindowKeys.Maestro(notification.AirportIdentifier),
            $"TFMS: {notification.AirportIdentifier}",
            windowHandle =>
            {
                // The session ends when the window closes
                windowHandle.BeforeClose += async (_, _) =>
                {
                    try
                    {
                        // The extension destroys the sessions itself when it stops, before it closes the windows
                        if (!sessionManager.SessionExists(notification.AirportIdentifier))
                            return;

                        // TODO: Revisit confirmation dialog
                        await mediator.Send(
                            new DestroyMaestroSessionRequest(notification.AirportIdentifier),
                            cancellationToken);
                    }
                    catch (Exception ex)
                    {
                        errorWindow.Show(ex.Message);
                    }
                };

                return new MaestroView(
                    new MaestroViewModel(
                        notification.AirportIdentifier,
                        airportConfiguration.Runways, // TODO: Remove these, and just use the Airport Configuration
                        runwayModes,
                        airportConfiguration.Views,
                        mediator,
                        errorWindow,
                        labelsConfiguration,
                        airportConfiguration),
                    mediator,
                    errorWindow,
                    labelsConfiguration,
                    airportConfigurationProvider,
                    logger);
            },
            new WindowOptions { Size = WindowSize.Absolute(640, 800) });

        // Immediately start session if we're connected to VATSIM
        if (Network.IsConnected)
        {
            await mediator.Publish(new NetworkConnectedNotification(Network.Callsign, VatsimEnvironment.Current), cancellationToken);
        }
    }
}
