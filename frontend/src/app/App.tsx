import { Suspense, lazy } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ErrorBoundary } from './ErrorBoundary';
import { ProtectedRoute } from './ProtectedRoute';
import { AppLayout } from '../components/layout/AppLayout';
import { PageSkeleton } from '../components/ui/Skeleton';
import { ToastHost } from '../components/ui/ToastHost';

// Route-level code splitting & lazy loading
const ProductListPage = lazy(() => import('../features/products/pages/ProductListPage'));
const ProductDetailPage = lazy(() => import('../features/products/pages/ProductDetailPage'));
const ProductEditorPage = lazy(() => import('../features/products/pages/ProductEditorPage'));
const CategoriesPage = lazy(() => import('../features/categories/pages/CategoriesPage'));
const LoginPage = lazy(() => import('../features/auth/pages/LoginPage'));

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      gcTime: 5 * 60_000,
      retry: (failureCount, error: unknown) => {
        const status = (error as { status?: number })?.status;
        if (status && status >= 400 && status < 500) return false;
        return failureCount < 2;
      },
      refetchOnWindowFocus: false,
    },
  },
});

export function App() {
  return (
    <ErrorBoundary>
      <QueryClientProvider client={queryClient}>
        <BrowserRouter>
          <Suspense
            fallback={
              <div className="p-6 max-w-6xl mx-auto">
                <PageSkeleton />
              </div>
            }
          >
            <Routes>
              <Route path="/login" element={<LoginPage />} />
              <Route element={<AppLayout />}>
                <Route index element={<Navigate to="/products" replace />} />
                <Route path="/products" element={<ProductListPage />} />
                <Route path="/products/:id" element={<ProductDetailPage />} />
                <Route
                  path="/products/new"
                  element={
                    <ProtectedRoute allowedRoles={['Admin', 'Staff']}>
                      <ProductEditorPage mode="create" />
                    </ProtectedRoute>
                  }
                />
                <Route
                  path="/products/:id/edit"
                  element={
                    <ProtectedRoute allowedRoles={['Admin', 'Staff']}>
                      <ProductEditorPage mode="edit" />
                    </ProtectedRoute>
                  }
                />
                <Route path="/categories" element={<CategoriesPage />} />
                <Route path="*" element={<Navigate to="/products" replace />} />
              </Route>
            </Routes>
          </Suspense>
          <ToastHost />
        </BrowserRouter>
      </QueryClientProvider>
    </ErrorBoundary>
  );
}
