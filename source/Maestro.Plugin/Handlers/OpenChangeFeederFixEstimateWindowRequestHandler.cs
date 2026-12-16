using Maestro.Wpf.Contracts;
using Maestro.Wpf.ViewModels;
using Maestro.Wpf.Views;
using MediatR;
using VatSysExtensions.Core;
using VatSysExtensions.Windows;

namespace Maestro.Plugin.Handlers;

public class OpenChangeFeederFixEstimateWindowRequestHandler(WindowManager windowManager, IMediator mediator, IErrorWindow errorWindow)
    : IRequestHandler<OpenChangeFeederFixEstimateWindowRequest>
{
    public Task Handle(OpenChangeFeederFixEstimateWindowRequest request, CancellationToken cancellationToken)
    {
        windowManager.OpenOrFocus(
            WindowKeys.ChangeFeederFixEstimate(request.AirportIdentifier),
            "Change ETA_FF",
            windowHandle =>
            {
                var viewModel = new ChangeFeederFixEstimateViewModel(
                    request.AirportIdentifier,
                    request.Callsign,
                    request.FeederFix,
                    request.OriginalFeederFixEstimate,
                    windowHandle,
                    mediator,
                    errorWindow);

                return new ChangeFeederFixEstimateView(viewModel);
            });

        return Task.CompletedTask;
    }
}
