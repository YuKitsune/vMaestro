using Maestro.Core.Contracts;
using MediatR;
using Serilog;
using VatSysExtensions.Core;

namespace Maestro.Plugin.Handlers;

public class ErrorNotificationHandler(IErrorWindow errorWindow, ILogger logger) : INotificationHandler<ErrorNotification>
{
    public Task Handle(ErrorNotification notification, CancellationToken cancellationToken)
    {
        logger.Error(notification.Exception, "An error occurred: {Message}", notification.Exception.Message);
        errorWindow.Show(notification.Exception.Message);
        return Task.CompletedTask;
    }
}
