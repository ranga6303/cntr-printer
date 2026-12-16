# Dependency Decision Log

## 1. Target Platform & Packaging
- **Target Framework:** `net10.0-windows` (`win-x64` RID).
- **Package Management:** Central Package Management (`Directory.Packages.props`).
- **Native Asset Policy:** Restrict runtime assets to `win-x64` so Linux/macOS native libraries are excluded from builds and publish artifacts.

---

## 2. PDF rendering

Selected [bblanchon.PDFium.Win32 161.0.8206](https://www.nuget.org/packages/bblanchon.PDFium.Win32/161.0.8206)
(Apache-2.0 package). Retain upstream PDFium and third-party notices for distribution.
NuGet restored the win-x64 native asset for .NET 10 and the DLL exports FPDF_RenderPage.
Direct HDC rendering avoids another graphics stack. Serialize native calls process-wide,
pin one compressed document snapshot per open operation and close each page after use.
The Release integration suite exercised the packaged DLL against real Microsoft
Print to PDF output, including multi-page rendering and concurrent callers.
