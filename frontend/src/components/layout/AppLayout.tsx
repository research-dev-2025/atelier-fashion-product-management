import { useState } from 'react';
import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom';
import { Package, FolderTree, LogIn, LogOut, Menu, X } from 'lucide-react';
import { useAuthStore, usePermissions } from '../../stores/authStore';
import { RoleBadge } from '../ui/Badge';

export function AppLayout() {
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const { user, role, isAuthenticated } = usePermissions();
  const logout = useAuthStore((s) => s.logout);
  const navigate = useNavigate();

  const handleLogout = () => {
    logout();
    navigate('/products');
  };

  const navLinkClass = ({ isActive }: { isActive: boolean }) =>
    `flex items-center gap-2.5 px-3 py-2 rounded-lg text-xs font-medium transition ${
      isActive
        ? 'bg-stone-900 text-white'
        : 'text-stone-600 hover:bg-stone-100 hover:text-stone-900'
    }`;

  return (
    <div className="min-h-screen flex bg-stone-50 text-stone-900">
      {/* Desktop Sidebar */}
      <aside className="hidden md:flex md:flex-col w-60 shrink-0 bg-white border-r border-stone-200 p-4 justify-between">
        <div className="space-y-6">
          <Link to="/products" className="block px-2 pt-1">
            <div className="text-sm font-bold tracking-widest uppercase">ATELIER</div>
            <div className="text-xs text-stone-500 mt-0.5">Fashion Product Admin</div>
          </Link>

          <nav className="space-y-1">
            <NavLink to="/products" className={navLinkClass}>
              <Package className="w-4 h-4" />
              Products Catalog
            </NavLink>
            <NavLink to="/categories" className={navLinkClass}>
              <FolderTree className="w-4 h-4" />
              Categories &amp; Schemas
            </NavLink>
          </nav>
        </div>

        <div className="p-3 rounded-xl bg-stone-50 border border-stone-200 text-xs space-y-1">
          <div className="font-semibold text-stone-800">Retail Platform</div>
          <div className="text-stone-500">React 18 · TS · Vite 5</div>
          <div className="text-stone-500">.NET 9 · PG16 JSONB · Redis</div>
        </div>
      </aside>

      {/* Main Content Area */}
      <div className="flex-1 flex flex-col min-w-0">
        <header className="h-14 sticky top-0 z-30 bg-white/90 backdrop-blur border-b border-stone-200 px-4 sm:px-6 flex items-center justify-between gap-3">
          <div className="flex items-center gap-2.5">
            <button
              onClick={() => setMobileNavOpen((v) => !v)}
              className="md:hidden p-1.5 rounded-lg border border-stone-200 text-stone-700"
              aria-label="Toggle menu"
            >
              {mobileNavOpen ? <X className="w-4 h-4" /> : <Menu className="w-4 h-4" />}
            </button>
            <Link to="/products" className="md:hidden text-sm font-bold tracking-widest uppercase">
              ATELIER
            </Link>
            <span className="hidden md:inline text-xs text-stone-500">
              Product Management System
            </span>
          </div>

          <div className="flex items-center gap-2.5 text-xs">
            <RoleBadge role={role} />
            {isAuthenticated && user ? (
              <>
                <span className="hidden sm:inline text-stone-600 font-medium">{user.email}</span>
                <button
                  onClick={handleLogout}
                  className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-lg border border-stone-200 hover:bg-stone-100 text-stone-700 font-medium"
                >
                  <LogOut className="w-3.5 h-3.5" />
                  Sign Out
                </button>
              </>
            ) : (
              <Link
                to="/login"
                className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-stone-900 text-white hover:bg-stone-800 font-medium"
              >
                <LogIn className="w-3.5 h-3.5" />
                Sign In
              </Link>
            )}
          </div>
        </header>

        {mobileNavOpen && (
          <div className="md:hidden bg-white border-b border-stone-200 p-3 space-y-1">
            <NavLink to="/products" onClick={() => setMobileNavOpen(false)} className={navLinkClass}>
              <Package className="w-4 h-4" />
              Products Catalog
            </NavLink>
            <NavLink to="/categories" onClick={() => setMobileNavOpen(false)} className={navLinkClass}>
              <FolderTree className="w-4 h-4" />
              Categories &amp; Schemas
            </NavLink>
          </div>
        )}

        <main className="flex-1 p-4 sm:p-6 max-w-6xl w-full mx-auto">
          <Outlet />
        </main>
      </div>
    </div>
  );
}
