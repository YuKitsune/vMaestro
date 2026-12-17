using Maestro.Contracts.Sessions;
using Maestro.Core.Extensions;
using Maestro.Core.Sessions;
using Maestro.Wpf.Contracts;
using Maestro.Wpf.ViewModels;
using Maestro.Wpf.Views;
using MediatR;
using VatSysExtensions.Core;
using VatSysExtensions.Windows;

namespace Maestro.Plugin.Handlers;

public class OpenInsertFlightWindowRequestHandler(
    WindowManager windowManager,
    ISessionManager sessionManager,
    IMediator mediator,
    IErrorWindow errorWindow)
    : IRequestHandler<OpenInsertFlightWindowRequest>
{
    public async Task Handle(OpenInsertFlightWindowRequest request, CancellationToken cancellationToken)
    {
        var session = await sessionManager.GetSession(request.AirportIdentifier, cancellationToken);

        SessionDto sessionDto;
        using (await session.Semaphore.LockAsync(cancellationToken))
        {
            sessionDto = session.Snapshot();
        }

        windowManager.OpenOrFocus(
            WindowKeys.InsertFlight(request.AirportIdentifier),
            "Insert a Flight",
            windowHandle =>
            {
                var viewModel = new InsertFlightViewModel(
                    request.AirportIdentifier,
                    request.Options,
                    sessionDto,
                    windowHandle,
                    mediator,
                    errorWindow);

                return new InsertFlightView(viewModel);
            });
    }
}
