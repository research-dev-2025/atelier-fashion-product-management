# Frontend Architecture & Technical Report — Fashion Shop Product Management UI

> Ready-to-present report structured for Canva Presentation / Canva Document.

---

## 1. Overview & Specific Frontend Versions

The frontend is a responsive, type-safe Single Page Application (SPA) integrated directly with the `.NET 9` Product Management API.

| Package / Tool | Exact Version | Role |
|---|---|---|
| **React** | **`18.3.1`** | Component UI library |
| **TypeScript** | **`5.6.3`** | End-to-end static type safety (`strict: true`) |
| **Vite** | **`5.4.11`** | Fast dev server, ESM bundler, and chunk splitting |
| **Tailwind CSS** | **`3.4.15`** | Utility-first responsive UI framework |
| **Lucide React** | **`0.468.0`** | Lightweight tree-shakable SVG icons |
| **React Router DOM** | **`6.28.0`** | Declarative routing, protected routes, and URL search param state |
| **TanStack Query** | **`5.62.2`** | Server state management, caching, invalidation, prefetching |
| **Zustand** | **`5.0.2`** | Lightweight client/auth session and toast notification state |
| **Axios** | **`1.7.9`** | HTTP API client with interceptors and `AbortSignal` support |
| **React Hook Form + Zod** | **`7.54.0` + `3.23.8`** | Form state/validation AND runtime API response validation |
| **react-dropzone** | **`14.3.5`** | Drag-and-drop multi-image uploader with client-side validation |

---

## 2. Project Structure (Feature-Based Modular Architecture)

Organizing code by **business feature** (`auth`, `categories`, `products`) keeps API contracts, Zod schemas, query hooks, UI components, and pages cohesive and easy to scale across teams:

```text
frontend/src/
├── app/
│   ├── App.tsx                 # QueryClientProvider, Router with React.lazy routes, ErrorBoundary
│   ├── ErrorBoundary.tsx       # Global fallback UI preventing white-screen crashes
│   └── ProtectedRoute.tsx      # Role-based route guard (403 screen / redirect to /login)
├── components/
│   ├── layout/AppLayout.tsx    # Responsive sidebar + sticky header (Role badge, Sign In/Out)
│   └── ui/                     # Reusable primitives (StatusBadge, RoleBadge, Skeleton, ToastHost)
├── features/
│   ├── auth/                   # api/, schemas/, pages/LoginPage.tsx
│   ├── categories/             # api/, hooks/, schemas/, pages/CategoriesPage.tsx
│   └── products/
│       ├── api/productApi.ts   # Typed Axios calls + Zod .parse() response validation
│       ├── hooks/useProducts.ts# TanStack Query hooks, prefetching, cache invalidation
│       ├── schemas/            # Zod schemas for Form Inputs & API Responses
│       ├── components/         # ImageUploader.tsx, StockAdjustModal.tsx
│       └── pages/              # ProductListPage, ProductDetailPage, ProductEditorPage (lazy)
├── lib/
│   ├── axiosClient.ts          # Centralized Axios instance + JWT & error interceptors
│   ├── apiError.ts             # RFC 7807 ProblemDetails -> typed ApiError normalizer
│   ├── formatters.ts           # Currency, date, byte-size, asset URL helpers
│   └── useDebounce.ts          # 300ms debounced search hook
└── stores/
    ├── authStore.ts            # Persisted JWT/User store + usePermissions() hook
    └── toastStore.ts           # Global toast feedback queue
```

---

## 3. UI Layout & Role-Aware Experience

Designed with a clean, editorial fashion-retail aesthetic (stone/zinc palette, crisp typography, mobile-first responsiveness):

1. **App Shell (`AppLayout`):** Collapsible sidebar on mobile, persistent navigation on desktop (`Products Catalog`, `Categories & Schemas`), sticky top header showing active role badge (`Admin`, `Staff`, `Viewer`, or `View-Only`) and Sign In / Sign Out actions.
2. **Products Catalog (`/products`):**
   - 4 live KPI cards (*Total Products, Active, Draft, Low / Out of Stock*).
   - Filter bar synchronized to **URL Search Params** (search, category, status, min/max price, in-stock toggle, sort) so filters survive refreshes and can be shared via link.
   - Responsive catalog table with lazy-loaded thumbnails, variant/stock indicators, status badges, pagination, and Skeleton / Empty / Error-with-Retry states.
3. **Product Detail (`/products/:id`):**
   - Interactive image gallery with Set Primary, Delete (`Admin`), and inline multi-image uploader (`Admin`/`Staff`).
   - Product summary, quick status switcher, audit trail (`Created by`, `Updated at`), and **Dynamic JSONB Attributes** grid.
   - Variants table with color swatches and an **Adjust Stock Modal** supporting `+ / -` delta or exact quantity with negative-stock guard.
4. **Create / Edit Product (`/products/new`, `/products/:id/edit`):**
   - Protected to `Admin` and `Staff` roles.
   - **Dynamic Attributes Editor:** Switching category automatically loads that category's recommended `attributeSchema` keys while preserving user input and allowing arbitrary custom keys.
   - **Variants Editor:** Add/remove size/color/SKU rows with color picker and instant duplicate-SKU validation.
   - **409 Conflict Banner:** Displays a clear warning with a **"Reload Latest Version"** action when concurrent edits occur.
5. **Categories & Login (`/categories`, `/login`):**
   - Categories view displaying JSONB `attribute_schema` tags and Admin-only category creation.
   - Clean JWT Sign-In page with *"Browse Catalog (View-Only)"* entry link.

