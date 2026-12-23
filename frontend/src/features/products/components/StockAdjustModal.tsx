import { useState } from 'react';
import { X } from 'lucide-react';
import type { ProductVariantDto } from '../schemas/productSchemas';
import { useAdjustStock } from '../hooks/useProducts';
import { useToastStore } from '../../../stores/toastStore';
import { ApiError } from '../../../lib/apiError';

interface Props {
  productId: string;
  variant: ProductVariantDto;
  onClose: () => void;
}

export function StockAdjustModal({ productId, variant, onClose }: Props) {
  const [mode, setMode] = useState<'delta' | 'set'>('delta');
  const [value, setValue] = useState<number>(5);
  const adjustMutation = useAdjustStock(productId);
  const pushToast = useToastStore((s) => s.push);

  const resultingStock = mode === 'delta' ? variant.stockQuantity + value : value;
  const isInvalid = Number.isNaN(resultingStock) || resultingStock < 0;

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (isInvalid) return;

    try {
      const updated = await adjustMutation.mutateAsync({
        variantId: variant.id,
        delta: mode === 'delta' ? value : undefined,
        setQuantity: mode === 'set' ? value : undefined,
        rowVersion: variant.rowVersion,
      });
      pushToast(`Stock for ${updated.sku} updated to ${updated.stockQuantity} units.`, 'success');
      onClose();
    } catch (err) {
      const apiErr = err instanceof ApiError ? err : null;
      pushToast(apiErr?.message ?? 'Failed to update stock.', 'error');
    }
  };

  return (
    <div className="fixed inset-0 z-50 bg-black/40 flex items-center justify-center p-4">
      <form
        onSubmit={handleSubmit}
        className="bg-white border border-stone-200 rounded-2xl max-w-sm w-full p-5 space-y-4 shadow-xl"
      >
        <div className="flex items-start justify-between gap-2">
          <div>
            <h3 className="text-sm font-semibold text-stone-900">Adjust Inventory Stock</h3>
            <p className="text-xs font-mono text-stone-500 mt-0.5">
              {variant.sku} · {variant.size} / {variant.color}
            </p>
          </div>
          <button type="button" onClick={onClose} className="text-stone-400 hover:text-stone-700" aria-label="Close">
            <X className="w-4 h-4" />
          </button>
        </div>

        <div className="p-3 rounded-xl bg-stone-50 border border-stone-200 flex items-center justify-between text-xs">
          <span className="text-stone-500">Current Stock</span>
          <span className="font-mono font-semibold text-sm text-stone-900">{variant.stockQuantity} units</span>
        </div>

        <div className="grid grid-cols-2 gap-2 text-xs">
          <button
            type="button"
            onClick={() => {
              setMode('delta');
              setValue(5);
            }}
            className={`py-2 rounded-lg border font-medium ${
              mode === 'delta'
                ? 'border-stone-900 bg-stone-900 text-white'
                : 'border-stone-200 text-stone-700 hover:bg-stone-50'
            }`}
          >
            Add / Subtract (+/-)
          </button>
          <button
            type="button"
            onClick={() => {
              setMode('set');
              setValue(variant.stockQuantity);
            }}
            className={`py-2 rounded-lg border font-medium ${
              mode === 'set'
                ? 'border-stone-900 bg-stone-900 text-white'
                : 'border-stone-200 text-stone-700 hover:bg-stone-50'
            }`}
          >
            Set Exact Quantity
          </button>
        </div>

        <div className="space-y-1.5 text-xs">
          <label className="block font-medium text-stone-700">
            {mode === 'delta' ? 'Change Amount (negative to deduct)' : 'New Stock Quantity'}
          </label>
          <input
            type="number"
            value={Number.isNaN(value) ? '' : value}
            onChange={(e) => setValue(parseInt(e.target.value, 10))}
            className="w-full px-3 py-2 rounded-lg border border-stone-300 font-mono"
            required
          />
          <p className={isInvalid ? 'text-red-600 font-medium' : 'text-stone-500'}>
            {isInvalid
              ? 'Resulting stock cannot be negative.'
              : `Resulting stock: ${resultingStock} units (protected by optimistic concurrency).`}
          </p>
        </div>

        <div className="flex justify-end gap-2 pt-2">
          <button
            type="button"
            onClick={onClose}
            className="px-3.5 py-2 rounded-lg text-xs border border-stone-200 hover:bg-stone-50"
          >
            Cancel
          </button>
          <button
            type="submit"
            disabled={isInvalid || adjustMutation.isPending}
            className="px-4 py-2 rounded-lg text-xs font-medium bg-stone-900 text-white hover:bg-stone-800 disabled:opacity-40"
          >
            {adjustMutation.isPending ? 'Updating...' : 'Confirm Update'}
          </button>
        </div>
      </form>
    </div>
  );
}
