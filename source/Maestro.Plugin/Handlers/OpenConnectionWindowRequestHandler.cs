using Maestro.Core.Configuration;
using Maestro.Core.Connectivity;
using Maestro.Wpf.Contracts;
using Maestro.Wpf.ViewModels;
using Maestro.Wpf.Views;
using MediatR;
using VatSysExtensions.Core;
using VatSysExtensions.Windows;

namespace Maestro.Plugin.Handlers;

public class OpenConnectionWindowRequestHandler(
    IMaestroConnectionManager connectionManager,
    WindowManager windowManager,
    ServerConfiguration serverConfiguration,
    IMediator mediator,
    IErrorWindow errorWindow)
    : IRequestHandler<OpenConnectionWindowRequest>
{
    public Task Handle(OpenConnectionWindowRequest request, CancellationToken cancellationToken)
    {
        var (isConnected, isReady) = GetConnectionStatus(request.AirportIdentifier);
        windowManager.OpenOrFocus(
            WindowKeys.Connection(request.AirportIdentifier),
            "Setup",
            windowHandle => new ConnectionView(new ConnectionViewModel(request.AirportIdentifier, serverConfiguration, connectionManager.CurrentServerUrl, isConnected, isReady, mediator, windowHandle, errorWindow)));

        return Task.CompletedTask;
    }

    (bool, bool) GetConnectionStatus(string airportIdentifier)
    {
        var connectionExists = connectionManager.TryGetConnection(airportIdentifier, out var connection);
        var isConnected = connectionExists && connection is not null && connection.IsConnected;

        return (isConnected, connectionExists);
    }
}
