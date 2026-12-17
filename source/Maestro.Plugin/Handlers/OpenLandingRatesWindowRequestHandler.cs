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

public class OpenLandingRatesWindowRequestHandler(
    WindowManager windowManager,
    IAirportConfigurationProvider airportConfigurationProvider,
    ISessionManager sessionManager,
    IMediator mediator,
    IClock clock,
    IErrorWindow errorWindow)
    : IRequestHandler<OpenLandingRatesRequest>
{
    public async Task Handle(OpenLandingRatesRequest request, CancellationToken cancellationToken)
    {
        var airportConfiguration = airportConfigurationProvider.GetAirportConfiguration(request.AirportIdentifier);

        var session = await sessionManager.GetSession(request.AirportIdentifier, cancellationToken);

        SessionDto sessionDto;
        using (await session.Semaphore.LockAsync(cancellationToken))
        {
            sessionDto = session.Snapshot();
        }

        windowManager.OpenOrFocus(
            WindowKeys.LandingRates(request.AirportIdentifier),
            "Landing Rates",
            windowHandle =>
            {
                var pendingRatesChange = sessionDto.Sequence.PendingConfigurationChange as LandingRatesChangeDto;

                var viewModel = new LandingRatesViewModel(
                    request.AirportIdentifier,
                    sessionDto.Sequence.CurrentRunwayMode,
                    pendingRatesChange,
                    airportConfiguration,
                    sessionDto.Sequence.SurfaceWind,
                    mediator,
                    windowHandle,
                    clock,
                    errorWindow);

                return new LandingRatesView(viewModel);
            });
    }
}
