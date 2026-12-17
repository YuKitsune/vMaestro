using Maestro.Wpf.Contracts;
using Maestro.Wpf.ViewModels;
using Maestro.Wpf.Views;
using MediatR;
using VatSysExtensions.Core;
using VatSysExtensions.Windows;

namespace Maestro.Plugin.Handlers;

public class ConfirmationRequestHandler(IGuiInvoker guiInvoker, IErrorWindow errorWindow) : IRequestHandler<ConfirmationRequest, ConfirmationResponse>
{
    public Task<ConfirmationResponse> Handle(ConfirmationRequest request, CancellationToken cancellationToken)
    {
        var taskCompletionSource = new TaskCompletionSource<ConfirmationResponse>();

        guiInvoker.InvokeOnGUI(mainForm =>
        {
            try
            {
                VatSysForm dialogForm = null!;

                var dialogViewModel = new DialogViewModel(
                    request.Message,
                    result =>
                    {
                        if (!taskCompletionSource.Task.IsCompleted)
                        {
                            taskCompletionSource.SetResult(new ConfirmationResponse(result));
                        }
                    },
                    closeDialog: () => dialogForm?.Close());

                var dialogView = new DialogView(dialogViewModel);

                dialogForm = new VatSysForm(request.Title, _ => dialogView, errorWindow, sizeToContent: true);

                // Handle form closing via X button as cancel
                dialogForm.FormClosing += (sender, e) =>
                {
                    if (!taskCompletionSource.Task.IsCompleted)
                    {
                        taskCompletionSource.SetResult(new ConfirmationResponse(false));
                    }
                };

                dialogForm.ShowDialog(mainForm);
            }
            catch (Exception ex)
            {
                taskCompletionSource.SetException(ex);
            }
        });

        return taskCompletionSource.Task;
    }
}
