import { useCallback, useEffect, useState } from 'react';
import { useDropzone, type FileRejection } from 'react-dropzone';
import { UploadCloud, X, AlertCircle } from 'lucide-react';
import { formatBytes } from '../../../lib/formatters';

const MAX_BYTES = 5 * 1024 * 1024; // 5 MB

interface Props {
  files: File[];
  onChange: (files: File[]) => void;
  uploading?: boolean;
  progress?: number;
  maxFiles?: number;
}

export function ImageUploader({ files, onChange, uploading = false, progress = 0, maxFiles = 10 }: Props) {
  const [rejectionMessage, setRejectionMessage] = useState<string | null>(null);
  const [previews, setPreviews] = useState<string[]>([]);

  useEffect(() => {
    const urls = files.map((file) => URL.createObjectURL(file));
    setPreviews(urls);
    return () => {
      urls.forEach((url) => URL.revokeObjectURL(url));
    };
  }, [files]);

  const onDrop = useCallback(
    (accepted: File[], rejected: FileRejection[]) => {
      if (rejected.length > 0) {
        const first = rejected[0];
        const reason = first.errors[0]?.message ?? 'Invalid file';
        setRejectionMessage(`${first.file.name}: ${reason} (JPEG/PNG/WebP, max 5 MB).`);
      } else {
        setRejectionMessage(null);
      }

      if (accepted.length > 0) {
        onChange([...files, ...accepted].slice(0, maxFiles));
      }
    },
    [files, maxFiles, onChange]
  );

  const { getRootProps, getInputProps, isDragActive } = useDropzone({
    onDrop,
    accept: { 'image/jpeg': ['.jpg', '.jpeg'], 'image/png': ['.png'], 'image/webp': ['.webp'] },
    maxSize: MAX_BYTES,
    maxFiles,
    disabled: uploading,
  });

  const removeAt = (idx: number) => {
    onChange(files.filter((_, i) => i !== idx));
  };

  return (
    <div className="space-y-3">
      <div
        {...getRootProps()}
        className={`border-2 border-dashed rounded-xl p-6 text-center cursor-pointer transition ${
          isDragActive
            ? 'border-stone-900 bg-stone-100'
            : 'border-stone-300 bg-stone-50/60 hover:border-stone-500'
        } ${uploading ? 'opacity-60 pointer-events-none' : ''}`}
      >
        <input {...getInputProps()} />
        <UploadCloud className="w-7 h-7 text-stone-400 mx-auto mb-2" />
        <p className="text-xs font-medium text-stone-800">
          {isDragActive ? 'Drop product images here...' : 'Drag & drop product images, or click to browse'}
        </p>
        <p className="text-xs text-stone-500 mt-1">JPEG, PNG, or WebP · Max 5 MB per image · Up to {maxFiles} files</p>
      </div>

      {rejectionMessage && (
        <div className="flex items-center gap-2 p-2.5 rounded-lg bg-red-50 border border-red-200 text-xs text-red-700">
          <AlertCircle className="w-4 h-4 shrink-0" />
          <span>{rejectionMessage}</span>
        </div>
      )}

      {uploading && (
        <div className="space-y-1">
          <div className="flex justify-between text-xs text-stone-600">
            <span>Uploading images...</span>
            <span className="font-mono">{progress}%</span>
          </div>
          <div className="h-2 rounded-full bg-stone-200 overflow-hidden">
            <div className="h-full bg-stone-900 transition-all" style={{ width: `${progress}%` }} />
          </div>
        </div>
      )}

      {files.length > 0 && (
        <div className="grid grid-cols-2 sm:grid-cols-4 gap-2.5">
          {files.map((file, idx) => (
            <div key={`${file.name}-${idx}`} className="relative group rounded-lg border border-stone-200 bg-white p-2 space-y-1.5">
              <div className="aspect-square rounded-md overflow-hidden bg-stone-100">
                {previews[idx] && (
                  <img
                    src={previews[idx]}
                    alt={file.name}
                    loading="lazy"
                    className="w-full h-full object-cover"
                  />
                )}
              </div>
              <div className="text-xs truncate font-medium text-stone-800">{file.name}</div>
              <div className="text-[11px] text-stone-500">{formatBytes(file.size)}</div>
              <button
                type="button"
                onClick={() => removeAt(idx)}
                className="absolute top-1.5 right-1.5 p-1 rounded-full bg-stone-900/80 text-white hover:bg-red-600"
                aria-label="Remove image"
              >
                <X className="w-3 h-3" />
              </button>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
