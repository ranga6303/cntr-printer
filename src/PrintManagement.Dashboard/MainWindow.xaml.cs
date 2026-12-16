using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using PrintManagement.Printing.Abstractions;
using PrintManagement.Printing.Contracts;
using PrintManagement.Printing.Services;

namespace PrintManagement.Dashboard;

public partial class MainWindow : Window
{
    private readonly IWindowsPrintingService service = new WindowsPrintingService();
    private PrintSubmissionResult? last;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public MainWindow()
    {
        InitializeComponent();
        Queues.SelectionChanged += (_, _) => QueueView.SelectPrinter((Queues.SelectedItem as PrinterInfo)?.Name);
    }

    private async Task Run(Func<Task<object>> work)
    {
        Panel.IsEnabled = false;
        try { Result.Text = JsonSerializer.Serialize(await work(), Json); }
        catch (Exception e) { Result.Text = e.Message; }
        finally { Panel.IsEnabled = true; }
    }

    private async void Refresh(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        var queues = await Task.Run(() => service.DiscoverPrinters());
        Queues.ItemsSource = queues;
        Queues.SelectedIndex = -1;
        return queues;
    });

    private void Browse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "PDF files|*.pdf" };
        if (dialog.ShowDialog() == true) SourcePath.Text = dialog.FileName;
    }

    private PrintCommand ReadCommand() => new(Guid.NewGuid().ToString("N"),
        (Queues.SelectedItem as PrinterInfo)?.Name ?? "", SourcePath.Text,
        Destination.Text.Length == 0 ? null : Destination.Text,
        Pages.Text.Length == 0 ? null : new(PageSelectionMode.CUSTOM, Pages.Text));

    private async void Validate(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        var command = ReadCommand();
        return (object?)await Task.Run(() => service.ValidatePrintCommand(command)) ?? "Validation passed";
    });

    private async void Print(object sender, RoutedEventArgs e) => await Submit(false);

    private async void SubmitPaused(object sender, RoutedEventArgs e) => await Submit(true);

    private Task Submit(bool pause) => Run(async () =>
    {
        var command = ReadCommand();
        var result = await Task.Run(() =>
        {
            var receipt = service.SubmitPrintJob(command);
            // Stay on the submission worker. Do not wait for the UI or a queue refresh.
            var request = pause && receipt.WindowsJobId is > 0
                ? JobQueue.PauseSubmission(receipt) : null;
            return (receipt, request);
        });
        last = result.receipt;
        QueueView.Track(last, result.request);
        return last;
    });

    private PrintSubmissionResult Current => last ?? throw new InvalidOperationException("No job submitted.");

    private async void Observe(object sender, RoutedEventArgs e) => await Run(async () =>
        last = await Task.Run(() => service.GetPrintJobStatus(Current)));

    private async void Cancel(object sender, RoutedEventArgs e) => await Run(async () =>
        await Task.Run(() => service.CancelPrintJob(Current)));
}
