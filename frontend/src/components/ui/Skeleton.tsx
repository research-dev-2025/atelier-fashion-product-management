export function PageSkeleton() {
  return (
    <div className="space-y-5 animate-pulse">
      <div className="h-7 w-48 bg-stone-200 rounded-lg" />
      <div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
        {[1, 2, 3, 4].map((i) => (
          <div key={i} className="h-24 bg-white border border-stone-200 rounded-xl p-4" />
        ))}
      </div>
      <div className="h-64 bg-white border border-stone-200 rounded-xl" />
    </div>
  );
}
