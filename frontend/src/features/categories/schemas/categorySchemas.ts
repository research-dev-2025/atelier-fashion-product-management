import { z } from 'zod';

export const categoryDtoSchema = z.object({
  id: z.string().uuid(),
  name: z.string(),
  slug: z.string(),
  description: z.string().nullable().optional(),
  parentCategoryId: z.string().uuid().nullable().optional(),
  parentCategoryName: z.string().nullable().optional(),
  attributeSchema: z.array(z.string()),
  productCount: z.number().int().nonnegative(),
  createdAt: z.string(),
  updatedAt: z.string(),
});

export type CategoryDto = z.infer<typeof categoryDtoSchema>;

export const createCategoryFormSchema = z.object({
  name: z.string().trim().min(1, 'Category name is required').max(150),
  description: z.string().max(500).optional(),
  parentCategoryId: z.string().optional(),
  attributeSchemaText: z.string().optional(),
});

export type CreateCategoryFormValues = z.infer<typeof createCategoryFormSchema>;
