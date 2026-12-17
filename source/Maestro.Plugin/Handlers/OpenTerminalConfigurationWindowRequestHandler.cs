using Maestro.Contracts.Sessions;
using Maestro.Core.Configuration;
using Maestro.Core.Extensions;
using Maestro.Core.Infrastructure;
using Maestro.Core.Sessions;
using Maestro.Wpf.Contracts;
using Maestro.Wpf.ViewModels;
using Maestro.Wpf.Views;
using MediatR;
using VatSysExtensions.Core;
using VatSysExtensions.Windows;

namespace Maestro.Plugin.Handlers;

public class OpenTerminalConfigurationWindowRequestHandler(
    WindowManager windowManager,
    IAirportConfigurationProvider airportConfigurationProvider,
    ISessionManager sessionManager,
    IMediator mediator,
    IClock clock,
    IErrorWindow errorWindow)
    : IRequestHandler<OpenTerminalConfigurationRequest>
{
    public async Task Handle(OpenTerminalConfigurationRequest request, CancellationToken cancellationToken)
    {
        var airportConfiguration = airportConfigurationProvider.GetAirportConfiguration(request.AirportIdentifier);

        var session = await sessionManager.GetSession(request.AirportIdentifier, cancellationToken);

        SessionDto sessionDto;
        using (await session.Semaphore.LockAsync(cancellationToken))
        {
            sessionDto = session.Snapshot();
        }

        var runwayModes = airportConfiguration.RunwayModes
            .Select(r => new RunwayModeViewModel(r, airportConfiguration.DefaultOffModeSeparationSeconds))
            .ToArray();

        windowManager.OpenOrFocus(
            WindowKeys.TerminalConfiguration(request.AirportIdentifier),
            "TMA Configuration",
            windowHandle =>
            {
                var pendingModeChange = sessionDto.Sequence.PendingConfigurationChange as TerminalConfigurationChangeDto;

                var lastLandingTime = pendingModeChange is null
                    ? clock.UtcNow()
                    : pendingModeChange.LastLandingTimeInPreviousMode;

                var firstLandingTime = pendingModeChange is null
                    ? clock.UtcNow()
                    : pendingModeChange.FirstLandingTimeInNewMode;

                var viewModel = new TerminalConfigurationViewModel(
                    request.AirportIdentifier,
                    runwayModes,
                    new RunwayModeViewModel(sessionDto.Sequence.CurrentRunwayMode),
                    pendingModeChange is not null ? new RunwayModeViewModel(pendingModeChange.NewRunwayMode) : null,
                    lastLandingTime,
                    firstLandingTime,
                    airportConfiguration,
                    sessionDto.Sequence.SurfaceWind,
                    mediator,
                    windowHandle,
                    clock,
                    errorWindow);

                return new TerminalConfigurationView(viewModel);
            });
    }
}
