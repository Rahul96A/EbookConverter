import { useCallback, useRef, useState } from "react";
import type { ConversionState, ConvertResponse, ProgressEvent } from "../types";

const initialState: ConversionState = {
  file: null,
  jobId: null,
  status: "idle",
  percent: 0,
  message: "",
  error: null,
};

/**
 * Core hook managing the full upload → SSE progress → download lifecycle.
 *
 * Flow:
 *   1. Upload file via POST /api/convert (multipart/form-data)
 *   2. Open SSE stream on /api/progress/{jobId}
 *   3. When status === "done", auto-trigger PDF download
 *   4. Clean up EventSource on unmount or reset
 */
export function useConversion() {
  const [state, setState] = useState<ConversionState>(initialState);
  const eventSourceRef = useRef<EventSource | null>(null);

  const reset = useCallback(() => {
    eventSourceRef.current?.close();
    eventSourceRef.current = null;
    setState(initialState);
  }, []);

  const startConversion = useCallback(async (file: File) => {
    // Clean up any previous SSE connection
    eventSourceRef.current?.close();

    setState({
      file,
      jobId: null,
      status: "uploading",
      percent: 0,
      message: "Uploading...",
      error: null,
    });

    try {
      // Step 1: Upload the file
      const formData = new FormData();
      formData.append("file", file);

      const res = await fetch("/api/convert", {
        method: "POST",
        body: formData,
      });

      if (!res.ok) {
        const err = await res.json().catch(() => ({ error: "Upload failed" }));
        setState((s) => ({
          ...s,
          status: "error",
          error: err.error || `Server error: ${res.status}`,
          message: "Upload failed",
        }));
        return;
      }

      const data: ConvertResponse = await res.json();

      setState((s) => ({
        ...s,
        jobId: data.jobId,
        status: "queued",
        message: "Processing...",
      }));

      // Step 2: Open SSE stream for progress
      const es = new EventSource(`/api/progress/${data.jobId}`);
      eventSourceRef.current = es;

      es.onmessage = (event) => {
        const progress: ProgressEvent = JSON.parse(event.data);

        setState((s) => ({
          ...s,
          percent: progress.percent,
          status: progress.status,
          message: progress.message,
          error: progress.error,
        }));

        // Step 3: Auto-download when done
        if (progress.status === "done") {
          es.close();
          eventSourceRef.current = null;
          triggerDownload(data.jobId);
        }

        if (progress.status === "error") {
          es.close();
          eventSourceRef.current = null;
        }
      };

      es.onerror = () => {
        es.close();
        eventSourceRef.current = null;
        setState((s) => ({
          ...s,
          status: "error",
          error: "Lost connection to server",
          message: "Connection error",
        }));
      };
    } catch (err) {
      setState((s) => ({
        ...s,
        status: "error",
        error: err instanceof Error ? err.message : "Unknown error",
        message: "Failed",
      }));
    }
  }, []);

  return { state, startConversion, reset };
}

/** Triggers a browser download by creating a temporary <a> element. */
function triggerDownload(jobId: string) {
  const a = document.createElement("a");
  a.href = `/api/download/${jobId}`;
  a.download = "";
  document.body.appendChild(a);
  a.click();
  document.body.removeChild(a);
}
