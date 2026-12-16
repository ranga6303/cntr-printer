using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PrintManagement.Printing.Contracts;

namespace PrintManagement.Dashboard;

public partial class LiveQueue : UserControl
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly Dictionary<string, QueueHistory> histories = new(StringComparer.OrdinalIgnoreCase);
    private string? printer;
    private int? submittedId;
    private bool reading, changing, requested;
    private int version;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public LiveQueue()
    {
        InitializeComponent();
        timer.Tick += (_, _) =>
        {
            if (!reading && !changing && printer != null) Refresh();
        };
    }

    private void Start(object sender, RoutedEventArgs e) => Toggle(sender, e);

    private void Stop(object sender, RoutedEventArgs e)
    {
        timer.Stop();
        version++;
    }

    private void Toggle(object sender, RoutedEventArgs e)
    {
        timer.IsEnabled = Live.IsChecked == true;
        if (timer.IsEnabled) Refresh();
    }

    public void SelectPrinter(string? name)
    {
        version++;
        printer = name;
        submittedId = null;
        Jobs.ItemsSource = null;
        UpdateDetails();
        Message.Text = "";
        Status.Text = name == null ? "Select a printer." : "Reading queue…";
        if (name != null) histories.TryAdd(name, new());
        Refresh();
    }

    public void Track(PrintSubmissionResult receipt)
    {
        if (receipt.PrinterName != printer || receipt.WindowsJobId is not > 0) return;
        histories[receipt.PrinterName].Track(receipt);
        submittedId = receipt.WindowsJobId;
        version++;
        Refresh();
    }

    private void RefreshNow(object sender, RoutedEventArgs e) => Refresh();

    private async void Refresh()
    {
        RefreshJobs.IsEnabled = printer != null && !reading && !changing;
        if (!IsLoaded || printer == null) return;
        if (reading || changing)
        {
            requested = true;
            return;
        }

        var name = printer;
        var generation = version;
        reading = true;
        requested = false;
        RefreshJobs.IsEnabled = false;
        var history = histories[name];
        try
        {
            var snapshot = await Task.Run(() => JobQueue.Read(name));
            if (generation != version) return;
            history.Update(name, snapshot);
            Status.Text = $"{snapshot.Length} in queue   ·   Updated {DateTime.Now:T}";
        }
        catch (Exception ex)
        {
            if (generation != version) return;
            history.Unavailable(ex);
            Status.Text = $"Queue unavailable. {ex.Message}";
        }
        finally
        {
            reading = false;
            RefreshJobs.IsEnabled = printer != null && !changing;
            if (requested) _ = Dispatcher.InvokeAsync(Refresh);
        }
        var selected = (Jobs.SelectedItem as JobRow)?.Key;
        Jobs.ItemsSource = history.Rows;
        Jobs.SelectedItem = history.Rows.FirstOrDefault(row => row.Key.Id == submittedId)
            ?? history.Rows.FirstOrDefault(row => row.Key == selected);
        submittedId = null;
        if (Jobs.SelectedItem == null && history.Rows.Length > 0 && selected == null)
            Jobs.SelectedIndex = 0;
        if (Jobs.SelectedItem != null) Jobs.ScrollIntoView(Jobs.SelectedItem);
        UpdateDetails();
    }

    private void SelectJob(object sender, SelectionChangedEventArgs e) => UpdateDetails();

    private void UpdateDetails()
    {
        var row = Jobs.SelectedItem as JobRow;
        Pause.IsEnabled = !changing && row?.Current is { Finished: false, Paused: false };
        Resume.IsEnabled = !changing && row?.Current is { Finished: false, Paused: true };
        Availability.Text = row switch
        {
            null => "",
            { Observation.SpoolerState: SpoolerState.STATUS_UNAVAILABLE } => "Status unavailable. Refresh to try again.",
            { Current: null } => "Job no longer in the queue. Pause and resume are unavailable.",
            { Current.Finished: true } => "Job has completed or is being removed.",
            _ => ""
        };
        if (row == null)
        {
            Details.Text = "Select a job to view its status.";
            return;
        }
        var data = row.Observation;
        Details.Text = JsonSerializer.Serialize(new
        {
            windowsJobId = row.Key.Id,
            data.SpoolerState, data.LastConfirmedSpoolerState, data.RawStatusMask,
            data.StatusFlags, pagesPrinted = row.Current?.PagesPrinted, data.ObservedAt
        }, Json);
    }

    private async void ControlJob(object sender, RoutedEventArgs e)
    {
        if (changing || printer == null || Jobs.SelectedItem is not JobRow { CanControl: true } row) return;
        string name = printer;
        bool pause = sender == Pause;
        version++;
        changing = true;
        RefreshJobs.IsEnabled = false;
        UpdateDetails();
        Message.Text = $"Contacting spooler for job {row.Key.Id}…";
        try
        {
            string result = await Task.Run(() => JobQueue.Change(name, row.Key, pause));
            if (printer == name) Message.Text = result;
        }
        catch (Exception ex)
        {
            if (printer == name) Message.Text = $"Job {row.Key.Id}: {ex.Message}";
        }
        finally
        {
            changing = false;
            Refresh();
        }
    }
}
