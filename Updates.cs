using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Velopack;
using Velopack.Sources;

namespace SplitPlay;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            SynchronizationContext.SetSynchronizationContext(
                new Microsoft.UI.Dispatching.DispatcherQueueSynchronizationContext(
                    Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()));
            new App();
        });
    }
}

public sealed partial class MainWindow
{
    readonly UpdateManager releases = new(new GithubSource(
        "https://github.com/Bin2hellnbak/SplitPlay", null, false));
    bool checking;
    bool CanRestart => !closing.IsCancellationRequested && Library.Visibility == Visibility.Visible
        && !applying && !Desktop.Active && launchQueue == null;

    void ConfigureUpdates()
    {
        VersionLabel.Text = "v" + (releases.CurrentVersion?.ToString()
            ?? typeof(App).Assembly.GetName().Version?.ToString(3));
        if (!releases.IsInstalled)
        {
            UpdateButton.Visibility = Visibility.Collapsed;
            return;
        }
        UpdateButton.Click += async (_, _) => await CheckUpdates(true);
        Library.Loaded += OnLibraryLoaded;
    }

    async void OnLibraryLoaded(object sender, RoutedEventArgs args)
    {
        Library.Loaded -= OnLibraryLoaded;
        await CheckUpdates(false);
    }

    async Task CheckUpdates(bool manual)
    {
        if (checking || closing.IsCancellationRequested) return;
        if (!CanRestart)
        {
            UpdateButton.Content = "Restore windows first";
            return;
        }
        bool installing = false;
        checking = true;
        UpdateButton.IsEnabled = false;
        UpdateButton.Content = "Checking…";
        ToolTipService.SetToolTip(UpdateButton, null);
        string next = "Check for updates";
        try
        {
            var update = await releases.CheckForUpdatesAsync().WaitAsync(TimeSpan.FromSeconds(25), closing.Token);
            if (update == null)
            {
                if (manual) next = "Up to date · Check again";
                return;
            }
            var asset = update.TargetFullRelease;
            if (asset.PackageId != "SplitPlay" || asset.SHA256?.Length != 64)
                throw new InvalidDataException("Unexpected release details.");
            next = $"Update to {asset.Version}";
            if (!CanRestart) return;
            var dialog = new ContentDialog
            {
                XamlRoot = Library.XamlRoot,
                Title = $"SplitPlay {asset.Version} is available",
                Content = "SplitPlay will download the update and restart. Your settings and games stay in place.",
                PrimaryButtonText = "Update and restart",
                CloseButtonText = "Later",
                DefaultButton = ContentDialogButton.Close
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary || !CanRestart) return;

            installing = true;
            Search.IsEnabled = false;
            foreach (Button card in Cards.Children) card.IsEnabled = false;
            IProgress<int> progress = new Progress<int>(n =>
            {
                if (!closing.IsCancellationRequested && !Search.IsEnabled)
                    UpdateButton.Content = $"Updating {n}%";
            });
            // Only spend disk space on the first patch when the player opts in.
            if (releases.IsPortable && update.DeltasToTarget.Length == 0 &&
                await Task.Run(() => PortableCache.Prepare(releases.CurrentVersion!.ToString(), closing.Token)))
            {
                var refreshed = await releases.CheckForUpdatesAsync().WaitAsync(TimeSpan.FromSeconds(25), closing.Token);
                if (refreshed?.TargetFullRelease.SHA256 != asset.SHA256)
                    throw new InvalidDataException("Release changed. Check again.");
                update = refreshed;
            }
            await releases.DownloadUpdatesAsync(update, progress.Report, closing.Token);
            if (!CanRestart) return;
            releases.WaitExitThenApplyUpdates(asset, silent: true, restart: true);
            Close();
        }
        catch (Exception ex)
        {
            if (!closing.IsCancellationRequested)
            {
                next = "Retry update check";
                ToolTipService.SetToolTip(UpdateButton, ex.Message);
            }
        }
        finally
        {
            checking = false;
            if (!closing.IsCancellationRequested)
            {
                if (installing)
                {
                    Search.IsEnabled = true;
                    foreach (Button card in Cards.Children) card.IsEnabled = true;
                }
                UpdateButton.Content = next;
                UpdateButton.IsEnabled = true;
            }
        }
    }
}
