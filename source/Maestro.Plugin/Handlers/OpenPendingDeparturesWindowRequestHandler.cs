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

public class OpenPendingDeparturesWindowRequestHandler(
    WindowManager windowManager,
    ISessionManager sessionManager,
    IAirportConfigurationProvider airportConfigurationProvider,
    IMediator mediator,
    IClock clock,
    IErrorWindow errorWindow)
    : IRequestHandler<OpenPendingDeparturesWindowRequest>
{
    public async Task Handle(OpenPendingDeparturesWindowRequest request, CancellationToken cancellationToken)
    {
        var airportConfiguration = airportConfigurationProvider.GetAirportConfiguration(request.AirportIdentifier);
        var session = await sessionManager.GetSession(request.AirportIdentifier, cancellationToken);

        SessionDto sessionDto;
        using (await session.Semaphore.LockAsync(cancellationToken))
        {
            sessionDto = session.Snapshot();
        }

        var departureAirportIdentifiers = airportConfiguration.DepartureAirports
            .Select(d => d.Identifier)
            .ToArray();

        windowManager.OpenOrFocus(
            WindowKeys.InsertDeparture(request.AirportIdentifier),
            "Insert a Flight",
            windowHandle =>
            {
                var viewModel = new PendingDeparturesViewModel(
                    request.AirportIdentifier,
                    departureAirportIdentifiers,
                    sessionDto,
                    windowHandle,
                    mediator,
                    clock,
                    errorWindow);

                return new PendingDeparturesView(viewModel);
            });
    }
}
