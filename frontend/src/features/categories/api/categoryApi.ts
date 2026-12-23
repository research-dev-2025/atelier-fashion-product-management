import { z } from 'zod';
import { axiosClient } from '../../../lib/axiosClient';
import { categoryDtoSchema, type CategoryDto } from '../schemas/categorySchemas';

export const categoryApi = {
  async getAll(signal?: AbortSignal): Promise<CategoryDto[]> {
    const { data } = await axiosClient.get('/api/v1/categories', { signal });
    return z.array(categoryDtoSchema).parse(data);
  },

  async create(payload: {
    name: string;
    description?: string | null;
    parentCategoryId?: string | null;
    attributeSchema?: string[];
  }): Promise<CategoryDto> {
    const { data } = await axiosClient.post('/api/v1/categories', payload);
    return categoryDtoSchema.parse(data);
  },
};
