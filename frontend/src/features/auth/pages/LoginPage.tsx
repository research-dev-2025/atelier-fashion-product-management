import { useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { Lock, ArrowRight } from 'lucide-react';
import { authApi } from '../api/authApi';
import { loginFormSchema, type LoginFormValues } from '../schemas/authSchemas';
import { useAuthStore } from '../../../stores/authStore';
import { useToastStore } from '../../../stores/toastStore';
import { ApiError } from '../../../lib/apiError';

export default function LoginPage() {
  const [serverError, setServerError] = useState<string | null>(null);
  const setSession = useAuthStore((s) => s.setSession);
  const pushToast = useToastStore((s) => s.push);
  const navigate = useNavigate();
  const location = useLocation();
  const redirectTo = (location.state as { from?: string } | null)?.from || '/products';

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginFormSchema),
    defaultValues: { email: '', password: '' },
  });

  const onSubmit = async (values: LoginFormValues) => {
    setServerError(null);
    try {
      const res = await authApi.login(values);
      setSession(res.accessToken, res.expiresAt, res.user);
      pushToast(`Signed in as ${res.user.fullName} (${res.user.role})`, 'success');
      navigate(redirectTo, { replace: true });
    } catch (err) {
      const apiErr = err instanceof ApiError ? err : null;
      setServerError(apiErr?.message ?? 'Unable to sign in. Please check your credentials.');
    }
  };

  return (
    <div className="min-h-screen bg-stone-50 flex items-center justify-center p-4">
      <div className="max-w-md w-full bg-white border border-stone-200 rounded-2xl p-6 sm:p-8 shadow-sm space-y-6">
        <div className="space-y-1">
          <div className="inline-flex items-center gap-1.5 text-xs font-semibold uppercase tracking-widest text-stone-500">
            <Lock className="w-3.5 h-3.5" />
            Atelier Retail Admin
          </div>
          <h1 className="text-xl font-semibold text-stone-900">Sign in to your account</h1>
          <p className="text-xs text-stone-500">
            Authenticate with your Admin, Staff, or Viewer credentials to manage products.
          </p>
        </div>

        {serverError && (
          <div role="alert" className="p-3 rounded-xl bg-red-50 border border-red-200 text-xs text-red-700">
            {serverError}
          </div>
        )}

        <form onSubmit={handleSubmit(onSubmit)} className="space-y-4 text-xs" noValidate>
          <div className="space-y-1.5">
            <label htmlFor="email" className="block font-medium text-stone-700">
              Email Address
            </label>
            <input
              id="email"
              type="email"
              autoComplete="email"
              placeholder="name@atelier.vn"
              {...register('email')}
              className="w-full px-3 py-2.5 rounded-lg border border-stone-300 bg-white focus:outline-none focus:ring-2 focus:ring-stone-900/15 focus:border-stone-900"
            />
            {errors.email && <p className="text-red-600">{errors.email.message}</p>}
          </div>

          <div className="space-y-1.5">
            <label htmlFor="password" className="block font-medium text-stone-700">
              Password
            </label>
            <input
              id="password"
              type="password"
              autoComplete="current-password"
              placeholder="••••••••"
              {...register('password')}
              className="w-full px-3 py-2.5 rounded-lg border border-stone-300 bg-white focus:outline-none focus:ring-2 focus:ring-stone-900/15 focus:border-stone-900"
            />
            {errors.password && <p className="text-red-600">{errors.password.message}</p>}
          </div>

          <button
            type="submit"
            disabled={isSubmitting}
            className="w-full py-2.5 rounded-lg font-medium bg-stone-900 text-white hover:bg-stone-800 disabled:opacity-50 transition"
          >
            {isSubmitting ? 'Signing in...' : 'Sign In'}
          </button>
        </form>

        <div className="pt-4 border-t border-stone-200 text-center">
          <Link
            to="/products"
            className="inline-flex items-center gap-1 text-xs text-stone-600 hover:text-stone-900 font-medium"
          >
            Browse Catalog (View-Only)
            <ArrowRight className="w-3.5 h-3.5" />
          </Link>
        </div>
      </div>
    </div>
  );
}
