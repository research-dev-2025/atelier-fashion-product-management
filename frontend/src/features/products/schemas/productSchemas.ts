import { z } from 'zod';

export const productStatusSchema = z.enum(['Draft', 'Active', 'Archived']);
export type ProductStatus = z.infer<typeof productStatusSchema>;

export const productSummarySchema = z.object({
  id: z.string().uuid(),
  name: z.string(),
  slug: z.string(),
  brand: z.string(),
  basePrice: z.number(),
  currency: z.string(),
  status: productStatusSchema,
  categoryId: z.string().uuid(),
  categoryName: z.string(),
  primaryImageUrl: z.string().nullable().optional(),
  variantCount: z.number().int(),
  totalStock: z.number().int(),
  hasLowStock: z.boolean(),
  rowVersion: z.number().int(),
  updatedAt: z.string(),
});

export type ProductSummaryDto = z.infer<typeof productSummarySchema>;

export const pagedProductsResponseSchema = z.object({
  items: z.array(productSummarySchema),
  page: z.number().int(),
  pageSize: z.number().int(),
  totalCount: z.number().int(),
  totalPages: z.number().int(),
  hasPreviousPage: z.boolean(),
  hasNextPage: z.boolean(),
});

export type PagedProductsResponse = z.infer<typeof pagedProductsResponseSchema>;

export const productStatsSchema = z.object({
  totalProducts: z.number().int(),
  activeProducts: z.number().int(),
  draftProducts: z.number().int(),
  archivedProducts: z.number().int(),
  lowStockProducts: z.number().int(),
});

export type ProductStatsDto = z.infer<typeof productStatsSchema>;

export const productVariantSchema = z.object({
  id: z.string().uuid(),
  sku: z.string(),
  size: z.string(),
  color: z.string(),
  colorHex: z.string().nullable().optional(),
  price: z.number(),
  stockQuantity: z.number().int(),
  attributes: z.record(z.string(), z.string()).default({}),
  isActive: z.boolean(),
  rowVersion: z.number().int(),
  updatedAt: z.string(),
});

export type ProductVariantDto = z.infer<typeof productVariantSchema>;

export const productImageSchema = z.object({
  id: z.string().uuid(),
  url: z.string(),
  fileName: z.string(),
  contentType: z.string(),
  sizeBytes: z.number().int(),
  altText: z.string().nullable().optional(),
  sortOrder: z.number().int(),
  isPrimary: z.boolean(),
  createdAt: z.string(),
});

export type ProductImageDto = z.infer<typeof productImageSchema>;

export const productDetailSchema = z.object({
  id: z.string().uuid(),
  name: z.string(),
  slug: z.string(),
  brand: z.string(),
  description: z.string().nullable().optional(),
  basePrice: z.number(),
  currency: z.string(),
  status: productStatusSchema,
  categoryId: z.string().uuid(),
  categoryName: z.string(),
  categoryAttributeSchema: z.array(z.string()).default([]),
  attributes: z.record(z.string(), z.string()).default({}),
  variants: z.array(productVariantSchema),
  images: z.array(productImageSchema),
  rowVersion: z.number().int(),
  createdByEmail: z.string().nullable().optional(),
  updatedByEmail: z.string().nullable().optional(),
  createdAt: z.string(),
  updatedAt: z.string(),
});

export type ProductDetailDto = z.infer<typeof productDetailSchema>;

// --- Form Input Validation Schemas ---
export const variantFormSchema = z.object({
  id: z.string().optional(),
  sku: z
    .string()
    .trim()
    .min(1, 'SKU is required')
    .max(64)
    .regex(/^[A-Za-z0-9._-]+$/, 'Letters, numbers, ., _, - only'),
  size: z.string().trim().min(1, 'Size is required').max(30),
  color: z.string().trim().min(1, 'Color is required').max(50),
  colorHex: z
    .string()
    .trim()
    .regex(/^#[0-9A-Fa-f]{6}$/, 'Invalid hex color')
    .or(z.literal(''))
    .optional(),
  price: z.coerce.number().min(0, 'Price must be >= 0'),
  stockQuantity: z.coerce.number().int('Must be integer').min(0, 'Stock cannot be negative'),
  isActive: z.boolean().default(true),
});

export const attributeEntrySchema = z.object({
  key: z.string().trim().max(64),
  value: z.string().trim().max(500),
});

export const productFormSchema = z
  .object({
    name: z.string().trim().min(1, 'Product name is required').max(200),
    brand: z.string().trim().min(1, 'Brand is required').max(100),
    categoryId: z.string().uuid('Please select a category'),
    description: z.string().max(4000).optional(),
    basePrice: z.coerce.number().min(0, 'Base price must be >= 0'),
    currency: z
      .string()
      .trim()
      .length(3, 'Use 3-letter code (e.g. USD)')
      .regex(/^[A-Za-z]{3}$/, 'Letters only'),
    status: productStatusSchema,
    attributes: z.array(attributeEntrySchema).max(30, 'Maximum 30 custom attributes'),
    variants: z.array(variantFormSchema).min(1, 'At least one variant is required'),
  })
  .superRefine((data, ctx) => {
    const seen = new Set<string>();
    data.variants.forEach((v, index) => {
      const normalized = v.sku.trim().toUpperCase();
      if (normalized && seen.has(normalized)) {
        ctx.addIssue({
          code: z.ZodIssueCode.custom,
          message: `Duplicate SKU "${normalized}" inside this product`,
          path: ['variants', index, 'sku'],
        });
      }
      seen.add(normalized);
    });
  });

export type ProductFormValues = z.infer<typeof productFormSchema>;
