using System.Reflection;
using System.Windows.Forms;
using CommunityToolkit.Mvvm.Messaging;
using Maestro.Contracts.Flights;
using Maestro.Contracts.Shared;
using Maestro.Core;
using Maestro.Core.Configuration;
using Maestro.Core.Integration;
using Maestro.Core.Model;
using Maestro.Core.Sessions;
using Maestro.Core.Sessions.Contracts;
using Maestro.Plugin.Configuration;
using Maestro.Plugin.Handlers;
using Maestro.Plugin.Infrastructure;
using Maestro.Wpf;
using Maestro.Wpf.Contracts;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using VatSysExtensions;
using VatSysExtensions.Core;
using VatSysExtensions.Core.BackgroundWork;
using VatSysExtensions.Hosting;
using VatSysExtensions.Windows;
using vatsys;

namespace Maestro.Plugin;

/// <summary>
/// The vatSys extension. The vatSys Extension Host starts and stops it while vatSys runs. The plugin build runs it as
/// a normal vatSys plugin (see <c>Plugin</c>).
/// </summary>
public class Extension : IExtension
{
#if DEBUG
    public const string Name = "Maestro - Debug";
#else
    public const string Name = "Maestro";
#endif

    /// <summary>
    /// The ID of the extension. Keep it the same as the ID in extension.json.
    /// </summary>
    public const string Id = "dev.eoinmotherway.maestro";

    // The actions that undo the start, in the opposite sequence of the start
    readonly Stack<Action> _stopActions = new();

    readonly AircraftLandingCircuitBreaker _aircraftLandingCircuitBreaker = new();

    PluginConfiguration? _configuration;
    AsyncNotificationPublisher? _notificationPublisher;
    IMediator? _mediator;
    ISessionManager? _sessionManager;
    ILogger? _logger;
    WorkQueue? _workQueue;
    WindowManager? _windowManager;
    BackgroundTask? _windCheckTask;

    // The service collection already contains the logging services and ExtensionContext
    public void ConfigureExtension(IServiceCollection services, ExtensionContext context)
    {
        var configuration = ConfigureConfiguration(Path.GetDirectoryName(context.AssemblyPath)!);
        var logger = ConfigureLogger(configuration.Logging);
        _configuration = configuration;
        _logger = logger;

        // The service provider does not dispose the publisher, because it did not make it. The stop disposes it.
        _notificationPublisher = new AsyncNotificationPublisher(logger);

        services
            .AddConfiguration(configuration)
            .AddSingleton(configuration.Server)
            .AddViewModels()
            .AddMaestro()
            .AddMediatR(c =>
            {
                c.NotificationPublisher = _notificationPublisher;

                c.RegisterServicesFromAssemblies(
                    typeof(Core.AssemblyMarker).Assembly,
                    typeof(AssemblyMarker).Assembly,
                    typeof(Wpf.AssemblyMarker).Assembly
                );
            })
            .AddSingleton<IFixLookup, VatsysFixLookup>()
            .AddSingleton<IPerformanceLookup>(new YamlPerformanceLookup(configuration.AircraftPerformance, logger))
            .AddSingleton(logger)
            .AddLogging(builder => builder.AddSerilog(logger))
            .AddErrorWindow(Name)
            .AddWindowManager()
            .AddWorkQueue();
    }

    public Task StartAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        DpiAwareness.EnsureDpiAwareness();

        _mediator = serviceProvider.GetRequiredService<IMediator>();
        _sessionManager = serviceProvider.GetRequiredService<ISessionManager>();
        _workQueue = serviceProvider.GetRequiredService<WorkQueue>();
        _windowManager = serviceProvider.GetRequiredService<WindowManager>();
        _windCheckTask = new BackgroundTask(WindCheckWorker);

        _stopActions.Push(_windowManager.CloseAll);

        AddToolbarItems(_configuration!);

        Network.Connected += NetworkOnConnected;
        Network.Disconnected += NetworkOnDisconnected;
        _stopActions.Push(() =>
        {
            Network.Connected -= NetworkOnConnected;
            Network.Disconnected -= NetworkOnDisconnected;
        });

        MMI.SelectedTrackChanged += SelectedTrackChanged;
        _stopActions.Push(() => MMI.SelectedTrackChanged -= SelectedTrackChanged);

        // The extension host removes the callbacks when the extension stops
        var vatSysEvents = serviceProvider.GetRequiredService<IVatSysEvents>();
        vatSysEvents.SubscribeToFdrUpdates(OnFDRUpdate);
        vatSysEvents.SubscribeToRadarTrackUpdates(OnRadarTrackUpdate);

        var executingAssembly = Assembly.GetExecutingAssembly();
        var version = executingAssembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion ?? string.Empty;
#if RELEASE
        version = version.Split('+').First();
#endif
        _logger!.Information("{PluginName} {Version} initialized.", Name, version);

#if RELEASE
        // Check for updates in background (fire-and-forget)
        if (_configuration!.CheckForUpdates)
        {
            _ = GitHubReleaseChecker.CheckForUpdatesAsync(version, _logger);
        }
#endif

