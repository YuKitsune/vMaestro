using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Maestro.Contracts.Flights;
using MediatR;
using VatSysExtensions.Core;
using VatSysExtensions.Windows;

namespace Maestro.Wpf.ViewModels;

public partial class ChangeFeederFixEstimateViewModel : ObservableObject
{
    readonly IWindowHandle _windowHandle;
    readonly IMediator _mediator;
    readonly IErrorWindow _errorWindow;

    readonly string _airportIdentifier;

    [ObservableProperty]
    string _callsign;

    [ObservableProperty]
    string _feederFix;

    [ObservableProperty]
    DateTimeOffset _originalFeederFixEstimate;

    [ObservableProperty]
    DateTimeOffset _newFeederFixEstimate;

    public ChangeFeederFixEstimateViewModel(
        string airportIdentifier,
        string callsign,
        string feederFix,
        DateTimeOffset originalFeederFixEstimate,
        IWindowHandle windowHandle,
        IMediator mediator,
        IErrorWindow errorWindow)
    {
        _airportIdentifier = airportIdentifier;
        _callsign = callsign;
        _feederFix = feederFix;
        _originalFeederFixEstimate = originalFeederFixEstimate;
        _newFeederFixEstimate = originalFeederFixEstimate;

        _windowHandle = windowHandle;
        _mediator = mediator;
        _errorWindow = errorWindow;
    }

    [RelayCommand]
    public async Task ChangeFeederFixEstimate()
    {
        try
        {
            await _mediator.Send(
                new ChangeFeederFixEstimateRequest(_airportIdentifier, Callsign, NewFeederFixEstimate),
                CancellationToken.None);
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
