using Maestro.Wpf.Contracts;
using Maestro.Wpf.ViewModels;
using Maestro.Wpf.Views;
using MediatR;
using vatSysToolbox;
using vatSysToolbox.Windows;

namespace Maestro.Plugin.Handlers;

public class OpenChangeFeederFixEstimateWindowRequestHandler(WindowManager windowManager, IMediator mediator, IErrorReporter errorReporter)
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
                    errorReporter);

                return new ChangeFeederFixEstimateView(viewModel);
            });

        return Task.CompletedTask;
    }
}
