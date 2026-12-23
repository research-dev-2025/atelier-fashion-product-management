import { axiosClient } from '../../../lib/axiosClient';
import { authResponseSchema, userDtoSchema, type AuthResponse, type LoginFormValues } from '../schemas/authSchemas';

export const authApi = {
  async login(payload: LoginFormValues): Promise<AuthResponse> {
    const { data } = await axiosClient.post('/api/v1/auth/login', payload);
    return authResponseSchema.parse(data);
  },

  async me() {
    const { data } = await axiosClient.get('/api/v1/auth/me');
    return userDtoSchema.parse(data);
  },
};
