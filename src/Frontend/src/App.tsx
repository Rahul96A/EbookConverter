import { useConversion } from "./hooks/useConversion";
import { FileUpload } from "./components/FileUpload";
import { ProgressDisplay } from "./components/ProgressDisplay";
import { ErrorToast } from "./components/ErrorToast";

export default function App() {
  const { state, startConversion, reset } = useConversion();

  return (
    <div className="min-h-screen bg-gradient-to-br from-slate-50 to-slate-100 flex items-center justify-center p-6">
      <div className="w-full max-w-lg">
        {/* Header */}
        <div className="text-center mb-8">
          <h1 className="text-3xl font-bold text-slate-800 tracking-tight">
            Ebook to PDF
          </h1>
          <p className="text-slate-500 mt-2">
            Drop an EPUB file to convert it to PDF
          </p>
        </div>

        {/* Main card */}
        <div className="bg-white rounded-2xl shadow-lg shadow-slate-200/50 border border-slate-200 p-8">
          {state.status === "idle" ? (
            <FileUpload onFileSelected={startConversion} />
          ) : (
            <ProgressDisplay state={state} onReset={reset} />
          )}
        </div>

        {/* Error toast */}
        {state.error && (
          <ErrorToast message={state.error} onDismiss={reset} />
        )}

        {/* Footer */}
        <p className="text-center text-xs text-slate-400 mt-6">
          Converts EPUB to PDF locally using headless Chromium.
          No data leaves your machine.
        </p>
      </div>
    </div>
  );
}
