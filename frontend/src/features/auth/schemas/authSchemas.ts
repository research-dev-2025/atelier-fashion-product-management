import { z } from 'zod';

export const loginFormSchema = z.object({
  email: z.string().trim().min(1, 'Email is required').email('Enter a valid email address'),
  password: z.string().min(6, 'Password must be at least 6 characters'),
});

export type LoginFormValues = z.infer<typeof loginFormSchema>;

export const userDtoSchema = z.object({
  id: z.string().uuid(),
  email: z.string().email(),
  fullName: z.string(),
  role: z.enum(['Admin', 'Staff', 'Viewer']),
});

export const authResponseSchema = z.object({
  accessToken: z.string().min(1),
  expiresAt: z.string(),
  user: userDtoSchema,
});

export type AuthResponse = z.infer<typeof authResponseSchema>;