        // The extension can start after vatSys connected to VATSIM (for example, after a reload). Then Network.Connected
        // does not occur.
        if (Network.IsConnected)
            NetworkOnConnected(this, EventArgs.Empty);

        return Task.CompletedTask;
    }

    // Undo all that StartAsync did. After the stop, the extension host disposes the services. Thus, the work queue
    // stops, and the connections to the Maestro server close.
    public async Task StopAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        try
        {
            await StopWindCheck();

            // A session ends when its window closes, but the window does not wait for it. Thus, end the sessions before
            // the windows close.
            if (_sessionManager is not null && _mediator is not null)
            {
                foreach (var airportIdentifier in _sessionManager.ActiveSessions)
                    await _mediator.Send(new DestroyMaestroSessionRequest(airportIdentifier), cancellationToken);
            }
        }
        finally
        {
            while (_stopActions.Count > 0)
                _stopActions.Pop()();

            if (_notificationPublisher is not null)
                await _notificationPublisher.DisposeAsync();

            // Close the log file
            Log.CloseAndFlush();
        }
    }

    void SelectedTrackChanged(object sender, EventArgs e)
    {
        var selectedTrack = MMI.SelectedTrack;
        var callsign = selectedTrack?.GetFDR()?.Callsign;
        WeakReferenceMessenger.Default.Send(new VatsysTrackSelectedNotification(callsign));
    }

    // The extension host loads the assembly from bytes, thus Assembly.Location is empty
    PluginConfiguration ConfigureConfiguration(string assemblyDirectory)
    {
        var configFilePath = ConfigurationLocator.LocateConfigurationFile(assemblyDirectory);

        var configurationYaml = File.ReadAllText(configFilePath);
        var configuration = YamlConfigurationLoader.LoadFromYaml(configurationYaml);

        return configuration;
    }

    ILogger ConfigureLogger(ILoggingConfiguration loggingConfiguration)
    {
        var logFileName = Path.Combine(Helpers.GetFilesFolder(), "maestro_log.txt");

        // TODO: Include the airport in the log output
        var logger = new LoggerConfiguration()
            .WriteTo.File(
                path: logFileName,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: loggingConfiguration.MaxFileAgeDays,
                outputTemplate: "{Timestamp:u} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .MinimumLevel.Is(loggingConfiguration.LogLevel)
            .CreateLogger();

        Log.Logger = logger;

        return logger;
    }

    void AddToolbarItems(PluginConfiguration pluginConfiguration)
    {
        const string menuItemCategory = "TFMS";

        foreach (var airportConfiguration in pluginConfiguration.Airports)
        {
            var menuItem = new CustomToolStripMenuItem(
                CustomToolStripMenuItemWindowType.Main,
                menuItemCategory,
                new ToolStripMenuItem(airportConfiguration.Identifier));

            menuItem.Item.Click += (_, _) => OpenOrFocusWindowFor(airportConfiguration.Identifier);

            MMI.AddCustomMenuItem(menuItem);

            // vatSys has no method that removes a custom menu item
            var item = menuItem.Item;
            _stopActions.Push(() => item.Owner?.Items.Remove(item));
        }
    }

    void OpenOrFocusWindowFor(string airportIdentifier)
    {
        if (_windowManager is null || _windowManager.Focus(WindowKeys.Maestro(airportIdentifier)))
            return;

        TryEnqueue(async () =>
        {
            if (_mediator is null)
                return;

            await _mediator.Send(new CreateMaestroSessionRequest(airportIdentifier), CancellationToken.None);
        });
    }

    void NetworkOnConnected(object sender, EventArgs e)
    {
        try
        {
            TryEnqueue(async () =>
            {
                if (_mediator is null)
                    return;

                await _mediator.Publish(new NetworkConnectedNotification(Network.Callsign), CancellationToken.None);
            });

            TryEnqueue(StartWindCheck);
        }
        catch (Exception ex)
        {
            _logger?.Error(ex, "An error occurred while handling Network.Connected.");
            Errors.Add(ex, Name);
        }
    }

    void NetworkOnDisconnected(object sender, EventArgs e)
    {
        try
        {
            TryEnqueue(async () =>
            {
                if (_mediator is null)
                    return;

                await _mediator.Publish(new NetworkDisconnectedNotification(), CancellationToken.None);
            });

            TryEnqueue(StopWindCheck);
        }
        catch (Exception ex)
        {
            _logger?.Error(ex, "An error occurred while handling Network.Disconnected.");
            Errors.Add(ex, Name);
        }
    }

    Task StartWindCheck()
    {
        if (_windCheckTask is null || _windCheckTask.IsRunning)
            return Task.CompletedTask;

        _logger?.Information("Wind check starting");
        _windCheckTask.Start();

        return Task.CompletedTask;
    }

    async Task StopWindCheck()
    {
        if (_windCheckTask is null || !_windCheckTask.IsRunning)
            return;

        // Fire and forget - don't block the event handler waiting for the task to complete
        _logger?.Information("Wind check stopping");
        await _windCheckTask.Stop();
    }

    async Task WindCheckWorker(CancellationToken cancellationToken)
    {
        var checkInterval = TimeSpan.FromMinutes(30);
        var errorInterval = TimeSpan.FromMinutes(5);
        var windCheckTimeout = TimeSpan.FromMinutes(1);

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    if (Network.IsConnected && _sessionManager is not null && _mediator is not null)
                    {
                        var timeoutCancellationTokenSource = new CancellationTokenSource(windCheckTimeout);
                        foreach (var airportIdentifier in _sessionManager.ActiveSessions)
                        {
                            await _mediator.Send(
                                new RefreshWindRequest(airportIdentifier),
                                timeoutCancellationTokenSource.Token);
                        }
                    }

                    await Task.Delay(checkInterval, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    // Ignored
                }
                catch (Exception ex)
                {
                    _logger?.Error(ex, "Error updating wind");
                    await Task.Delay(errorInterval, cancellationToken);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger?.Information("Wind check stopping");
        }
        catch (Exception ex)
        {
            _logger?.Fatal(ex, "Wind check failed");
        }
    }

    void OnFDRUpdate(FDP2.FDR updated)
    {
        try
        {
            // Check if the flight has landed
            if (HasLanded(updated))
            {
                TryEnqueue(async () => await TryNotifyLanded(updated, CancellationToken.None));
            }

            TryEnqueue(async () => await TransmitFdr(updated));
        }
        catch (Exception ex)
        {
            _logger?.Error(ex, "Failed to handle OnFDRUpdate for {Callsign}.", updated.Callsign);
        }
    }

    void OnRadarTrackUpdate(RDP.RadarTrack updated)
    {
        try
        {
            // Check if the aircraft has landed
            if (updated.CoupledFDR is null || updated.OnGround)
            {
                var fdr = FDP2.GetFDRs.FirstOrDefault(f => f.Callsign == updated.ActualAircraft.Callsign);
                if (fdr is not null && HasLanded(fdr))
                {
                    TryEnqueue(async () => await TryNotifyLanded(fdr, CancellationToken.None));
                }
            }

            if (updated.CoupledFDR is null)
                return;

            // We publish the FlightUpdatedEvent here because OnFDRUpdate and Network_Connected aren't guaranteed to
            // fire for all flights when initially connecting to the network.
            // The handler for this event will publish the FlightPositionReport if a FlightPosition is available.

            TryEnqueue(async () => await TransmitFdr(updated.CoupledFDR));
        }
        catch (Exception ex)
        {
            _logger?.Error(ex, "Failed to handle OnRadarTrackUpdate for {Callsign}.", updated.CoupledFDR?.Callsign);
        }
    }

    bool HasLanded(FDP2.FDR updated)
    {
        var lastWaypointIndex = updated.ParsedRoute.FindLastIndex(s => s.Type == FDP2.FDR.ExtractedRoute.Segment.SegmentTypes.WAYPOINT);
        var didPassLastWaypoint = updated.ParsedRoute.OverflownIndex >= lastWaypointIndex;

        var isOnGround = updated.CoupledTrack is not null && updated.CoupledTrack.OnGround;

        return didPassLastWaypoint && isOnGround;
    }

    async Task TryNotifyLanded(FDP2.FDR fdr, CancellationToken cancellationToken)
    {
        if (_mediator is null)
            return;

        if (_sessionManager is null || !_sessionManager.SessionExists(fdr.DesAirport))
            return;

        // Already notified, nothing to do
        if (!_aircraftLandingCircuitBreaker.TrySetBreaker(fdr.Callsign))
            return;

        var lastWaypoint = fdr.ParsedRoute.Last(s => s.Type == FDP2.FDR.ExtractedRoute.Segment.SegmentTypes.WAYPOINT);
        var landingTime = lastWaypoint.ATO;

        if (lastWaypoint.ATO == default || lastWaypoint.ATO == DateTime.MaxValue)
        {
            landingTime = lastWaypoint.ETO;
            _logger?.Warning("{Callsign} actual landing time was {ActualLandingTime}, using ETA of last waypoint {LastWaypointEstimate}", fdr.Callsign, lastWaypoint.ATO, lastWaypoint.ETO);
        }

        await _mediator.Publish(new FlightLandedNotification(fdr.DesAirport, fdr.Callsign, landingTime), cancellationToken);
    }

    async Task TransmitFdr(FDP2.FDR updated)
    {
        if (_mediator is null)
            return;

        await _mediator.Send(new TransmitFdrRequest(updated), CancellationToken.None);
    }

    void TryEnqueue(Func<Task> func)
    {
        _workQueue?.Enqueue(_ => func());
    }
}
