using System.Diagnostics;
using System.Runtime.InteropServices;
using PrintManagement.Printing.Native;
using PrintManagement.Printing.Submission;
using PrintManagement.Printing.Contracts;
using PrintManagement.Printing.Services;
using Xunit;
using Xunit.Abstractions;

namespace PrintManagement.Printing.IntegrationTests;

public sealed class PdfQueueTests(ITestOutputHelper log) : IDisposable
{
    private const string Queue = "Microsoft Print to PDF";
    private readonly WindowsPrintingService service = new();
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("PrintManagement-");

    private PrintCommand Create(int count = 5)
    {
        var id = Guid.NewGuid().ToString("N");
        string path = Path.Combine(folder.FullName, id + ".pdf");
        PdfFixture.Write(path, count);
        return new(id, Queue, path, Path.Combine(folder.FullName, id + "-out.pdf"));
    }

    private PrintSubmissionResult Print(PrintCommand command, params int[] expected)
    {
        var caps = service.GetPrinterCapabilities(Queue);
        Assert.True(caps.Printer.IsPdf);
        Assert.Equal("PORTPROMPT:", caps.Printer.Port);
        var job = service.SubmitPrintJob(command);
        Assert.True(job.SubmissionOutcome == SubmissionOutcome.SUBMITTED, job.ToString());
        Assert.True(job.WindowsJobId > 0);
        Assert.NotNull(job.SubmittedAt);
        Assert.NotEqual(SpoolerState.NOT_OBSERVED, job.SpoolerState);
        Assert.NotNull(job.ObservedAt);
        Assert.Null(job.Error);
        Assert.False(job.StatusFlags.IsDefault);
        var observation = service.GetPrintJobStatus(job);
        log.WriteLine($"Job {job.WindowsJobId}: {observation.SpoolerState} {observation.Error}");
        Assert.NotEqual(SpoolerState.STATUS_UNAVAILABLE, observation.SpoolerState);
        var timer = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                var actual = PdfFixture.Inspect(command.OutputFilePath!, command.PagesPerSheet,
                    command.Orientation == PrintOrientation.LANDSCAPE);
                Assert.Equal(expected, actual);
                return job;
            }
            catch (Exception ex) when ((ex is IOException or InvalidDataException) && timer.Elapsed.TotalSeconds < 20)
            { Thread.Sleep(100); }
        }
    }

    [Fact]
    public void A_Discovery()
    {
        var printer = Assert.Single(service.DiscoverPrinters(), p => p.Name == Queue);
        Assert.True(printer.IsPdf);
        Assert.NotEmpty(service.GetPrinterCapabilities(Queue).PaperSizes);
    }

    [Fact]
    public void B_AllPages() => Print(Create(), 1, 2, 3, 4, 5);

    [Fact]
    public void C_Custom() => Print(Create() with
    { PageSelection = new(PageSelectionMode.CUSTOM, "3,1-4,4", "2") }, 3, 1, 4);

    [Fact]
    public void D_ReverseOdd() => Print(Create() with
    { PageSelection = new(Parity: PageParity.ODD, Order: PageOrder.REVERSE) }, 5, 3, 1);

    [Fact]
    public void E_FourUpPartialSheet() => Print(Create() with { PagesPerSheet = 4 }, 1, 2, 3, 4, 5, 10, 10, 10);

    [Fact]
    public void F_Landscape() => Print(Create(1) with
    { Orientation = PrintOrientation.LANDSCAPE, Scaling = ScalingMode.ACTUAL_SIZE }, 1);

    [Fact]
    public void G_CustomScale() => Print(Create(2) with
    { Scaling = ScalingMode.CUSTOM_PERCENTAGE, ScalePercentage = 70 }, 1, 2);

    [Fact]
    public void H_InvalidInputCreatesNoJob()
    {
        var command = Create();
        File.WriteAllText(command.PdfPath, "invalid PDF");
        var result = service.SubmitPrintJob(command);
        Assert.Equal(SubmissionOutcome.SUBMISSION_FAILED, result.SubmissionOutcome);
        Assert.Null(result.WindowsJobId);
        Assert.False(File.Exists(command.OutputFilePath));
    }

    [Fact]
    public async Task I_ConcurrentJobs()
    {
        var a = Create(2);
        var b = Create(2) with { PagesPerSheet = 2 };
        var jobs = await Task.WhenAll(Task.Run(() => Print(a, 1, 2)), Task.Run(() => Print(b, 1, 2)));
        Assert.NotEqual(jobs[0].WindowsJobId, jobs[1].WindowsJobId);
    }

    [Fact]
    public void PerformanceAndMemory()
    {
        using var process = Process.GetCurrentProcess();
        long before = process.PrivateMemorySize64;
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < 3; i++) Print(Create(8) with { PagesPerSheet = 4 }, 1, 2, 3, 4, 5, 6, 7, 8);
        process.Refresh();
        long delta = process.PrivateMemorySize64 - before;
        log.WriteLine($"24 pages in {timer.ElapsedMilliseconds} ms; private delta {delta} bytes; peak working set {process.PeakWorkingSet64} bytes");
        Assert.True(timer.Elapsed < TimeSpan.FromMinutes(2));
        Assert.True(delta < 256L * 1024 * 1024);
    }

    [Fact]
    public void ObservePauseAndCancelOwnOpenJob()
    {
        var command = Create(1);
        var caps = service.GetPrinterCapabilities(Queue);
        Assert.True(caps.Printer.IsPdf);
        Assert.Equal("PORTPROMPT:", caps.Printer.Port);
        Assert.Null(service.ValidatePrintCommand(command));
        var mode = new DevModeConfigurator().Configure(command, caps);
        using var dc = GdiNative.CreateDCW("WINSPOOL", Queue, 0, mode);
        var info = new DOCINFOW { Size = Marshal.SizeOf<DOCINFOW>(), Name = command.JobReferenceId, Output = command.OutputFilePath };
        int id = GdiNative.StartDocW(dc, ref info);
        Assert.True(id > 0);
        try
        {
            var job = new PrintSubmissionResult(command.JobReferenceId, Queue, id, SubmissionOutcome.SUBMISSION_UNKNOWN, null);
            var active = service.GetPrintJobStatus(job);
            log.WriteLine($"Open job {id}: {active.SpoolerState}, mask {active.RawStatusMask}, {active.Error}");
            Assert.NotNull(active.RawStatusMask);
            Assert.NotNull(active.ObservedAt);
            Assert.Equal(active.SpoolerState, active.LastConfirmedSpoolerState);
            if ((active.RawStatusMask.Value & 8) != 0)
                Assert.Contains("JOB_STATUS_SPOOLING", active.StatusFlags);

            using var printer = WinSpoolNative.Open(Queue);
            const uint jobControlPause = 1;
            if (!WinSpoolNative.SetJobW(printer, id, 0, 0, jobControlPause))
                throw WinSpoolNative.Error("SetJobW pause");
            var paused = service.GetPrintJobStatus(active);
            log.WriteLine($"Paused job {id}: {paused.SpoolerState}, mask {paused.RawStatusMask}, {paused.Error}");
            Assert.Equal(SpoolerState.PAUSED, paused.SpoolerState);
            Assert.Equal(SpoolerState.PAUSED, paused.LastConfirmedSpoolerState);
            Assert.NotNull(paused.ObservedAt);
            Assert.Equal(1u, paused.RawStatusMask & 1u);
            Assert.Contains("JOB_STATUS_PAUSED", paused.StatusFlags);
            var result = service.CancelPrintJob(paused);
            Assert.True(result.Outcome == CancellationOutcome.CANCEL_REQUEST_ACCEPTED, result.ToString());
            Assert.NotEqual(SpoolerState.CANCELLED, service.GetPrintJobStatus(active).SpoolerState);
        }
        finally { GdiNative.AbortDoc(dc); }
    }

    [Fact]
    public void MissingQueueReportsWin32FailureWithoutLosingSubmission()
    {
        var job = new PrintSubmissionResult("test", $"Missing-{Guid.NewGuid():N}", 1,
            SubmissionOutcome.SUBMITTED, DateTimeOffset.UtcNow) { LastConfirmedSpoolerState = SpoolerState.PRINTING };
        var observation = service.GetPrintJobStatus(job);
        Assert.Equal(SubmissionOutcome.SUBMITTED, observation.SubmissionOutcome);
        Assert.Equal(job.WindowsJobId, observation.WindowsJobId);
        Assert.Equal(SpoolerState.STATUS_UNAVAILABLE, observation.SpoolerState);
        Assert.Equal(SpoolerState.PRINTING, observation.LastConfirmedSpoolerState);
        Assert.Null(observation.RawStatusMask);
        Assert.Empty(observation.StatusFlags);
        Assert.NotNull(observation.ObservedAt);
        Assert.NotNull(observation.Error);
        Assert.Equal("OpenPrinterW", observation.Error.Operation);
        Assert.True(observation.Error.Win32ErrorCode > 0);
        log.WriteLine(observation.Error.ToString());
    }

    [Fact]
    public void OversizeValidationRejectsBeforeStartDoc()
    {
        var command = Create(1) with { Scaling = ScalingMode.CUSTOM_PERCENTAGE, ScalePercentage = 500 };
        Assert.NotNull(service.ValidatePrintCommand(command));
        var result = service.SubmitPrintJob(command);
        Assert.Equal(SubmissionOutcome.SUBMISSION_FAILED, result.SubmissionOutcome);
        Assert.Null(result.WindowsJobId);
        Assert.False(File.Exists(command.OutputFilePath));
    }

    public void Dispose() => folder.Delete(true);
}
