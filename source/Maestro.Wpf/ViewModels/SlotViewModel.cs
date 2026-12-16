using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Maestro.Contracts.Slots;
using MediatR;
using VatSysExtensions.Core;
using VatSysExtensions.Windows;

namespace Maestro.Wpf.ViewModels;

public partial class SlotViewModel : ObservableObject
{
    readonly IMediator _mediator;
    readonly IWindowHandle _windowHandle;
    readonly IErrorWindow _errorWindow;

    readonly string _airportIdentifier;
    readonly Guid? _slotId;

    [ObservableProperty]
    DateTimeOffset _startTime;

    [ObservableProperty]
    DateTimeOffset _endTime;

    readonly string[] _runwayIdentifiers;

    public SlotViewModel(
        string airportIdentifier,
        Guid? slotId,
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        string[] runwayIdentifiers,
        IMediator mediator,
        IWindowHandle windowHandle,
        IErrorWindow errorWindow)
    {
        _airportIdentifier = airportIdentifier;
        _slotId = slotId;
        StartTime = startTime;
        EndTime = endTime;
        _runwayIdentifiers = runwayIdentifiers;

        _mediator = mediator;
        _windowHandle = windowHandle;
        _errorWindow = errorWindow;
    }

    [RelayCommand]
    public async Task CreateOrModifySlot()
    {
        try
        {
            if (_slotId is null)
            {
                await _mediator.Send(
                    new CreateSlotRequest(_airportIdentifier, StartTime, EndTime, _runwayIdentifiers),
                    CancellationToken.None);
            }
            else
            {
                await _mediator.Send(
                    new ModifySlotRequest(_airportIdentifier, _slotId.Value, StartTime, EndTime),
                    CancellationToken.None);
            }

            _windowHandle.Close();
        }
        catch (Exception ex)
        {
            _errorWindow.Show(ex.Message);
        }
    }

    [RelayCommand]
    public async Task DeleteSlot()
    {
        try
        {
            if (_slotId is not null)
            {
                await _mediator.Send(
                    new DeleteSlotRequest(_airportIdentifier, _slotId.Value),
                    CancellationToken.None);
            }

            _windowHandle.Close();
        }
        catch (Exception ex)
        {
            _errorWindow.Show(ex.Message);
        }
    }

    [RelayCommand]
    public void CloseWindow()
    {
        _windowHandle.Close();
    }
}
