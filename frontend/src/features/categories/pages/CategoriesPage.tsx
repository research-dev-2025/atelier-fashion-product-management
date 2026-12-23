import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { Plus, X, FolderTree } from 'lucide-react';
import { useCategories, useCreateCategory } from '../hooks/useCategories';
import { createCategoryFormSchema, type CreateCategoryFormValues } from '../schemas/categorySchemas';
import { usePermissions } from '../../../stores/authStore';
import { useToastStore } from '../../../stores/toastStore';
import { ApiError } from '../../../lib/apiError';

export default function CategoriesPage() {
  const [showCreate, setShowCreate] = useState(false);
  const { canAdmin } = usePermissions();
  const pushToast = useToastStore((s) => s.push);
  const { data: categories, isLoading, isError, error, refetch } = useCategories();
  const createMutation = useCreateCategory();

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<CreateCategoryFormValues>({
    resolver: zodResolver(createCategoryFormSchema),
    defaultValues: { name: '', description: '', parentCategoryId: '', attributeSchemaText: 'material, fit, season' },
  });

  const onSubmit = async (values: CreateCategoryFormValues) => {
    const schema = (values.attributeSchemaText ?? '')
      .split(',')
      .map((s) => s.trim())
      .filter(Boolean);

    try {
      await createMutation.mutateAsync({
        name: values.name,
        description: values.description?.trim() || null,
        parentCategoryId: values.parentCategoryId || null,
        attributeSchema: schema,
      });
      pushToast(`Created category "${values.name}".`, 'success');
      reset();
      setShowCreate(false);
    } catch (err) {
      pushToast(err instanceof ApiError ? err.message : 'Failed to create category.', 'error');
    }
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-xl font-semibold tracking-tight text-stone-900">Categories &amp; Attribute Schemas</h1>
          <p className="text-xs text-stone-500 mt-0.5">
            Each category defines recommended JSONB attribute keys for extensible fashion product specifications.
          </p>
        </div>
        {canAdmin ? (
          <button
            onClick={() => setShowCreate((v) => !v)}
            className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg text-xs font-medium bg-stone-900 text-white hover:bg-stone-800"
          >
            {showCreate ? <X className="w-4 h-4" /> : <Plus className="w-4 h-4" />}
            {showCreate ? 'Close Form' : 'Add Category'}
          </button>
        ) : (
          <span className="text-xs text-stone-500 border border-stone-200 bg-white px-3 py-1.5 rounded-lg">
            Admin role required to create categories
          </span>
        )}
      </div>

      {showCreate && canAdmin && (
        <form
          onSubmit={handleSubmit(onSubmit)}
          className="bg-white border border-stone-200 rounded-xl p-5 space-y-4 text-xs"
        >
          <div className="font-semibold text-sm text-stone-900">New Category</div>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div className="space-y-1">
              <label className="font-medium text-stone-700">Name *</label>
              <input
                {...register('name')}
                placeholder="e.g. Eyewear"
                className="w-full px-3 py-2 rounded-lg border border-stone-300"
              />
              {errors.name && <p className="text-red-600">{errors.name.message}</p>}
            </div>

            <div className="space-y-1">
              <label className="font-medium text-stone-700">Parent Category (optional)</label>
              <select {...register('parentCategoryId')} className="w-full px-3 py-2 rounded-lg border border-stone-300 bg-white">
                <option value="">None (Root Category)</option>
                {categories?.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.name}
                  </option>
                ))}
              </select>
            </div>

            <div className="space-y-1 sm:col-span-2">
              <label className="font-medium text-stone-700">Recommended Attribute Keys (comma-separated JSONB schema)</label>
              <input
                {...register('attributeSchemaText')}
                placeholder="frameMaterial, lensType, uvProtection, bridgeWidth"
                className="w-full px-3 py-2 rounded-lg border border-stone-300 font-mono"
              />
            </div>

            <div className="space-y-1 sm:col-span-2">
              <label className="font-medium text-stone-700">Description</label>
              <input
                {...register('description')}
                placeholder="Short category description..."
                className="w-full px-3 py-2 rounded-lg border border-stone-300"
              />
            </div>
          </div>
          <div className="flex justify-end gap-2">
            <button
              type="button"
              onClick={() => setShowCreate(false)}
              className="px-3.5 py-2 rounded-lg border border-stone-200 hover:bg-stone-100"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={createMutation.isPending}
              className="px-4 py-2 rounded-lg bg-stone-900 text-white font-medium hover:bg-stone-800 disabled:opacity-50"
            >
              {createMutation.isPending ? 'Creating...' : 'Create Category'}
            </button>
          </div>
        </form>
      )}

      {isLoading && (
        <div className="grid grid-cols-1 md:grid-cols-2 gap-4 animate-pulse">
          {[1, 2, 3, 4].map((i) => (
            <div key={i} className="h-32 bg-white border border-stone-200 rounded-xl" />
          ))}
        </div>
      )}

      {isError && (
        <div className="p-6 bg-white border border-red-200 rounded-xl text-center space-y-2">
          <p className="text-xs text-red-700">{(error as Error)?.message ?? 'Failed to load categories.'}</p>
          <button onClick={() => refetch()} className="px-3 py-1.5 rounded-lg text-xs border border-stone-200">
            Retry
          </button>
        </div>
      )}

      {categories && (
        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          {categories.map((c) => (
            <div key={c.id} className="bg-white border border-stone-200 rounded-xl p-4 space-y-3">
              <div className="flex items-start justify-between gap-2">
                <div className="flex items-start gap-2.5">
                  <div className="p-2 rounded-lg bg-stone-100 text-stone-700">
                    <FolderTree className="w-4 h-4" />
                  </div>
                  <div>
                    <div className="text-sm font-semibold text-stone-900">{c.name}</div>
                    <div className="text-xs font-mono text-stone-500">
                      /{c.slug} {c.parentCategoryName ? `· Parent: ${c.parentCategoryName}` : '· Root'}
                    </div>
                  </div>
                </div>
                <span className="px-2.5 py-0.5 rounded-full text-xs font-medium bg-stone-100 text-stone-700">
                  {c.productCount} products
                </span>
              </div>
              {c.description && <p className="text-xs text-stone-600">{c.description}</p>}
              <div>
                <div className="text-xs text-stone-500 mb-1.5">
                  Attribute Schema (<span className="font-mono">jsonb</span>):
                </div>
                <div className="flex flex-wrap gap-1.5">
                  {c.attributeSchema.length > 0 ? (
                    c.attributeSchema.map((key) => (
                      <span
                        key={key}
                        className="px-2 py-0.5 rounded-md text-xs font-mono bg-stone-50 border border-stone-200 text-stone-700"
                      >
                        {key}
                      </span>
                    ))
                  ) : (
                    <span className="text-xs text-stone-400">No default keys defined</span>
                  )}
                </div>
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
