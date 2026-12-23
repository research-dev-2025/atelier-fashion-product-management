import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { productApi, type ProductListFilters, type ProductUpsertPayload } from '../api/productApi';
import { categoryKeys } from '../../categories/hooks/useCategories';
import type { ProductStatus } from '../schemas/productSchemas';

export const productKeys = {
  all: ['products'] as const,
  lists: () => [...productKeys.all, 'list'] as const,
  list: (filters: ProductListFilters) => [...productKeys.lists(), filters] as const,
  stats: () => [...productKeys.all, 'stats'] as const,
  details: () => [...productKeys.all, 'detail'] as const,
  detail: (id: string) => [...productKeys.details(), id] as const,
};

export function useProducts(filters: ProductListFilters) {
  return useQuery({
    queryKey: productKeys.list(filters),
    queryFn: ({ signal }) => productApi.list(filters, signal),
    placeholderData: keepPreviousData,
  });
}

export function useProductStats() {
  return useQuery({
    queryKey: productKeys.stats(),
    queryFn: ({ signal }) => productApi.stats(signal),
  });
}

export function useProduct(id?: string) {
  return useQuery({
    queryKey: productKeys.detail(id ?? ''),
    queryFn: ({ signal }) => productApi.getById(id!, signal),
    enabled: Boolean(id),
  });
}

export function usePrefetchProduct() {
  const queryClient = useQueryClient();
  return (id: string) => {
    queryClient.prefetchQuery({
      queryKey: productKeys.detail(id),
      queryFn: ({ signal }) => productApi.getById(id, signal),
      staleTime: 30_000,
    });
  };
}

export function useCreateProduct() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ payload, idempotencyKey }: { payload: ProductUpsertPayload; idempotencyKey: string }) =>
      productApi.create(payload, idempotencyKey),
    onSuccess: (created) => {
      queryClient.setQueryData(productKeys.detail(created.id), created);
      queryClient.invalidateQueries({ queryKey: productKeys.lists() });
      queryClient.invalidateQueries({ queryKey: productKeys.stats() });
      queryClient.invalidateQueries({ queryKey: categoryKeys.all });
    },
  });
}

export function useUpdateProduct(id: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ payload, rowVersion }: { payload: ProductUpsertPayload; rowVersion: number }) =>
      productApi.update(id, payload, rowVersion),
    onSuccess: (updated) => {
      queryClient.setQueryData(productKeys.detail(id), updated);
      queryClient.invalidateQueries({ queryKey: productKeys.lists() });
      queryClient.invalidateQueries({ queryKey: productKeys.stats() });
      queryClient.invalidateQueries({ queryKey: categoryKeys.all });
    },
  });
}

export function useUpdateProductStatus(id: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ status, rowVersion }: { status: ProductStatus; rowVersion: number }) =>
      productApi.updateStatus(id, status, rowVersion),
    onSuccess: (updated) => {
      queryClient.setQueryData(productKeys.detail(id), updated);
      queryClient.invalidateQueries({ queryKey: productKeys.lists() });
      queryClient.invalidateQueries({ queryKey: productKeys.stats() });
    },
  });
}

export function useAdjustStock(productId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({
      variantId,
      delta,
      setQuantity,
      rowVersion,
    }: {
      variantId: string;
      delta?: number;
      setQuantity?: number;
      rowVersion?: number;
    }) => productApi.adjustStock(productId, variantId, { delta, setQuantity, rowVersion }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: productKeys.detail(productId) });
      queryClient.invalidateQueries({ queryKey: productKeys.lists() });
      queryClient.invalidateQueries({ queryKey: productKeys.stats() });
    },
  });
}

export function useDeleteProduct() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => productApi.delete(id),
    onSuccess: (_, id) => {
      queryClient.removeQueries({ queryKey: productKeys.detail(id) });
      queryClient.invalidateQueries({ queryKey: productKeys.lists() });
      queryClient.invalidateQueries({ queryKey: productKeys.stats() });
      queryClient.invalidateQueries({ queryKey: categoryKeys.all });
    },
  });
}

export function useUploadProductImages(productId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ files, onProgress }: { files: File[]; onProgress?: (pct: number) => void }) =>
      productApi.uploadImages(productId, files, onProgress),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: productKeys.detail(productId) });
      queryClient.invalidateQueries({ queryKey: productKeys.lists() });
    },
  });
}

export function useSetPrimaryImage(productId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (imageId: string) => productApi.setPrimaryImage(productId, imageId),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: productKeys.detail(productId) });
      queryClient.invalidateQueries({ queryKey: productKeys.lists() });
    },
  });
}

export function useDeleteProductImage(productId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (imageId: string) => productApi.deleteImage(productId, imageId),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: productKeys.detail(productId) });
      queryClient.invalidateQueries({ queryKey: productKeys.lists() });
    },
  });
}
