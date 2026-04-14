import { useCallback, useRef, useState } from "react";

interface FileUploadProps {
  onFileSelected: (file: File) => void;
}

/**
 * Drag-and-drop + click-to-browse file upload component.
 * Only accepts .epub files. Shows visual feedback on drag-over.
 */
export function FileUpload({ onFileSelected }: FileUploadProps) {
  const [isDragging, setIsDragging] = useState(false);
  const inputRef = useRef<HTMLInputElement>(null);

  const handleFile = useCallback(
    (file: File) => {
      if (!file.name.toLowerCase().endsWith(".epub")) {
        alert("Please select an .epub file.");
        return;
      }
      onFileSelected(file);
    },
    [onFileSelected],
  );

  const handleDrop = useCallback(
    (e: React.DragEvent) => {
      e.preventDefault();
      setIsDragging(false);
      const file = e.dataTransfer.files[0];
      if (file) handleFile(file);
    },
    [handleFile],
  );

  const handleDragOver = useCallback((e: React.DragEvent) => {
    e.preventDefault();
    setIsDragging(true);
  }, []);

  const handleDragLeave = useCallback((e: React.DragEvent) => {
    e.preventDefault();
    setIsDragging(false);
  }, []);

  const handleInputChange = useCallback(
    (e: React.ChangeEvent<HTMLInputElement>) => {
      const file = e.target.files?.[0];
      if (file) handleFile(file);
    },
    [handleFile],
  );

  return (
    <div
      onDrop={handleDrop}
      onDragOver={handleDragOver}
      onDragLeave={handleDragLeave}
      onClick={() => inputRef.current?.click()}
      role="button"
      tabIndex={0}
      onKeyDown={(e) => {
        if (e.key === "Enter" || e.key === " ") inputRef.current?.click();
      }}
      aria-label="Upload EPUB file"
      className={`
        relative flex flex-col items-center justify-center
        border-2 border-dashed rounded-xl p-12 cursor-pointer
        transition-all duration-200 ease-out
        ${
          isDragging
            ? "border-blue-500 bg-blue-50 scale-[1.02]"
            : "border-slate-300 hover:border-blue-400 hover:bg-slate-50"
        }
      `}
    >
      {/* Book icon */}
      <svg
        className={`w-12 h-12 mb-4 transition-colors ${
          isDragging ? "text-blue-500" : "text-slate-400"
        }`}
        fill="none"
        viewBox="0 0 24 24"
        stroke="currentColor"
        strokeWidth={1.5}
      >
        <path
          strokeLinecap="round"
          strokeLinejoin="round"
          d="M12 6.042A8.967 8.967 0 0 0 6 3.75c-1.052 0-2.062.18-3 .512v14.25A8.987 8.987 0 0 1 6 18c2.305 0 4.408.867 6 2.292m0-14.25a8.966 8.966 0 0 1 6-2.292c1.052 0 2.062.18 3 .512v14.25A8.987 8.987 0 0 0 18 18a8.967 8.967 0 0 0-6 2.292m0-14.25v14.25"
        />
      </svg>

      <p className="text-sm font-medium text-slate-700">
        {isDragging ? "Drop your EPUB here" : "Drag & drop an EPUB file"}
      </p>
      <p className="text-xs text-slate-400 mt-1">or click to browse</p>

      <input
        ref={inputRef}
        type="file"
        accept=".epub"
        onChange={handleInputChange}
        className="hidden"
        aria-hidden="true"
      />
    </div>
  );
}