---

## 4. Technology Stack Rationale

- **State Management (TanStack Query v5 + Zustand v5 + URL Params):** Separates **server state** (product lists, details, cache invalidation, background refetching) from **client state** (auth session, toasts) and **navigation state** (filters/page in URL) — eliminating Redux boilerplate and preventing stale UI data.
- **API Client (Axios):** Centralizes base URL, timeout (15s), automatic `Authorization: Bearer` injection, `Idempotency-Key` & `If-Match` concurrency headers, upload progress events, `AbortSignal` request cancellation, and RFC 7807 `ProblemDetails` error normalization.
- **File Uploader (`react-dropzone`):** Provides drag-and-drop multi-file selection, client-side MIME (`JPEG/PNG/WebP`) and size (`<= 5 MB`) rejection before wasting bandwidth, instant object-URL previews (properly revoked on unmount to avoid memory leaks), and live upload progress bars.
- **UI Framework (Tailwind CSS 3.4):** Purges unused CSS at build time for minimal bundle size while enabling rapid, consistent responsive layouts without heavy component-library runtime overhead.

---

## 5. API Integration, Input & Response Validation

```text
User Input
  ──► React Hook Form + Zod (client validation: required fields, price/stock >= 0, unique SKUs)
  ──► Axios Client (adds Bearer JWT, Idempotency-Key / If-Match, AbortSignal)
  ──► .NET 9 API
  ──► Axios Response Interceptor (normalizes 400/401/403/409/429 ProblemDetails into ApiError)
  ──► Zod .parse() Runtime Response Validation (guards UI against unexpected contract drift)
  ──► TanStack Query Cache (updates detail cache & invalidates lists/stats)
  ──► React UI
```

- **Input Validation:** Every form uses `zodResolver` with `superRefine` checks (e.g., catching duplicate SKUs across variant rows before submitting).
- **Response Validation:** Every function in `productApi.ts`, `categoryApi.ts`, and `authApi.ts` passes raw API payloads through Zod schemas (`pagedProductsResponseSchema.parse(data)`, `productDetailSchema.parse(data)`, etc.), catching malformed responses immediately instead of crashing components downstream.

---

## 6. Performance Optimizations

1. **Route-Level Code Splitting & Lazy Loading:** All 5 pages are loaded via `React.lazy()` + `Suspense` with Skeleton fallbacks so the initial bundle stays minimal.
2. **Manual Vendor Chunk Splitting (`vite.config.ts`):** Separates `vendor-react`, `vendor-query`, and `vendor-form` chunks for optimal browser long-term caching.
3. **Debounced Search (300ms) + `AbortController`:** Prevents API spam on every keystroke and cancels superseded in-flight requests via TanStack Query's `signal` parameter.
4. **Flicker-Free Pagination (`placeholderData: keepPreviousData`):** Keeps existing table rows visible while fetching the next page or filter set.
5. **Prefetch on Hover:** Hovering a product row prefetches `GET /api/v1/products/{id}` so clicking into the detail page feels instantaneous.
6. **Image Optimization & Memory Safety:** Thumbnails use `loading="lazy"` and `decoding="async"`; local dropzone preview URLs are revoked via `URL.revokeObjectURL` on cleanup.
7. **Resilient Error Handling:** Global `ErrorBoundary`, smart retry policy (retries network/5xx errors up to 2x, never retries 4xx client errors), automatic session clear on expired `401`, and toast notifications.

---

## 7. Edge Cases Handled

- **Concurrent Edit (`409 Conflict`):** Dedicated amber banner explaining the conflict with one-click *"Reload Latest Version"*.
- **Unauthorized / Forbidden (`401` / `403`):** Role-aware UI hides restricted buttons, `ProtectedRoute` blocks direct URL access with a clear `403` screen, and expired tokens log out cleanly.
- **Rate Limit (`429`) & Offline / Network Errors:** Friendly normalized error messages with Retry buttons.
- **File Upload Edge Cases:** Rejects non-image files or files > 5 MB on the client before upload, plus displays backend `413`/`415` validation errors cleanly.
- **Inventory Edge Cases:** Stock modal disables submission when resulting stock would be negative.

---

## 8. Limitations & Future Improvements

### Current Limitations
1. **No Automated Frontend Tests Yet:** Component tests (Vitest + React Testing Library) and E2E tests (Playwright) are not yet included in this initial deliverable.
2. **No Client-Side Image Editing:** Users cannot drag-to-reorder `sortOrder`, crop, or compress images in-browser before uploading.
3. **Standard Table Rendering:** Pagination handles large catalogs cleanly, but very large single-page views (100+ rows) do not use list virtualization.
4. **Single Language & Theme:** Currently English-only with a single light editorial theme.

### Proposed Future Improvements
1. **Automated Testing Pyramid:** Add Vitest + Testing Library unit tests for forms/schemas and Playwright E2E suites covering login, CRUD, concurrency conflict reload, and image upload.
2. **Enhanced Media Workflow:** Add drag-and-drop image reordering (`@dnd-kit`), client-side WebP compression, and direct-to-S3 pre-signed URL uploads.
3. **Bulk Actions & Optimistic UI:** Add multi-row selection for bulk status publishing/archiving with optimistic TanStack Query rollbacks.
4. **Virtualization, i18n & Dark Mode:** Integrate `@tanstack/react-virtual` for dense inventory views, `react-i18next` for EN/VI localization, and persistent light/dark theme switching.
