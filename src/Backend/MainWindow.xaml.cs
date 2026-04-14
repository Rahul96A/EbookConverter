using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace EbookConverter;

/// <summary>
/// MainWindow hosts WebView2 which loads the React SPA.
/// In development: points to Vite dev server (localhost:5173).
/// In production: points to bundled static files served by Kestrel.
/// </summary>
public partial class MainWindow : Window
{
    // Toggle this for production builds where React is served by Kestrel
    private const bool UseProductionBuild = false;
    private const string DevUrl = "http://localhost:5173";
    private const string ProdUrl = "http://localhost:5123";

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // Initialize WebView2 with default environment
        var env = await CoreWebView2Environment.CreateAsync(
            userDataFolder: System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), "EbookConverter", "WebView2Data"));

        await WebView.EnsureCoreWebView2Async(env);

        // Allow localhost API calls without CORS issues inside WebView2
        WebView.CoreWebView2.Settings.IsWebMessageEnabled = true;

        // Navigate to the React app
        var targetUrl = UseProductionBuild ? ProdUrl : DevUrl;
        WebView.CoreWebView2.Navigate(targetUrl);
    }
}
