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
        var (environment, isConnected, isReady) = GetConnectionStatus(request.AirportIdentifier);
        windowManager.OpenOrFocus(
            WindowKeys.Connection(request.AirportIdentifier),
            "Setup",
            windowHandle => new ConnectionView(new ConnectionViewModel(request.AirportIdentifier, serverConfiguration, connectionManager.CurrentServerUrl, environment, isConnected, isReady, mediator, windowHandle, errorWindow)));

        return Task.CompletedTask;
    }

    (string, bool, bool) GetConnectionStatus(string airportIdentifier)
    {
        var connectionExists = connectionManager.TryGetConnection(airportIdentifier, out var connection);
        var isConnected = connectionExists && connection is not null && connection.IsConnected;
        var environment = connection?.Environment ?? string.Empty;

        return (environment, isConnected, connectionExists);
    }
}
