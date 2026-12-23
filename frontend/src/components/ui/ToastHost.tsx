import { X, CheckCircle2, AlertTriangle, AlertCircle, Info } from 'lucide-react';
import { useToastStore } from '../../stores/toastStore';

export function ToastHost() {
  const { toasts, dismiss } = useToastStore();

  if (toasts.length === 0) return null;

  return (
    <div className="fixed bottom-4 right-4 z-50 flex flex-col gap-2 max-w-sm w-full px-4 sm:px-0">
      {toasts.map((t) => {
        const style =
          t.variant === 'error'
            ? 'border-red-200 bg-white text-red-700'
            : t.variant === 'warning'
              ? 'border-amber-200 bg-white text-amber-800'
              : t.variant === 'info'
                ? 'border-blue-200 bg-white text-blue-700'
                : 'border-emerald-200 bg-white text-emerald-700';

        const Icon =
          t.variant === 'error'
            ? AlertCircle
            : t.variant === 'warning'
              ? AlertTriangle
              : t.variant === 'info'
                ? Info
                : CheckCircle2;

        return (
          <div
            key={t.id}
            role="status"
            className={`flex items-start gap-2.5 px-3.5 py-2.5 rounded-xl border shadow-lg text-xs font-medium ${style}`}
          >
            <Icon className="w-4 h-4 shrink-0 mt-0.5" />
            <span className="flex-1 leading-relaxed">{t.message}</span>
            <button onClick={() => dismiss(t.id)} className="opacity-60 hover:opacity-100" aria-label="Dismiss">
              <X className="w-3.5 h-3.5" />
            </button>
          </div>
        );
      })}
    </div>
  );
}
