import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { ArrowLeft, Pencil, Trash2, Package, Star, UploadCloud } from 'lucide-react';
import {
  useDeleteProduct,
  useDeleteProductImage,
  useProduct,
  useSetPrimaryImage,
  useUpdateProductStatus,
  useUploadProductImages,
} from '../hooks/useProducts';
import type { ProductStatus, ProductVariantDto } from '../schemas/productSchemas';
import { StockAdjustModal } from '../components/StockAdjustModal';
import { ImageUploader } from '../components/ImageUploader';
import { StatusBadge } from '../../../components/ui/Badge';
import { PageSkeleton } from '../../../components/ui/Skeleton';
import { usePermissions } from '../../../stores/authStore';
import { useToastStore } from '../../../stores/toastStore';
import { formatBytes, formatDateTime, formatMoney, resolveAssetUrl } from '../../../lib/formatters';
import { ApiError } from '../../../lib/apiError';

export default function ProductDetailPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { canWrite, canAdmin } = usePermissions();
  const pushToast = useToastStore((s) => s.push);

  const { data: product, isLoading, isError, error, refetch } = useProduct(id);
  const statusMutation = useUpdateProductStatus(id ?? '');
  const deleteProductMutation = useDeleteProduct();
  const uploadMutation = useUploadProductImages(id ?? '');
  const primaryMutation = useSetPrimaryImage(id ?? '');
  const deleteImageMutation = useDeleteProductImage(id ?? '');

  const [activeImageIdx, setActiveImageIdx] = useState(0);
  const [stockTarget, setStockTarget] = useState<ProductVariantDto | null>(null);
  const [showUploadBox, setShowUploadBox] = useState(false);
  const [queuedFiles, setQueuedFiles] = useState<File[]>([]);
  const [uploadProgress, setUploadProgress] = useState(0);

  if (isLoading) return <PageSkeleton />;

  if (isError || !product) {
    return (
      <div className="p-10 bg-white border border-stone-200 rounded-xl text-center space-y-3">
        <p className="text-sm font-semibold text-red-700">Product not found or failed to load</p>
        <p className="text-xs text-stone-500">{(error as Error)?.message}</p>
        <div className="flex justify-center gap-2">
          <Link to="/products" className="px-3.5 py-2 rounded-lg text-xs border border-stone-200">
            Back to Products
          </Link>
          <button onClick={() => refetch()} className="px-3.5 py-2 rounded-lg text-xs bg-stone-900 text-white">
            Retry
          </button>
        </div>
      </div>
    );
  }

  const activeImage = product.images[activeImageIdx] ?? product.images[0] ?? null;
  const totalStock = product.variants.reduce((sum, v) => sum + v.stockQuantity, 0);

  const handleStatusChange = async (nextStatus: ProductStatus) => {
    try {
      await statusMutation.mutateAsync({ status: nextStatus, rowVersion: product.rowVersion });
      pushToast(`Status changed to ${nextStatus}.`, 'success');
    } catch (err) {
      pushToast(err instanceof ApiError ? err.message : 'Failed to change status.', 'error');
    }
  };

  const handleDeleteProduct = async () => {
    if (!window.confirm(`Soft-delete "${product.name}"?`)) return;
    try {
      await deleteProductMutation.mutateAsync(product.id);
      pushToast(`Deleted "${product.name}".`, 'success');
      navigate('/products');
    } catch (err) {
      pushToast(err instanceof ApiError ? err.message : 'Failed to delete product.', 'error');
    }
  };

  const handleUploadSubmit = async () => {
    if (queuedFiles.length === 0) return;
    try {
      await uploadMutation.mutateAsync({ files: queuedFiles, onProgress: setUploadProgress });
      pushToast(`Uploaded ${queuedFiles.length} image(s).`, 'success');
      setQueuedFiles([]);
      setUploadProgress(0);
      setShowUploadBox(false);
    } catch (err) {
      pushToast(err instanceof ApiError ? err.message : 'Image upload failed.', 'error');
    }
  };

  const handleSetPrimary = async (imageId: string) => {
    try {
      await primaryMutation.mutateAsync(imageId);
      setActiveImageIdx(0);
      pushToast('Updated primary product image.', 'success');
    } catch (err) {
      pushToast(err instanceof ApiError ? err.message : 'Failed to set primary image.', 'error');
    }
  };

  const handleDeleteImage = async (imageId: string) => {
    if (!window.confirm('Delete this image permanently?')) return;
    try {
      await deleteImageMutation.mutateAsync(imageId);
      setActiveImageIdx(0);
      pushToast('Image deleted.', 'success');
    } catch (err) {
      pushToast(err instanceof ApiError ? err.message : 'Failed to delete image.', 'error');
    }
  };

  return (
    <div className="space-y-5">
      {/* Top Action Bar */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-2 text-xs">
          <Link to="/products" className="inline-flex items-center gap-1 text-stone-500 hover:text-stone-900">
            <ArrowLeft className="w-3.5 h-3.5" />
            Products
          </Link>
          <span className="text-stone-300">/</span>
          <span className="font-medium text-stone-900 truncate max-w-[260px]">{product.name}</span>
        </div>

        <div className="flex flex-wrap items-center gap-2 text-xs">
          <span className="font-mono px-2.5 py-1 rounded-md bg-stone-100 text-stone-600 border border-stone-200">
            ETag: W/&quot;v{product.rowVersion}&quot;
          </span>
          {canWrite && (
            <Link
              to={`/products/${product.id}/edit`}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-stone-900 text-white font-medium hover:bg-stone-800"
            >
              <Pencil className="w-3.5 h-3.5" />
              Edit Product
            </Link>
          )}
          {canAdmin && (
            <button
              onClick={handleDeleteProduct}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg border border-red-200 text-red-600 hover:bg-red-50 font-medium"
            >
              <Trash2 className="w-3.5 h-3.5" />
              Soft Delete
            </button>
          )}
        </div>
      </div>

      {/* Gallery + Details Grid */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-5">
        {/* Image Gallery */}
        <div className="lg:col-span-5 bg-white border border-stone-200 rounded-xl p-4 space-y-3">
          <div className="aspect-[4/3] rounded-lg bg-stone-100 border border-stone-200 overflow-hidden flex items-center justify-center relative">
            {activeImage ? (
              <>
                <img
                  src={resolveAssetUrl(activeImage.url) ?? ''}
                  alt={activeImage.altText ?? product.name}
                  className="w-full h-full object-cover"
                />
                {activeImage.isPrimary && (
                  <span className="absolute top-2.5 left-2.5 px-2 py-0.5 rounded-md text-xs font-semibold bg-stone-900/80 text-white">
                    Primary
                  </span>
                )}
              </>
            ) : (
              <div className="text-center space-y-1 text-stone-400">
                <Package className="w-10 h-10 mx-auto" />
                <p className="text-xs">No product images yet</p>
              </div>
            )}
          </div>

          <div className="flex items-center gap-2 overflow-x-auto pb-1">
            {product.images.map((img, idx) => (
              <button
                key={img.id}
                onClick={() => setActiveImageIdx(idx)}
                className={`w-16 h-16 rounded-lg overflow-hidden border-2 shrink-0 ${
                  idx === activeImageIdx ? 'border-stone-900' : 'border-stone-200'
                }`}
              >
                <img
                  src={resolveAssetUrl(img.url) ?? ''}
                  alt={img.fileName}
                  loading="lazy"
                  className="w-full h-full object-cover"
                />
              </button>
            ))}
            {canWrite && (
              <button
                onClick={() => setShowUploadBox((v) => !v)}
                className="w-16 h-16 rounded-lg border border-dashed border-stone-300 hover:border-stone-900 flex flex-col items-center justify-center shrink-0 text-[11px] text-stone-500 hover:text-stone-900"
              >
                <UploadCloud className="w-4 h-4 mb-0.5" />
                Upload
              </button>
            )}
          </div>

          {activeImage && canWrite && (
            <div className="flex items-center justify-between pt-2 border-t border-stone-100 text-xs">
              <span className="font-mono text-stone-500 truncate">
                {activeImage.fileName} ({formatBytes(activeImage.sizeBytes)})
              </span>
              <div className="flex items-center gap-2.5 shrink-0">
                {!activeImage.isPrimary && (
                  <button
                    onClick={() => handleSetPrimary(activeImage.id)}
                    className="inline-flex items-center gap-1 text-stone-700 hover:text-stone-900 font-medium"
                  >
                    <Star className="w-3.5 h-3.5" />
                    Set Primary
                  </button>
                )}
                {canAdmin && (
                  <button
                    onClick={() => handleDeleteImage(activeImage.id)}
                    className="text-red-600 hover:underline font-medium"
                  >
                    Delete
                  </button>
                )}
              </div>
            </div>
          )}

          {showUploadBox && canWrite && (
            <div className="pt-3 border-t border-stone-200 space-y-3">
              <ImageUploader
                files={queuedFiles}
                onChange={setQueuedFiles}
                uploading={uploadMutation.isPending}
                progress={uploadProgress}
              />
              {queuedFiles.length > 0 && (
                <div className="flex justify-end gap-2">
                  <button
                    onClick={() => setQueuedFiles([])}
                    className="px-3 py-1.5 rounded-lg text-xs border border-stone-200"
                  >
                    Clear
                  </button>
                  <button
                    onClick={handleUploadSubmit}
                    disabled={uploadMutation.isPending}
                    className="px-3.5 py-1.5 rounded-lg text-xs font-medium bg-stone-900 text-white disabled:opacity-50"
                  >
                    Upload {queuedFiles.length} File{queuedFiles.length > 1 ? 's' : ''}
                  </button>
                </div>
              )}
            </div>
          )}
        </div>

        {/* Product Info & JSONB Attributes */}
        <div className="lg:col-span-7 space-y-4">
          <div className="bg-white border border-stone-200 rounded-xl p-5 space-y-4">
            <div className="flex flex-wrap items-start justify-between gap-2">
              <div>
                <div className="text-xs uppercase tracking-wider text-stone-500 font-medium">
                  {product.brand} · {product.categoryName}
                </div>
                <h1 className="text-xl font-semibold text-stone-900 mt-0.5">{product.name}</h1>
                <div className="text-xs font-mono text-stone-400 mt-0.5">/{product.slug}</div>
              </div>
              <div className="text-right">
                <div className="text-xl font-semibold font-mono tabular-nums text-stone-900">
                  {formatMoney(product.basePrice, product.currency)}
                </div>
                <div className="mt-1">
                  <StatusBadge status={product.status} />
                </div>
              </div>
            </div>

            {product.description && (
              <p className="text-xs leading-relaxed text-stone-600">{product.description}</p>
            )}

            <div className="flex flex-wrap items-center justify-between gap-2 pt-3 border-t border-stone-100 text-xs text-stone-500">
              <div>
                Audit: {product.createdByEmail ? `Created by ${product.createdByEmail} · ` : ''}
                Updated {formatDateTime(product.updatedAt)}
              </div>
              {canWrite && (
                <div className="flex items-center gap-1.5">
                  <span>Status:</span>
                  <select
                    value={product.status}
                    disabled={statusMutation.isPending}
                    onChange={(e) => handleStatusChange(e.target.value as ProductStatus)}
                    className="px-2 py-1 rounded-md border border-stone-200 bg-white text-stone-800"
                  >
                    <option value="Draft">Draft</option>
                    <option value="Active">Active</option>
                    <option value="Archived">Archived</option>
                  </select>
                </div>
              )}
            </div>
          </div>

          {/* JSONB Attributes */}
          <div className="bg-white border border-stone-200 rounded-xl p-5 space-y-3">
            <div className="flex items-center justify-between">
              <h2 className="text-sm font-semibold text-stone-900">Product Attributes</h2>
              <span className="text-xs font-mono px-2 py-0.5 rounded bg-stone-100 text-stone-500">
                PostgreSQL JSONB · GIN Indexed
              </span>
            </div>
            {Object.keys(product.attributes).length === 0 ? (
              <p className="text-xs text-stone-400">No custom attributes recorded for this product.</p>
            ) : (
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
                {Object.entries(product.attributes).map(([key, value]) => (
                  <div key={key} className="p-3 rounded-lg bg-stone-50 border border-stone-200">
                    <div className="text-xs font-mono text-stone-500">{key}</div>
                    <div className="text-xs font-medium text-stone-900 mt-0.5">{value}</div>
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>
      </div>

      {/* Variants & Stock */}
      <div className="bg-white border border-stone-200 rounded-xl overflow-hidden">
        <div className="flex flex-wrap items-center justify-between gap-2 px-5 py-3.5 border-b border-stone-200">
          <div>
            <h2 className="text-sm font-semibold text-stone-900">Variants &amp; Inventory</h2>
            <p className="text-xs text-stone-500">
              Atomic inventory adjustments protected by PostgreSQL CHECK constraints and optimistic concurrency.
            </p>
          </div>
          <span className="text-xs font-semibold tabular-nums text-stone-800">Total: {totalStock} units</span>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-left border-collapse min-w-[600px] text-xs">
            <thead>
              <tr className="border-b border-stone-200 bg-stone-50/70 text-stone-500">
                <th className="py-2.5 px-5 font-medium">SKU</th>
                <th className="py-2.5 px-4 font-medium">Size</th>
                <th className="py-2.5 px-4 font-medium">Color</th>
                <th className="py-2.5 px-4 font-medium">Price</th>
                <th className="py-2.5 px-4 font-medium">Stock</th>
                <th className="py-2.5 px-5 font-medium text-right">Inventory</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-stone-100">
              {product.variants.map((v) => (
                <tr key={v.id}>
                  <td className="py-3 px-5 font-mono font-medium text-stone-900">{v.sku}</td>
                  <td className="py-3 px-4">
                    <span className="px-2 py-0.5 rounded bg-stone-100 font-medium text-stone-800">{v.size}</span>
                  </td>
                  <td className="py-3 px-4">
                    <span className="inline-flex items-center gap-2 text-stone-800">
                      {v.colorHex && (
                        <span
                          className="w-3.5 h-3.5 rounded-full border border-stone-300"
                          style={{ backgroundColor: v.colorHex }}
                        />
                      )}
                      {v.color}
                    </span>
                  </td>
                  <td className="py-3 px-4 font-mono tabular-nums text-stone-900">
                    {formatMoney(v.price, product.currency)}
                  </td>
                  <td
                    className={`py-3 px-4 font-mono tabular-nums font-semibold ${
                      v.stockQuantity === 0
                        ? 'text-red-600'
                        : v.stockQuantity <= 5
                          ? 'text-amber-600'
                          : 'text-emerald-700'
                    }`}
                  >
                    {v.stockQuantity} units
                  </td>
                  <td className="py-3 px-5 text-right">
                    {canWrite ? (
                      <button
                        onClick={() => setStockTarget(v)}
                        className="px-2.5 py-1.5 rounded-md border border-stone-200 hover:bg-stone-100 text-stone-800 font-medium"
                      >
                        Adjust Stock
                      </button>
                    ) : (
                      <span className="text-stone-400">View-only</span>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {stockTarget && (
        <StockAdjustModal
          productId={product.id}
          variant={stockTarget}
          onClose={() => setStockTarget(null)}
        />
      )}
    </div>
  );
}
