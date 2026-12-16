using Maestro.Wpf.Contracts;
using Maestro.Wpf.ViewModels;
using Maestro.Wpf.Views;
using MediatR;
using VatSysExtensions.Core;
using VatSysExtensions.Windows;

namespace Maestro.Plugin.Handlers;

public class OpenSlotWindowRequestHandler(WindowManager windowManager, IMediator mediator, IErrorWindow errorWindow)
    : IRequestHandler<OpenSlotWindowRequest>
{
    public Task Handle(OpenSlotWindowRequest request, CancellationToken cancellationToken)
    {
        windowManager.OpenOrFocus(
            WindowKeys.Slot(request.AirportIdentifier),
            "Insert Slot",
            windowHandle =>
            {
                var viewModel = new SlotViewModel(
                    request.AirportIdentifier,
                    request.SlotId,
                    request.StartTime,
                    request.EndTime,
                    request.RunwayIdentifiers,
                    mediator,
                    windowHandle,
                    errorWindow);

                return new SlotView(viewModel);
            });

        return Task.CompletedTask;
    }
}
