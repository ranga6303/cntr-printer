using static PrintManagement.Printing.Native.PdfiumNative;

namespace PrintManagement.Printing.Preparation;

public sealed class PdfDocumentPreparer : IPdfDocumentPreparer
{
    public PreparedDocument Prepare(PrintCommand command, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var bytes = ImmutableCollectionsMarshal.AsImmutableArray(File.ReadAllBytes(command.PdfPath));
        return WithDocument(bytes, doc =>
        {
            var pages = PageSelectionParser.Parse(command.PageSelection ?? new(), FPDF_GetPageCount(doc));
            foreach (int number in pages)
            {
                token.ThrowIfCancellationRequested();
                WithPage(doc, number, page =>
                {
                    if (!(FPDF_GetPageWidth(page) > 0 && FPDF_GetPageHeight(page) > 0))
                        throw new InvalidDataException("Invalid PDF page dimensions.");
                    return true;
                });
            }
            return new PreparedDocument(bytes, pages);
        });
    }
}
