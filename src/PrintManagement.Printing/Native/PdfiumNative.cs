namespace PrintManagement.Printing.Native;

internal static class PdfiumNative
{
    private static readonly object Gate = new();
    static PdfiumNative() => FPDF_InitLibrary();

    // PDFium retains the input pointer for the lifetime of the document.
    internal static T WithDocument<T>(ImmutableArray<byte> bytes, Func<nint, T> action)
    {
        lock (Gate)
        {
            var pinned = GCHandle.Alloc(ImmutableCollectionsMarshal.AsArray(bytes), GCHandleType.Pinned);
            try
            {
                var doc = FPDF_LoadMemDocument64(pinned.AddrOfPinnedObject(), (nuint)bytes.Length, 0);
                if (doc == 0) throw new InvalidDataException($"Cannot open PDF ({FPDF_GetLastError()}).");
                try { return action(doc); }
                finally { FPDF_CloseDocument(doc); }
            }
            finally { pinned.Free(); }
        }
    }

    internal static T WithPage<T>(nint doc, int number, Func<nint, T> action)
    {
        var page = FPDF_LoadPage(doc, number - 1);
        if (page == 0) throw new InvalidDataException($"Cannot load PDF page {number}.");
        try { return action(page); }
        finally { FPDF_ClosePage(page); }
    }

    [DllImport("pdfium")] private static extern void FPDF_InitLibrary();
    [DllImport("pdfium")] private static extern nint FPDF_LoadMemDocument64(nint data, nuint length, nint password);
    [DllImport("pdfium")] private static extern uint FPDF_GetLastError();
    [DllImport("pdfium")] private static extern void FPDF_CloseDocument(nint doc);
    [DllImport("pdfium")] internal static extern int FPDF_GetPageCount(nint doc);
    [DllImport("pdfium")] private static extern nint FPDF_LoadPage(nint doc, int index);
    [DllImport("pdfium")] private static extern void FPDF_ClosePage(nint page);
    [DllImport("pdfium")] internal static extern double FPDF_GetPageWidth(nint page);
    [DllImport("pdfium")] internal static extern double FPDF_GetPageHeight(nint page);
    [DllImport("pdfium")]
    internal static extern void FPDF_RenderPage(SafeDeviceContextHandle dc, nint page,
        int x, int y, int width, int height, int rotate, int flags);
}
