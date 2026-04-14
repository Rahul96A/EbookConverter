import type { ConversionState } from "../types";

interface ProgressDisplayProps {
  state: ConversionState;
  onReset: () => void;
}

/**
 * Shows conversion progress: file info, animated progress bar,
 * status message, and a reset button when complete or errored.
 */
export function ProgressDisplay({ state, onReset }: ProgressDisplayProps) {
  const isTerminal = state.status === "done" || state.status === "error";
  const isDone = state.status === "done";
  const isError = state.status === "error";

  const formatSize = (bytes: number) => {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  };

  return (
    <div className="space-y-6">
      {/* File info */}
      {state.file && (
        <div className="flex items-center gap-3 p-3 bg-slate-50 rounded-lg">
          <div className="flex-shrink-0 w-10 h-10 bg-blue-100 rounded-lg flex items-center justify-center">
            <svg
              className="w-5 h-5 text-blue-600"
              fill="none"
              viewBox="0 0 24 24"
              stroke="currentColor"
              strokeWidth={2}
            >
              <path
                strokeLinecap="round"
                strokeLinejoin="round"
                d="M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m2.25 0H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z"
              />
            </svg>
          </div>
          <div className="min-w-0 flex-1">
            <p className="text-sm font-medium text-slate-700 truncate">
              {state.file.name}
            </p>
            <p className="text-xs text-slate-400">
              {formatSize(state.file.size)}
            </p>
          </div>
        </div>
      )}

      {/* Progress bar */}
      <div>
        <div className="flex justify-between items-center mb-2">
          <span className="text-sm font-medium text-slate-600">
            {statusLabel(state.status)}
          </span>
          <span className="text-sm tabular-nums text-slate-500">
            {state.percent}%
          </span>
        </div>
        <div className="w-full bg-slate-100 rounded-full h-2.5 overflow-hidden">
          <div
            className={`h-full rounded-full transition-all duration-300 ease-out ${
              isError
                ? "bg-red-500"
                : isDone
                  ? "bg-green-500"
                  : "bg-blue-500"
            }`}
            style={{ width: `${state.percent}%` }}
            role="progressbar"
            aria-valuenow={state.percent}
            aria-valuemin={0}
            aria-valuemax={100}
          />
        </div>
      </div>

      {/* Status message */}
      <p
        className={`text-sm text-center ${
          isError ? "text-red-600" : "text-slate-500"
        }`}
      >
        {state.message}
      </p>

      {/* Done / Error actions */}
      {isDone && (
        <div className="text-center space-y-3">
          <div className="flex items-center justify-center gap-2 text-green-600">
            <svg
              className="w-5 h-5"
              fill="none"
              viewBox="0 0 24 24"
              stroke="currentColor"
              strokeWidth={2}
            >
              <path
                strokeLinecap="round"
                strokeLinejoin="round"
                d="M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z"
              />
            </svg>
            <span className="text-sm font-medium">
              PDF downloaded successfully!
            </span>
          </div>
          <button
            onClick={onReset}
            className="px-4 py-2 text-sm font-medium text-blue-600 bg-blue-50 hover:bg-blue-100 rounded-lg transition-colors"
          >
            Convert another file
          </button>
        </div>
      )}

      {isError && (
        <div className="text-center">
          <button
            onClick={onReset}
            className="px-4 py-2 text-sm font-medium text-red-600 bg-red-50 hover:bg-red-100 rounded-lg transition-colors"
          >
            Try again
          </button>
        </div>
      )}

      {/* Spinner for in-progress states */}
      {!isTerminal && (
        <div className="flex justify-center">
          <div className="w-6 h-6 border-2 border-blue-500 border-t-transparent rounded-full animate-spin" />
        </div>
      )}
    </div>
  );
}

function statusLabel(status: string): string {
  switch (status) {
    case "uploading":
      return "Uploading";
    case "queued":
      return "Queued";
    case "parsing":
      return "Parsing EPUB";
    case "rendering":
      return "Rendering PDF";
    case "done":
      return "Complete";
    case "error":
      return "Error";
    default:
      return "Processing";
  }
}
