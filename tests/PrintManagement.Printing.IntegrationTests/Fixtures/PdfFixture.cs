using Xunit;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text;
using static PrintManagement.Printing.Native.PdfiumNative;

namespace PrintManagement.Printing.IntegrationTests;

internal static class PdfFixture
{
    // A black square on white with a page-specific gray center.
    internal static void Write(string path, int count)
    {
        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        void Add(string value)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{offsets.Count} 0 obj\n{value}\nendobj\n");
        }
        Add("<< /Type /Catalog /Pages 2 0 R >>");
        var kids = string.Join(" ", Enumerable.Range(0, count).Select(i => $"{3 + 2 * i} 0 R"));
        Add($"<< /Type /Pages /Kids [{kids}] /Count {count} >>");
        for (int i = 0; i < count; i++)
        {
            Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 300] /Resources << >> /Contents {4 + i * 2} 0 R >>");
            var content = $"0 g 20 20 260 260 re f 0.{i % 8 + 1} g 45 45 210 210 re f\n";
            Add($"<< /Length {content.Length} >>\nstream\n{content}endstream");
        }
        int start = pdf.Length;
        pdf.Append($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets) pdf.Append($"{offset:D10} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{start}\n%%EOF\n");
        File.WriteAllText(path, pdf.ToString(), Encoding.ASCII);
    }

    [DllImport("pdfium")] private static extern nint FPDFBitmap_Create(int w, int h, int alpha);
    [DllImport("pdfium")] private static extern void FPDFBitmap_Destroy(nint bitmap);
    [DllImport("pdfium")] private static extern nint FPDFBitmap_GetBuffer(nint bitmap);
    [DllImport("pdfium")] private static extern void FPDFBitmap_FillRect(nint bitmap, int x, int y, int w, int h, uint color);
    [DllImport("pdfium")] private static extern void FPDF_RenderPageBitmap(nint bitmap, nint page, int x, int y, int w, int h, int rotate, int flags);

    internal static int[] Inspect(string path, int nup, bool landscape)
    {
        return WithDocument(ImmutableArray.CreateRange(File.ReadAllBytes(path)), doc =>
        {
            var values = new List<int>();
            for (int i = 1; i <= FPDF_GetPageCount(doc); i++)
            {
                WithPage(doc, i, page =>
                {
                    Assert.Equal(landscape, FPDF_GetPageWidth(page) > FPDF_GetPageHeight(page));
                    var bitmap = FPDFBitmap_Create(100, 100, 0);
                    Assert.NotEqual(0, bitmap);
                    try
                    {
                        FPDFBitmap_FillRect(bitmap, 0, 0, 100, 100, uint.MaxValue);
                        FPDF_RenderPageBitmap(bitmap, page, 0, 0, 100, 100, 0, 0);
                        for (int slot = 0; slot < nup; slot++)
                        {
                            int x = nup == 4 ? 25 + 50 * (slot % 2) : 50;
                            int y = nup == 1 ? 50 : 25 + 50 * (slot / (nup == 4 ? 2 : 1));
                            var gray = Marshal.ReadByte(FPDFBitmap_GetBuffer(bitmap), 4 * (100 * y + x));
                            values.Add((int)Math.Round(gray / 25.5));
                        }
                    }
                    finally { FPDFBitmap_Destroy(bitmap); }
                    return true;
                });
            }
            return values.ToArray();
        });
    }
}
