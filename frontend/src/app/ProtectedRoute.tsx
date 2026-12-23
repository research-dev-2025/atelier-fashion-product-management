import { Link, Navigate, useLocation } from 'react-router-dom';
import { ShieldAlert } from 'lucide-react';
import { usePermissions, type UserRole } from '../stores/authStore';

interface Props {
  allowedRoles: UserRole[];
  children: React.ReactNode;
}

export function ProtectedRoute({ allowedRoles, children }: Props) {
  const { isAuthenticated, role } = usePermissions();
  const location = useLocation();

  if (!isAuthenticated) {
    return <Navigate to="/login" state={{ from: location.pathname }} replace />;
  }

  if (!role || !allowedRoles.includes(role)) {
    return (
      <div className="max-w-md mx-auto py-12 text-center space-y-3 bg-white border border-stone-200 rounded-2xl p-6">
        <ShieldAlert className="w-8 h-8 text-red-600 mx-auto" />
        <h2 className="text-base font-semibold text-stone-900">403 — Insufficient Permissions</h2>
        <p className="text-xs text-stone-600">
          Your current role (<strong>{role}</strong>) does not have access to this page. Required role:{' '}
          {allowedRoles.join(' or ')}.
        </p>
        <Link
          to="/products"
          className="inline-block px-4 py-2 rounded-lg text-xs font-medium bg-stone-900 text-white hover:bg-stone-800"
        >
          Back to Products
        </Link>
      </div>
    );
  }

  return <>{children}</>;
}
