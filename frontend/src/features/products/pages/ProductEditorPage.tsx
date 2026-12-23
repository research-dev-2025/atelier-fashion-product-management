import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useFieldArray, useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { ArrowLeft, Plus, Trash2, AlertTriangle } from 'lucide-react';
import {
  useCreateProduct,
  useProduct,
  useUpdateProduct,
  useUploadProductImages,
} from '../hooks/useProducts';
import { useCategories } from '../../categories/hooks/useCategories';
import { productFormSchema, type ProductFormValues } from '../schemas/productSchemas';
import { ImageUploader } from '../components/ImageUploader';
import { PageSkeleton } from '../../../components/ui/Skeleton';
import { useToastStore } from '../../../stores/toastStore';
import { ApiError } from '../../../lib/apiError';

interface Props {
  mode: 'create' | 'edit';
}

export default function ProductEditorPage({ mode }: Props) {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const pushToast = useToastStore((s) => s.push);

  const { data: categories, isLoading: categoriesLoading } = useCategories();
  const { data: existingProduct, isLoading: productLoading, refetch } = useProduct(mode === 'edit' ? id : undefined);

  const createMutation = useCreateProduct();
  const updateMutation = useUpdateProduct(id ?? '');
  const uploadMutation = useUploadProductImages(id ?? '');

  const idempotencyKeyRef = useRef<string>(
    typeof crypto !== 'undefined' && 'randomUUID' in crypto
      ? crypto.randomUUID()
      : `${Date.now()}-${Math.random().toString(36).slice(2)}`
  );

  const [conflictBanner, setConflictBanner] = useState<string | null>(null);
  const [queuedImages, setQueuedImages] = useState<File[]>([]);
  const [uploadProgress, setUploadProgress] = useState(0);

  const {
    register,
    control,
    handleSubmit,
    reset,
    watch,
    setValue,
    formState: { errors, isSubmitting },
  } = useForm<ProductFormValues>({
    resolver: zodResolver(productFormSchema),
    defaultValues: {
      name: '',
      brand: 'Atelier Studio',
      categoryId: '',
      description: '',
      basePrice: 0,
      currency: 'USD',
      status: 'Draft',
      attributes: [],
      variants: [
        { sku: '', size: 'M', color: 'Black', colorHex: '#18181B', price: 0, stockQuantity: 10, isActive: true },
      ],
    },
  });

  const attrArray = useFieldArray({ control, name: 'attributes' });
  const variantArray = useFieldArray({ control, name: 'variants' });

  const selectedCategoryId = watch('categoryId');

  // Hydrate form when editing an existing product
  useEffect(() => {
    if (mode === 'edit' && existingProduct) {
      reset({
        name: existingProduct.name,
        brand: existingProduct.brand,
        categoryId: existingProduct.categoryId,
        description: existingProduct.description ?? '',
        basePrice: existingProduct.basePrice,
        currency: existingProduct.currency,
        status: existingProduct.status,
        attributes: Object.entries(existingProduct.attributes).map(([key, value]) => ({ key, value })),
        variants: existingProduct.variants.map((v) => ({
          id: v.id,
          sku: v.sku,
          size: v.size,
          color: v.color,
          colorHex: v.colorHex ?? '#18181B',
          price: v.price,
          stockQuantity: v.stockQuantity,
          isActive: v.isActive,
        })),
      });
    }
  }, [mode, existingProduct, reset]);

  // Default category + recommended JSONB attributes when creating
  useEffect(() => {
    if (mode === 'create' && categories && categories.length > 0 && !selectedCategoryId) {
      const first = categories[0];
      setValue('categoryId', first.id);
      if (first.attributeSchema.length > 0) {
        setValue(
          'attributes',
          first.attributeSchema.map((key) => ({ key, value: '' }))
        );
      }
    }
  }, [mode, categories, selectedCategoryId, setValue]);

  const handleCategoryChange = (nextCategoryId: string) => {
    setValue('categoryId', nextCategoryId, { shouldValidate: true });
    const cat = categories?.find((c) => c.id === nextCategoryId);
    if (!cat) return;

    // Merge recommended attribute keys without wiping values already entered
    const current = watch('attributes');
    const currentMap = new Map(current.filter((a) => a.key.trim()).map((a) => [a.key.trim().toLowerCase(), a]));
    const merged: Array<{ key: string; value: string }> = [];

    for (const schemaKey of cat.attributeSchema) {
      const existing = currentMap.get(schemaKey.toLowerCase());
      merged.push(existing ?? { key: schemaKey, value: '' });
      currentMap.delete(schemaKey.toLowerCase());
    }
    // Keep custom non-empty attributes the user already filled
    currentMap.forEach((entry) => {
      if (entry.value.trim()) merged.push(entry);
    });
    setValue('attributes', merged);
  };

  const onSubmit = async (values: ProductFormValues) => {
    setConflictBanner(null);

    const attributesRecord: Record<string, string> = {};
    values.attributes.forEach((a) => {
      if (a.key.trim()) attributesRecord[a.key.trim()] = a.value.trim();
    });

    const payload = {
      name: values.name,
      brand: values.brand,
      categoryId: values.categoryId,
      description: values.description?.trim() || null,
      basePrice: values.basePrice,
      currency: values.currency.toUpperCase(),
      status: values.status,
      attributes: attributesRecord,
      variants: values.variants.map((v) => ({
        id: v.id || null,
        sku: v.sku.trim().toUpperCase(),
        size: v.size.trim(),
        color: v.color.trim(),
        colorHex: v.colorHex?.trim() || null,
        price: v.price,
        stockQuantity: v.stockQuantity,
        isActive: v.isActive,
      })),
    };

    try {
      if (mode === 'create') {
        const created = await createMutation.mutateAsync({
          payload,
          idempotencyKey: idempotencyKeyRef.current,
        });

        if (queuedImages.length > 0) {
          const { productApi } = await import('../api/productApi');
          await productApi.uploadImages(created.id, queuedImages, setUploadProgress);
        }

        pushToast(`Created "${created.name}".`, 'success');
        navigate(`/products/${created.id}`);
      } else if (existingProduct) {
        const updated = await updateMutation.mutateAsync({
          payload,
          rowVersion: existingProduct.rowVersion,
        });

        if (queuedImages.length > 0) {
          await uploadMutation.mutateAsync({ files: queuedImages, onProgress: setUploadProgress });
        }

        pushToast(`Updated "${updated.name}" (v${updated.rowVersion}).`, 'success');
        navigate(`/products/${updated.id}`);
      }
    } catch (err) {
      if (err instanceof ApiError) {
        if (err.status === 409 && err.errorCode === 'concurrency_conflict') {
          setConflictBanner(err.message);
          return;
        }
        pushToast(err.message, 'error');
      } else {
        pushToast('Failed to save product.', 'error');
      }
    }
  };

  if (categoriesLoading || (mode === 'edit' && productLoading)) {
    return <PageSkeleton />;
  }

  return (
    <div className="space-y-5 max-w-4xl">
      <div>
        <Link to="/products" className="inline-flex items-center gap-1 text-xs text-stone-500 hover:text-stone-900">
          <ArrowLeft className="w-3.5 h-3.5" />
          Back to Products
        </Link>
        <h1 className="text-xl font-semibold text-stone-900 mt-1">
          {mode === 'create' ? 'Create New Product' : `Edit: ${existingProduct?.name ?? ''}`}
        </h1>
      </div>

      {/* 409 Concurrency Conflict Banner */}
      {conflictBanner && (
        <div
          role="alert"
          className="p-4 rounded-xl border border-amber-300 bg-amber-50 flex flex-wrap items-center justify-between gap-3"
        >
          <div className="flex items-start gap-2.5 text-xs">
            <AlertTriangle className="w-4 h-4 text-amber-600 shrink-0 mt-0.5" />
            <div>
              <div className="font-semibold text-amber-900">409 Conflict — Concurrent Modification Detected</div>
              <p className="text-amber-800 mt-0.5">{conflictBanner}</p>
            </div>
          </div>
          <button
            type="button"
            onClick={async () => {
              await refetch();
              setConflictBanner(null);
              pushToast('Reloaded latest version from server.', 'info');
            }}
            className="px-3 py-1.5 rounded-lg text-xs font-medium bg-amber-600 text-white hover:bg-amber-700 shrink-0"
          >
            Reload Latest Version
          </button>
        </div>
      )}

      <form onSubmit={handleSubmit(onSubmit)} className="space-y-5" noValidate>
        {/* Section 1: Basic Info */}
        <section className="bg-white border border-stone-200 rounded-xl p-5 space-y-4">
          <h2 className="text-sm font-semibold text-stone-900 border-b border-stone-100 pb-2.5">
            1. Basic Information
          </h2>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 text-xs">
            <div className="space-y-1">
              <label className="font-medium text-stone-700">Product Name *</label>
              <input
                {...register('name')}
                placeholder="e.g. Relaxed Linen Camp Shirt"
                className="w-full px-3 py-2 rounded-lg border border-stone-300"
              />
              {errors.name && <p className="text-red-600">{errors.name.message}</p>}
            </div>

            <div className="space-y-1">
              <label className="font-medium text-stone-700">Brand *</label>
              <input
                {...register('brand')}
                placeholder="e.g. Atelier Studio"
                className="w-full px-3 py-2 rounded-lg border border-stone-300"
              />
              {errors.brand && <p className="text-red-600">{errors.brand.message}</p>}
            </div>

            <div className="space-y-1">
              <label className="font-medium text-stone-700">Category *</label>
              <select
                value={selectedCategoryId}
                onChange={(e) => handleCategoryChange(e.target.value)}
                className="w-full px-3 py-2 rounded-lg border border-stone-300 bg-white"
              >
                <option value="">Select category...</option>
                {categories?.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.name}
                  </option>
                ))}
              </select>
              {errors.categoryId && <p className="text-red-600">{errors.categoryId.message}</p>}
            </div>

            <div className="grid grid-cols-3 gap-2.5">
              <div className="space-y-1">
                <label className="font-medium text-stone-700">Base Price *</label>
                <input
                  type="number"
                  step="0.01"
                  min="0"
                  {...register('basePrice')}
                  className="w-full px-3 py-2 rounded-lg border border-stone-300 font-mono"
                />
                {errors.basePrice && <p className="text-red-600">{errors.basePrice.message}</p>}
              </div>
              <div className="space-y-1">
                <label className="font-medium text-stone-700">Currency *</label>
                <input
                  {...register('currency')}
                  maxLength={3}
                  className="w-full px-3 py-2 rounded-lg border border-stone-300 font-mono uppercase"
                />
                {errors.currency && <p className="text-red-600">{errors.currency.message}</p>}
              </div>
              <div className="space-y-1">
                <label className="font-medium text-stone-700">Status</label>
                <select {...register('status')} className="w-full px-2.5 py-2 rounded-lg border border-stone-300 bg-white">
                  <option value="Draft">Draft</option>
                  <option value="Active">Active</option>
                  <option value="Archived">Archived</option>
                </select>
              </div>
            </div>

            <div className="space-y-1 sm:col-span-2">
              <label className="font-medium text-stone-700">Description</label>
              <textarea
                rows={3}
                {...register('description')}
                placeholder="Fabric details, fit notes, styling care..."
                className="w-full px-3 py-2 rounded-lg border border-stone-300"
              />
            </div>
          </div>
        </section>

        {/* Section 2: Dynamic JSONB Attributes */}
        <section className="bg-white border border-stone-200 rounded-xl p-5 space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2 border-b border-stone-100 pb-2.5">
            <div>
              <h2 className="text-sm font-semibold text-stone-900">
                2. Dynamic Attributes <span className="font-mono text-xs text-stone-400 font-normal">(JSONB)</span>
              </h2>
              <p className="text-xs text-stone-500">
                Switching category auto-populates recommended keys. Add any custom key without schema migrations.
              </p>
            </div>
            <button
              type="button"
              onClick={() => attrArray.append({ key: '', value: '' })}
              className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs border border-stone-200 hover:bg-stone-50"
            >
              <Plus className="w-3.5 h-3.5" />
              Add Attribute
            </button>
          </div>

          <div className="space-y-2 text-xs">
            {attrArray.fields.length === 0 && (
              <p className="text-stone-400">No custom attributes yet. Click &ldquo;Add Attribute&rdquo; to add one.</p>
            )}
            {attrArray.fields.map((field, idx) => (
              <div key={field.id} className="flex items-center gap-2">
                <input
                  {...register(`attributes.${idx}.key`)}
                  placeholder="Attribute key (e.g. material)"
                  className="w-1/3 px-3 py-2 rounded-lg border border-stone-300 font-mono"
                />
                <input
                  {...register(`attributes.${idx}.value`)}
                  placeholder="Value (e.g. 100% Linen)"
                  className="flex-1 px-3 py-2 rounded-lg border border-stone-300"
                />
                <button
                  type="button"
                  onClick={() => attrArray.remove(idx)}
                  className="p-2 rounded-lg text-red-500 hover:bg-red-50"
                  aria-label="Remove attribute"
                >
                  <Trash2 className="w-4 h-4" />
                </button>
              </div>
            ))}
          </div>
        </section>

        {/* Section 3: Variants */}
        <section className="bg-white border border-stone-200 rounded-xl p-5 space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2 border-b border-stone-100 pb-2.5">
            <div>
              <h2 className="text-sm font-semibold text-stone-900">3. Variants (SKU, Size, Color &amp; Stock)</h2>
              <p className="text-xs text-stone-500">Every SKU must be globally unique across the catalog.</p>
            </div>
            <button
              type="button"
              onClick={() =>
                variantArray.append({
                  sku: '',
                  size: 'L',
                  color: 'Beige',
                  colorHex: '#D9CBB3',
                  price: watch('basePrice') || 0,
                  stockQuantity: 10,
                  isActive: true,
                })
              }
              className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs border border-stone-200 hover:bg-stone-50"
            >
              <Plus className="w-3.5 h-3.5" />
              Add Variant
            </button>
          </div>

          {errors.variants?.root && <p className="text-xs text-red-600">{errors.variants.root.message}</p>}

          <div className="space-y-3 overflow-x-auto">
            {variantArray.fields.map((field, idx) => (
              <div key={field.id} className="space-y-1 min-w-[600px]">
                <div className="grid grid-cols-12 gap-2 items-center text-xs">
                  <input
                    {...register(`variants.${idx}.sku`)}
                    placeholder="SKU (e.g. AT-LINEN-M)"
                    className="col-span-3 px-2.5 py-2 rounded-lg border border-stone-300 font-mono uppercase"
                  />
                  <input
                    {...register(`variants.${idx}.size`)}
                    placeholder="Size"
                    className="col-span-2 px-2.5 py-2 rounded-lg border border-stone-300"
                  />
                  <div className="col-span-3 flex items-center gap-1.5">
                    <input
                      type="color"
                      {...register(`variants.${idx}.colorHex`)}
                      className="w-8 h-8 rounded border border-stone-300 bg-white cursor-pointer shrink-0"
                    />
                    <input
                      {...register(`variants.${idx}.color`)}
                      placeholder="Color"
                      className="w-full px-2.5 py-2 rounded-lg border border-stone-300"
                    />
                  </div>
                  <input
                    type="number"
                    step="0.01"
                    min="0"
                    {...register(`variants.${idx}.price`)}
                    placeholder="Price"
                    className="col-span-2 px-2.5 py-2 rounded-lg border border-stone-300 font-mono"
                  />
                  <input
                    type="number"
                    min="0"
                    {...register(`variants.${idx}.stockQuantity`)}
                    placeholder="Stock"
                    className="col-span-1 px-2 py-2 rounded-lg border border-stone-300 font-mono"
                  />
                  <button
                    type="button"
                    disabled={variantArray.fields.length <= 1}
                    onClick={() => variantArray.remove(idx)}
                    className="col-span-1 p-2 rounded-lg text-red-500 hover:bg-red-50 disabled:opacity-30 flex justify-center"
                    aria-label="Remove variant"
                  >
                    <Trash2 className="w-4 h-4" />
                  </button>
                </div>
                {errors.variants?.[idx] && (
                  <p className="text-xs text-red-600">
                    {errors.variants[idx]?.sku?.message ||
                      errors.variants[idx]?.size?.message ||
                      errors.variants[idx]?.color?.message ||
                      errors.variants[idx]?.price?.message ||
                      errors.variants[idx]?.stockQuantity?.message}
                  </p>
                )}
              </div>
            ))}
          </div>
        </section>

        {/* Section 4: File Uploader */}
        <section className="bg-white border border-stone-200 rounded-xl p-5 space-y-3">
          <h2 className="text-sm font-semibold text-stone-900 border-b border-stone-100 pb-2.5">
            4. Upload Product Images
          </h2>
          <ImageUploader
            files={queuedImages}
            onChange={setQueuedImages}
            uploading={uploadMutation.isPending}
            progress={uploadProgress}
          />
        </section>

        {/* Submit */}
        <div className="flex items-center justify-end gap-2.5">
          <Link
            to="/products"
            className="px-4 py-2 rounded-lg text-xs border border-stone-200 bg-white hover:bg-stone-50"
          >
            Cancel
          </Link>
          <button
            type="submit"
            disabled={isSubmitting || createMutation.isPending || updateMutation.isPending}
            className="px-5 py-2 rounded-lg text-xs font-medium bg-stone-900 text-white hover:bg-stone-800 disabled:opacity-50"
          >
            {isSubmitting
              ? 'Saving...'
              : mode === 'create'
                ? 'Create Product'
                : 'Save Changes'}
          </button>
        </div>
      </form>
    </div>
  );
}
