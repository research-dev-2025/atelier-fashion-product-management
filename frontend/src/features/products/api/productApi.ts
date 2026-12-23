import { z } from 'zod';
import { axiosClient } from '../../../lib/axiosClient';
import {
  pagedProductsResponseSchema,
  productDetailSchema,
  productImageSchema,
  productStatsSchema,
  productVariantSchema,
  type PagedProductsResponse,
  type ProductDetailDto,
  type ProductImageDto,
  type ProductStatsDto,
  type ProductStatus,
  type ProductVariantDto,
} from '../schemas/productSchemas';

export interface ProductListFilters {
  q?: string;
  categoryId?: string;
  status?: string;
  brand?: string;
  minPrice?: string;
  maxPrice?: string;
  inStockOnly?: boolean;
  attributeKey?: string;
  attributeValue?: string;
  sortBy?: string;
  page?: number;
  pageSize?: number;
}

export interface ProductUpsertPayload {
  name: string;
  brand: string;
  categoryId: string;
  description?: string | null;
  basePrice: number;
  currency: string;
  status: ProductStatus;
  attributes: Record<string, string>;
  variants: Array<{
    id?: string | null;
    sku: string;
    size: string;
    color: string;
    colorHex?: string | null;
    price: number;
    stockQuantity: number;
    isActive: boolean;
  }>;
}

export const productApi = {
  async list(filters: ProductListFilters, signal?: AbortSignal): Promise<PagedProductsResponse> {
    const params: Record<string, string | number | boolean> = {
      page: filters.page ?? 1,
      pageSize: filters.pageSize ?? 12,
      sortBy: filters.sortBy || 'newest',
    };
    if (filters.q?.trim()) params.q = filters.q.trim();
    if (filters.categoryId) params.categoryId = filters.categoryId;
    if (filters.status) params.status = filters.status;
    if (filters.brand?.trim()) params.brand = filters.brand.trim();
    if (filters.minPrice) params.minPrice = Number(filters.minPrice);
    if (filters.maxPrice) params.maxPrice = Number(filters.maxPrice);
    if (filters.inStockOnly) params.inStockOnly = true;
    if (filters.attributeKey?.trim()) params.attributeKey = filters.attributeKey.trim();
    if (filters.attributeValue?.trim()) params.attributeValue = filters.attributeValue.trim();

    const { data } = await axiosClient.get('/api/v1/products', { params, signal });
    return pagedProductsResponseSchema.parse(data);
  },

  async stats(signal?: AbortSignal): Promise<ProductStatsDto> {
    const { data } = await axiosClient.get('/api/v1/products/stats', { signal });
    return productStatsSchema.parse(data);
  },

  async getById(id: string, signal?: AbortSignal): Promise<ProductDetailDto> {
    const { data } = await axiosClient.get(`/api/v1/products/${id}`, { signal });
    return productDetailSchema.parse(data);
  },

  async create(payload: ProductUpsertPayload, idempotencyKey: string): Promise<ProductDetailDto> {
    const { data } = await axiosClient.post('/api/v1/products', payload, {
      headers: { 'Idempotency-Key': idempotencyKey },
    });
    return productDetailSchema.parse(data);
  },

  async update(id: string, payload: ProductUpsertPayload, rowVersion: number): Promise<ProductDetailDto> {
    const { data } = await axiosClient.put(
      `/api/v1/products/${id}`,
      { ...payload, rowVersion },
      { headers: { 'If-Match': `W/"v${rowVersion}"` } }
    );
    return productDetailSchema.parse(data);
  },

  async updateStatus(id: string, status: ProductStatus, rowVersion: number): Promise<ProductDetailDto> {
    const { data } = await axiosClient.patch(
      `/api/v1/products/${id}/status`,
      { status, rowVersion },
      { headers: { 'If-Match': `W/"v${rowVersion}"` } }
    );
    return productDetailSchema.parse(data);
  },

  async adjustStock(
    productId: string,
    variantId: string,
    body: { delta?: number; setQuantity?: number; rowVersion?: number }
  ): Promise<ProductVariantDto> {
    const headers: Record<string, string> = {};
    if (body.rowVersion !== undefined) {
      headers['If-Match'] = `W/"v${body.rowVersion}"`;
    }
    const { data } = await axiosClient.patch(
      `/api/v1/products/${productId}/variants/${variantId}/stock`,
      body,
      { headers }
    );
    return productVariantSchema.parse(data);
  },

  async delete(id: string): Promise<void> {
    await axiosClient.delete(`/api/v1/products/${id}`);
  },

  async uploadImages(
    productId: string,
    files: File[],
    onProgress?: (percent: number) => void
  ): Promise<ProductImageDto[]> {
    const formData = new FormData();
    files.forEach((f) => formData.append('files', f));

    const { data } = await axiosClient.post(`/api/v1/products/${productId}/images`, formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
      onUploadProgress: (evt) => {
        if (onProgress && evt.total) {
          onProgress(Math.round((evt.loaded * 100) / evt.total));
        }
      },
    });
    return z.array(productImageSchema).parse(data);
  },

  async setPrimaryImage(productId: string, imageId: string): Promise<ProductImageDto> {
    const { data } = await axiosClient.patch(`/api/v1/products/${productId}/images/${imageId}/primary`);
    return productImageSchema.parse(data);
  },

  async deleteImage(productId: string, imageId: string): Promise<void> {
    await axiosClient.delete(`/api/v1/products/${productId}/images/${imageId}`);
  },
};
