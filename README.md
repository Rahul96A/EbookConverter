# Ebook to PDF Converter

A desktop application that converts EPUB files to PDF using a WPF/.NET 8 backend with an embedded React 19 frontend.

## Architecture

```
┌─────────────────────────────────────────────────┐
│  WPF Window (MainWindow.xaml)                   │
│  ┌───────────────────────────────────────────┐  │
│  │  WebView2                                 │  │
│  │  ┌─────────────────────────────────────┐  │  │
│  │  │  React 19 SPA (Vite + Tailwind)     │  │  │
│  │  │  - Drag & drop .epub upload         │  │  │
│  │  │  - Real-time SSE progress           │  │  │
│  │  │  - Auto PDF download                │  │  │
│  │  └─────────────────────────────────────┘  │  │
│  └───────────────────────────────────────────┘  │
│                                                 │
│  Embedded Kestrel API (localhost:5123)           │
│  ├─ POST /api/convert     (upload .epub)        │
│  ├─ GET  /api/progress/:id (SSE stream)         │
│  └─ GET  /api/download/:id (PDF download)       │
│                                                 │
│  Conversion Pipeline:                           │
│  EPUB → VersOne.Epub → Merged HTML → Chromium   │
│       (extract/parse)   (inline CSS   → PDF     │
│                          + base64 img)           │
└─────────────────────────────────────────────────┘
```

## Project Structure

```
EbookConverter/
├── README.md
└── src/
    ├── Backend/                        (.NET 8 WPF + ASP.NET Core)
    │   ├── EbookConverter.csproj
    │   ├── App.xaml / App.xaml.cs       (WPF bootstrap + Kestrel startup)
    │   ├── MainWindow.xaml / .cs        (WebView2 host)
    │   ├── Program.cs                   (Kestrel config, DI, CORS, routing)
    │   ├── Models/
    │   │   └── ConversionJob.cs         (Job state tracking)
    │   ├── Controllers/
    │   │   ├── ConvertEndpoint.cs       (File upload + job creation)
    │   │   ├── ProgressEndpoint.cs      (SSE progress streaming)
    │   │   └── DownloadEndpoint.cs      (PDF file download)
    │   └── Services/
    │       ├── ConversionJobManager.cs  (Thread-safe job registry)
    │       ├── EpubParser.cs            (EPUB → merged HTML)
    │       ├── PdfRenderer.cs           (HTML → PDF via Chromium)
    │       └── TempFileCleanupService.cs(Background temp dir cleanup)
    └── Frontend/                       (React 19 + TypeScript + Vite)
        ├── package.json
        ├── vite.config.ts              (Proxy /api → :5123)
        ├── tsconfig.json
        ├── tailwind.config.js
        ├── postcss.config.js
        ├── index.html
        └── src/
            ├── main.tsx
            ├── App.tsx
            ├── index.css
            ├── types/index.ts
            ├── hooks/useConversion.ts   (Upload + SSE + download logic)
            └── components/
                ├── FileUpload.tsx        (Drag-and-drop UI)
                ├── ProgressDisplay.tsx   (Progress bar + status)
                └── ErrorToast.tsx        (Error notification)
```

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Node.js 20+](https://nodejs.org/) (for React frontend)
- Windows 10/11 (WPF + WebView2)
- WebView2 Runtime (pre-installed on Windows 11; [download for Windows 10](https://developer.microsoft.com/en-us/microsoft-edge/webview2/))

## How to Run

### 1. Start the React dev server

```bash
cd src/Frontend
npm install
npm run dev
```

This starts Vite on `http://localhost:5173` with proxy to `:5123`.

### 2. Start the .NET backend (in a second terminal)

```bash
cd src/Backend
dotnet run
```

This launches the WPF window with WebView2 pointing to the Vite dev server,
and starts the embedded Kestrel API on `http://localhost:5123`.

### First Run Note

On the first conversion, PuppeteerSharp downloads Chromium (~200MB).
Subsequent conversions use the cached binary.

## Production Build

```bash
# Build React for production
cd src/Frontend
npm run build

# Copy dist/ to be served by Kestrel (or embed as resources)
# Then set UseProductionBuild = true in MainWindow.xaml.cs

# Publish .NET app
cd src/Backend
dotnet publish -c Release -r win-x64 --self-contained
```

## Key Design Decisions

| Decision | Rationale |
|---|---|
| **PuppeteerSharp over HtmlRenderer.PdfSharp** | Full CSS3/HTML5 support; accurate rendering of complex EPUB layouts |
| **VersOne.Epub** | Modern, maintained .NET EPUB reader with spine-order extraction |
| **SSE over WebSockets** | Simpler protocol for one-way server→client progress; native browser EventSource API |
| **Base64 image embedding** | Eliminates need for temp file server; images render correctly in Chromium |
| **In-memory job store** | Single-user desktop app; no persistence needed across restarts |
| **Background Kestrel in WPF** | Single-process deployment; API starts before UI loads |

## Known Limitations & Extension Points

- **MOBI/AZW3 support**: Add [Calibre CLI](https://calibre-ebook.com/) as a preprocessing step to convert MOBI → EPUB before the pipeline
- **DRM-protected files**: DRM removal is legally complex; the app rejects DRM-protected EPUBs with a clear error
- **Very large EPUBs (500MB+)**: Base64 image embedding may cause high memory usage; consider streaming images from temp files instead
- **Custom pagination**: PuppeteerSharp's PDF output uses Chromium's print layout; for fine-grained page control, consider a dedicated PDF library
- **Font embedding**: System fonts are used by default; add `@font-face` injection for consistent cross-machine rendering
- **Batch conversion**: Add a queue UI and modify the job manager to process multiple files sequentially or in parallel
- **macOS/Linux**: Replace WPF with Avalonia UI or run the React+Kestrel combo as a standalone web app
