import type { UserRole } from '../../stores/authStore';

export function StatusBadge({ status }: { status: string }) {
  const styles: Record<string, string> = {
    Active: 'bg-emerald-50 text-emerald-700 border-emerald-200',
    Draft: 'bg-amber-50 text-amber-700 border-amber-200',
    Archived: 'bg-stone-100 text-stone-600 border-stone-200',
  };
  const dot: Record<string, string> = {
    Active: 'bg-emerald-500',
    Draft: 'bg-amber-500',
    Archived: 'bg-stone-400',
  };

  return (
    <span className={`inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full text-xs font-medium border ${styles[status] ?? styles.Archived}`}>
      <span className={`w-1.5 h-1.5 rounded-full ${dot[status] ?? dot.Archived}`} />
      {status}
    </span>
  );
}

export function RoleBadge({ role }: { role: UserRole | null }) {
  if (!role) {
    return (
      <span className="inline-flex items-center px-2 py-0.5 rounded-md text-xs font-medium border border-stone-200 bg-stone-100 text-stone-600">
        View-Only
      </span>
    );
  }
  const styles: Record<UserRole, string> = {
    Admin: 'bg-stone-900 text-white border-stone-900',
    Staff: 'bg-amber-100 text-amber-800 border-amber-200',
    Viewer: 'bg-stone-100 text-stone-700 border-stone-200',
  };
  return (
    <span className={`inline-flex items-center px-2 py-0.5 rounded-md text-xs font-semibold border ${styles[role]}`}>
      {role}
    </span>
  );
}
