import { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { Plus, Search, Lock, Package, Trash2, Eye, Pencil, RefreshCw } from 'lucide-react';
import { useDeleteProduct, usePrefetchProduct, useProducts, useProductStats } from '../hooks/useProducts';
import { useCategories } from '../../categories/hooks/useCategories';
import { usePermissions } from '../../../stores/authStore';
import { useToastStore } from '../../../stores/toastStore';
import { useDebounce } from '../../../lib/useDebounce';
import { formatMoney, resolveAssetUrl } from '../../../lib/formatters';
import { StatusBadge } from '../../../components/ui/Badge';
import { ApiError } from '../../../lib/apiError';

export default function ProductListPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const [searchInput, setSearchInput] = useState(searchParams.get('q') ?? '');
  const debouncedSearch = useDebounce(searchInput, 300);

  const { canWrite, canAdmin } = usePermissions();
  const pushToast = useToastStore((s) => s.push);
  const prefetchProduct = usePrefetchProduct();

  const categoryId = searchParams.get('categoryId') ?? '';
  const status = searchParams.get('status') ?? '';
  const sortBy = searchParams.get('sortBy') ?? 'newest';
  const minPrice = searchParams.get('minPrice') ?? '';
  const maxPrice = searchParams.get('maxPrice') ?? '';
  const inStockOnly = searchParams.get('inStockOnly') === 'true';
  const page = Math.max(1, Number(searchParams.get('page') ?? '1') || 1);

  // Sync debounced search text into URL params
  useEffect(() => {
    const currentQ = searchParams.get('q') ?? '';
    if (debouncedSearch !== currentQ) {
      const next = new URLSearchParams(searchParams);
      if (debouncedSearch.trim()) next.set('q', debouncedSearch.trim());
      else next.delete('q');
      next.set('page', '1');
      setSearchParams(next, { replace: true });
    }
  }, [debouncedSearch, searchParams, setSearchParams]);

  const updateParam = (key: string, value: string | boolean) => {
    const next = new URLSearchParams(searchParams);
    if (value === '' || value === false) next.delete(key);
    else next.set(key, String(value));
    if (key !== 'page') next.set('page', '1');
    setSearchParams(next, { replace: true });
  };

  const resetFilters = () => {
    setSearchInput('');
    setSearchParams({}, { replace: true });
  };

  const { data: categories } = useCategories();
  const { data: stats } = useProductStats();
  const { data, isLoading, isFetching, isError, error, refetch } = useProducts({
    q: debouncedSearch,
    categoryId,
    status,
    minPrice,
    maxPrice,
    inStockOnly,
    sortBy,
    page,
    pageSize: 10,
  });

  const deleteMutation = useDeleteProduct();

  const handleDelete = async (id: string, name: string) => {
    if (!window.confirm(`Soft-delete "${name}"? It will be archived and hidden from the catalog.`)) return;
    try {
      await deleteMutation.mutateAsync(id);
      pushToast(`Deleted "${name}".`, 'success');
    } catch (err) {
      pushToast(err instanceof ApiError ? err.message : 'Failed to delete product.', 'error');
    }
  };

  return (
    <div className="space-y-5">
      {/* Header */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-xl font-semibold tracking-tight text-stone-900">Products</h1>
          <p className="text-xs text-stone-500 mt-0.5">
            Manage fashion catalog items, size/color variants, inventory, and extensible JSONB attributes.
          </p>
        </div>

        {canWrite ? (
          <Link
            to="/products/new"
            className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg text-xs font-medium bg-stone-900 text-white hover:bg-stone-800 transition"
          >
            <Plus className="w-4 h-4" />
            Add Product
          </Link>
        ) : (
          <Link
            to="/login"
            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs border border-stone-200 bg-white text-stone-600 hover:text-stone-900"
          >
            <Lock className="w-3.5 h-3.5" />
            View-Only · Sign in to manage
          </Link>
        )}
      </div>

      {/* KPI Summary Cards */}
      <div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
        <div className="bg-white border border-stone-200 rounded-xl p-4">
          <div className="text-xs text-stone-500">Total Products</div>
          <div className="text-2xl font-semibold mt-1 tabular-nums text-stone-900">
            {stats?.totalProducts ?? '—'}
          </div>
          <div className="text-xs text-stone-400 mt-1">Across {categories?.length ?? '—'} categories</div>
        </div>
        <div className="bg-white border border-stone-200 rounded-xl p-4">
          <div className="text-xs text-stone-500">Active</div>
          <div className="text-2xl font-semibold mt-1 tabular-nums text-emerald-700">
            {stats?.activeProducts ?? '—'}
          </div>
          <div className="text-xs text-stone-400 mt-1">Live on storefront</div>
        </div>
        <div className="bg-white border border-stone-200 rounded-xl p-4">
          <div className="text-xs text-stone-500">Draft</div>
          <div className="text-2xl font-semibold mt-1 tabular-nums text-amber-600">
            {stats?.draftProducts ?? '—'}
          </div>
          <div className="text-xs text-stone-400 mt-1">Pending publication</div>
        </div>
        <div className="bg-white border border-stone-200 rounded-xl p-4">
          <div className="text-xs text-stone-500">Low / Out of Stock</div>
          <div className="text-2xl font-semibold mt-1 tabular-nums text-red-600">
            {stats?.lowStockProducts ?? '—'}
          </div>
          <div className="text-xs text-stone-400 mt-1">Variants with &le; 5 units</div>
        </div>
      </div>

      {/* Search & Filter Toolbar */}
      <div className="bg-white border border-stone-200 rounded-xl p-3.5 space-y-3">
        <div className="flex flex-wrap items-center gap-2.5 text-xs">
          <div className="relative flex-1 min-w-[220px]">
            <Search className="w-4 h-4 text-stone-400 absolute left-3 top-1/2 -translate-y-1/2" />
            <input
              type="text"
              value={searchInput}
              onChange={(e) => setSearchInput(e.target.value)}
              placeholder="Search by product name, brand, or SKU..."
              className="w-full pl-9 pr-3 py-2 rounded-lg border border-stone-200 bg-stone-50/70 focus:bg-white focus:outline-none focus:ring-2 focus:ring-stone-900/15"
            />
          </div>

          <select
            value={categoryId}
            onChange={(e) => updateParam('categoryId', e.target.value)}
            className="px-2.5 py-2 rounded-lg border border-stone-200 bg-white"
          >
            <option value="">All Categories</option>
            {categories?.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </select>

          <select
            value={status}
            onChange={(e) => updateParam('status', e.target.value)}
            className="px-2.5 py-2 rounded-lg border border-stone-200 bg-white"
          >
            <option value="">All Status</option>
            <option value="Active">Active</option>
            <option value="Draft">Draft</option>
            <option value="Archived">Archived</option>
          </select>

          <input
            type="number"
            min="0"
            value={minPrice}
            onChange={(e) => updateParam('minPrice', e.target.value)}
            placeholder="Min $"
            className="w-24 px-2.5 py-2 rounded-lg border border-stone-200 bg-white font-mono"
          />

          <input
            type="number"
            min="0"
            value={maxPrice}
            onChange={(e) => updateParam('maxPrice', e.target.value)}
            placeholder="Max $"
            className="w-24 px-2.5 py-2 rounded-lg border border-stone-200 bg-white font-mono"
          />

          <select
            value={sortBy}
            onChange={(e) => updateParam('sortBy', e.target.value)}
            className="px-2.5 py-2 rounded-lg border border-stone-200 bg-white"
          >
            <option value="newest">Sort: Newest</option>
            <option value="price_asc">Price: Low to High</option>
            <option value="price_desc">Price: High to Low</option>
            <option value="name_asc">Name: A–Z</option>
          </select>

          <label className="inline-flex items-center gap-1.5 text-stone-600 px-1.5 cursor-pointer select-none">
            <input
              type="checkbox"
              checked={inStockOnly}
              onChange={(e) => updateParam('inStockOnly', e.target.checked)}
              className="accent-stone-900 rounded"
            />
            In stock
          </label>
        </div>
      </div>

      {/* Table / Loading / Empty / Error */}
      <div className="bg-white border border-stone-200 rounded-xl overflow-hidden">
        {isLoading ? (
          <div className="p-6 space-y-3 animate-pulse">
            {[1, 2, 3, 4, 5].map((i) => (
              <div key={i} className="h-14 bg-stone-100 rounded-lg" />
            ))}
          </div>
        ) : isError ? (
          <div className="p-10 text-center space-y-3">
            <p className="text-sm font-medium text-red-700">Unable to load products</p>
            <p className="text-xs text-stone-500 max-w-md mx-auto">
              {(error as Error)?.message ?? 'Check that the backend API is running.'}
            </p>
            <button
              onClick={() => refetch()}
              className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg text-xs font-medium border border-stone-200 hover:bg-stone-50"
            >
              <RefreshCw className="w-3.5 h-3.5" />
              Retry
            </button>
          </div>
        ) : !data || data.items.length === 0 ? (
          <div className="p-12 text-center space-y-2.5">
            <Package className="w-8 h-8 text-stone-300 mx-auto" />
            <p className="text-sm font-medium text-stone-800">No products match your filters</p>
            <p className="text-xs text-stone-500">Try clearing filters or adding a new product to the catalog.</p>
            <button
              onClick={resetFilters}
              className="px-3.5 py-1.5 rounded-lg text-xs border border-stone-200 hover:bg-stone-50"
            >
              Reset Filters
            </button>
          </div>
        ) : (
          <>
            <div className={`overflow-x-auto transition-opacity ${isFetching ? 'opacity-70' : 'opacity-100'}`}>
              <table className="w-full text-left border-collapse min-w-[720px]">
                <thead>
                  <tr className="border-b border-stone-200 bg-stone-50/70 text-xs text-stone-500">
                    <th className="py-3 px-4 font-medium">Product</th>
                    <th className="py-3 px-4 font-medium">Category</th>
                    <th className="py-3 px-4 font-medium">Base Price</th>
                    <th className="py-3 px-4 font-medium">Variants &amp; Stock</th>
                    <th className="py-3 px-4 font-medium">Status</th>
                    <th className="py-3 px-4 font-medium text-right">Actions</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-stone-100 text-xs">
                  {data.items.map((p) => {
                    const imgUrl = resolveAssetUrl(p.primaryImageUrl);
                    const stockClass =
                      p.totalStock === 0
                        ? 'text-red-600'
                        : p.hasLowStock
                          ? 'text-amber-600'
                          : 'text-stone-900';

                    return (
                      <tr
                        key={p.id}
                        onMouseEnter={() => prefetchProduct(p.id)}
                        className="hover:bg-stone-50/80 transition"
                      >
                        <td className="py-3 px-4">
                          <div className="flex items-center gap-3">
                            <Link
                              to={`/products/${p.id}`}
                              className="w-11 h-11 rounded-lg bg-stone-100 border border-stone-200 overflow-hidden flex items-center justify-center shrink-0"
                            >
                              {imgUrl ? (
                                <img
                                  src={imgUrl}
                                  alt={p.name}
                                  loading="lazy"
                                  decoding="async"
                                  className="w-full h-full object-cover"
                                />
                              ) : (
                                <Package className="w-5 h-5 text-stone-400" />
                              )}
                            </Link>
                            <div className="min-w-0">
                              <Link
                                to={`/products/${p.id}`}
                                className="font-medium text-sm text-stone-900 hover:underline block truncate"
                              >
                                {p.name}
                              </Link>
                              <div className="text-xs text-stone-500 truncate">
                                {p.brand} · <span className="font-mono">/{p.slug}</span>
                              </div>
                            </div>
                          </div>
                        </td>
                        <td className="py-3 px-4">
                          <span className="px-2 py-0.5 rounded-md bg-stone-100 text-stone-700 font-medium">
                            {p.categoryName}
                          </span>
                        </td>
                        <td className="py-3 px-4 font-mono tabular-nums font-medium text-stone-900">
                          {formatMoney(p.basePrice, p.currency)}
                        </td>
                        <td className="py-3 px-4">
                          <div className={`font-medium tabular-nums ${stockClass}`}>{p.totalStock} in stock</div>
                          <div className="text-stone-500">
                            {p.variantCount} variant{p.variantCount === 1 ? '' : 's'}
                          </div>
                        </td>
                        <td className="py-3 px-4">
                          <StatusBadge status={p.status} />
                        </td>
                        <td className="py-3 px-4 text-right whitespace-nowrap space-x-1">
                          <Link
                            to={`/products/${p.id}`}
                            className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-md border border-stone-200 hover:bg-stone-100 text-stone-700"
                          >
                            <Eye className="w-3.5 h-3.5" />
                            View
                          </Link>
                          {canWrite && (
                            <Link
                              to={`/products/${p.id}/edit`}
                              className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-md border border-stone-200 hover:bg-stone-100 text-stone-700"
                            >
                              <Pencil className="w-3.5 h-3.5" />
                              Edit
                            </Link>
                          )}
                          {canAdmin && (
                            <button
                              onClick={() => handleDelete(p.id, p.name)}
                              disabled={deleteMutation.isPending}
                              className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-md border border-red-200 text-red-600 hover:bg-red-50"
                            >
                              <Trash2 className="w-3.5 h-3.5" />
                              Delete
                            </button>
                          )}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>

            {/* Pagination */}
            <div className="flex flex-wrap items-center justify-between gap-2 px-4 py-3 border-t border-stone-200 text-xs text-stone-500">
              <div>
                Page <span className="font-medium text-stone-900">{data.page}</span> of{' '}
                <span className="font-medium text-stone-900">{Math.max(1, data.totalPages)}</span> ·{' '}
                <span className="font-medium text-stone-900">{data.totalCount}</span> total products
              </div>
              <div className="flex items-center gap-1.5">
                <button
                  disabled={!data.hasPreviousPage}
                  onClick={() => updateParam('page', String(page - 1))}
                  className="px-3 py-1.5 rounded-lg border border-stone-200 hover:bg-stone-50 disabled:opacity-40"
                >
                  Previous
                </button>
                <button
                  disabled={!data.hasNextPage}
                  onClick={() => updateParam('page', String(page + 1))}
                  className="px-3 py-1.5 rounded-lg border border-stone-200 hover:bg-stone-50 disabled:opacity-40"
                >
                  Next
                </button>
              </div>
            </div>
          </>
        )}
      </div>
    </div>
  );
}
