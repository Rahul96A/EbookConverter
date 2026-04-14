using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EbookConverter;

/// <summary>
/// WPF Application entry point.
/// Bootstraps the embedded ASP.NET Core Kestrel server alongside the WPF window.
/// Architecture: WPF owns the process lifetime; Kestrel runs as a hosted service
/// so the API is available before WebView2 loads the React SPA.
/// </summary>
public partial class App : Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Build and start the embedded ASP.NET Core host on a background thread
        // so the WPF dispatcher isn't blocked during Kestrel startup.
        _host = EbookConverter.Program.CreateHostBuilder().Build();
        await _host.StartAsync();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync(TimeSpan.FromSeconds(5));
            _host.Dispose();
        }
        base.OnExit(e);
    }
}
