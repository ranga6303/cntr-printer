namespace PrintManagement.Printing.Native;

internal static class GdiNative
{
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern SafeDeviceContextHandle CreateDCW(string driver, string name, nint output, byte[] mode);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern int GetDeviceCaps(SafeDeviceContextHandle dc, int index);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern int StartDocW(SafeDeviceContextHandle dc, ref DOCINFOW info);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern int StartPage(SafeDeviceContextHandle dc);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern int EndPage(SafeDeviceContextHandle dc);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern int EndDoc(SafeDeviceContextHandle dc);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern int AbortDoc(SafeDeviceContextHandle dc);
}
