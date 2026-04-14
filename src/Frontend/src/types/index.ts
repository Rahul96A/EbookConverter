export type JobStatus =
  | "uploading"
  | "queued"
  | "parsing"
  | "rendering"
  | "done"
  | "error";

export interface ConvertResponse {
  jobId: string;
  fileName: string;
  fileSize: number;
}

export interface ProgressEvent {
  percent: number;
  status: JobStatus;
  message: string;
  error: string | null;
}

export interface ConversionState {
  file: File | null;
  jobId: string | null;
  status: JobStatus | "idle";
  percent: number;
  message: string;
  error: string | null;
}
