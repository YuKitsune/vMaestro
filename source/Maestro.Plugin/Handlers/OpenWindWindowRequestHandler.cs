using System.Diagnostics;
using Maestro.Wpf.Contracts;
using Maestro.Wpf.ViewModels;
using Maestro.Wpf.Views;
using MediatR;
using VatSysExtensions.Core;
using VatSysExtensions.Windows;

namespace Maestro.Plugin.Handlers;

public class OpenWindWindowRequestHandler(WindowManager windowManager, IMediator mediator, IErrorWindow errorWindow)
    : IRequestHandler<OpenWindWindowRequest>
{
    public Task Handle(OpenWindWindowRequest request, CancellationToken cancellationToken)
    {
        try
        {
            windowManager.OpenOrFocus(
                WindowKeys.Wind(request.AirportIdentifier),
                "Wind Configuration",
                windowHandle =>
                {
                    var viewModel = new WindViewModel(
                        request.AirportIdentifier,
                        request.SurfaceWind,
                        request.UpperWind,
                        request.UpperWindAltitude,
                        mediator,
                        windowHandle,
                        errorWindow);

                    return new WindView(viewModel);
                });
        }
        catch (Exception ex)
        {
            Debugger.Break();
        }

        return Task.CompletedTask;
    }
}
