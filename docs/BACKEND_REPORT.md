# Backend Architecture & Technical Report — Fashion Shop Product Management API

> Ready-to-present report structured for Canva Presentation / Canva Document.

---

## 1. Approach to the Requirement

To build a scalable, strongly consistent product management backend for a retail fashion application, development followed a structured 6-step engineering workflow:

1. **Domain & Requirement Analysis:** Identified core fashion e-commerce entities (categories, master products, SKU-level size/color variants, media assets, and RBAC users) along with strict consistency constraints (unique SKUs, non-negative inventory, concurrent admin edits) and future attribute extensibility.
2. **Database & Schema Design:** Designed a 6-table **Hybrid Relational + JSONB** schema in PostgreSQL 16 combining ACID relational integrity with schema-less `JSONB` attributes and `GIN` indexing.
3. **API Contract & Security Design:** Defined versioned RESTful endpoints (`/api/v1/...`), strict immutable DTOs (preventing entity exposure), RFC 7807 `ProblemDetails` error responses, JWT Bearer authentication with 3-tier RBAC (`Admin`, `Staff`, `Viewer`), and rate limiting.
4. **Clean Architecture Implementation:** Separated `Domain`, `Application`, `Infrastructure`, and `Api` projects so business rules, persistence, caching, and file storage remain decoupled and testable.
5. **Performance, Caching & Concurrency:** Added Redis distributed caching (`Cache-Aside` with O(1) versioned key invalidation), PostgreSQL `xmin` optimistic concurrency (`ETag` / `If-Match`), `Idempotency-Key` support, `.AsNoTracking()` projections, and Brotli/Gzip response compression.
6. **Automated Verification & Containerization:** Built xUnit unit + integration tests covering RBAC, concurrency conflicts, idempotency, negative stock guards, and magic-byte image validation, packaged with Docker Compose and a Postman collection.

---

## 2. Database Design (SQL vs NoSQL & Extensibility)

### Why PostgreSQL 16 (Hybrid Relational + `JSONB`)?

| Criterion | Pure NoSQL (MongoDB) | Pure SQL (Fixed Columns / EAV) | **PostgreSQL 16 (Hybrid Relational + JSONB)** |
|---|---|---|---|
| **Strong Consistency** | Multi-document ACID transactions carry higher overhead; weaker FK enforcement | Strong ACID + Foreign Keys | **Full ACID, FKs, `UNIQUE`, `CHECK (stock >= 0)`** |
| **Adding New Product Attributes** | Flexible schema | Fixed columns require `ALTER TABLE`; EAV requires slow multi-joins | **`JSONB` column (`attributes`) requires zero schema migrations** |
| **Query & Filter Performance** | Fast document reads | EAV degrades rapidly with 3+ attribute filters | **Native `GIN Index` on `jsonb` + B-Tree composite indexes** |
| **Operational Simplicity** | Often still requires SQL for inventory/orders | Single DB | **Single DB with both SQL consistency and NoSQL flexibility** |

### Supporting New Product Features & Attributes
- **`categories.attribute_schema` (`jsonb`):** Stores recommended attribute keys per category (e.g., Shirts: `["material", "fit", "collar", "season"]`; Footwear: `["material", "soleType", "heelHeight", "closure"]`).
- **`products.attributes` & `product_variants.attributes` (`jsonb`):** Stores actual dynamic key-value attributes per product/variant. Onboarding a new product line (e.g., Eyewear with `uvProtection`, `frameMaterial`) requires **zero database migrations**.
- **`GIN` Index (`ix_products_attributes_gin`):** Enables fast indexed containment queries on `JSONB` attributes as catalog size grows.

### Entity-Relationship Diagram (6 Tables)

```mermaid
erDiagram
    roles ||--o{ users : "assigns"
    users ||--o{ products : "created_by / updated_by"
    categories ||--o{ categories : "parent_category"
    categories ||--o{ products : "categorizes"
    products ||--o{ product_variants : "has variants"
    products ||--o{ product_images : "has images"

    roles {
        uuid id PK
        varchar name UK
        varchar description
        timestamptz created_at
    }
    users {
        uuid id PK
        varchar email UK
        varchar password_hash
        varchar full_name
        uuid role_id FK
        boolean is_active
    }
    categories {
        uuid id PK
        varchar name
        varchar slug UK
        uuid parent_category_id FK
        jsonb attribute_schema
    }
    products {
        uuid id PK
        uuid category_id FK
        varchar name
        varchar slug UK
        varchar brand
        numeric base_price
        varchar currency
        varchar status
        jsonb attributes
        boolean is_deleted
        xid xmin "Optimistic Concurrency"
        uuid created_by_id FK
        uuid updated_by_id FK
    }
    product_variants {
        uuid id PK
        uuid product_id FK
        varchar sku UK
        varchar size
        varchar color
        varchar color_hex
        numeric price
        int stock_quantity
        jsonb attributes
        boolean is_active
        xid xmin "Optimistic Concurrency"
    }
    product_images {
        uuid id PK
        uuid product_id FK
        varchar url
        varchar file_name
        varchar content_type
        bigint size_bytes
        int sort_order
        boolean is_primary
    }
```

### Key Indexing & Integrity Strategy
- **Partial Unique Index `ux_products_slug_active`:** `UNIQUE (slug) WHERE is_deleted = false` (allows slug reuse after soft deletion).
- **Composite Filter Index `ix_products_filter`:** `(category_id, status, created_at DESC) WHERE is_deleted = false`.
- **GIN Index `ix_products_attributes_gin`:** `USING GIN (attributes)` for extensible JSONB attribute lookups.
- **Unique SKU Index `ux_product_variants_sku`:** Enforces global SKU uniqueness at the database layer.
- **Partial Primary Image Index `ux_product_images_primary`:** `UNIQUE (product_id) WHERE is_primary = true` guarantees at most one primary image per product.
- **Check Constraints:** `base_price >= 0`, `price >= 0`, `stock_quantity >= 0`, `size_bytes > 0`, `status IN ('Draft','Active','Archived')`.

---

## 3. Technology Stack Components

| Component | Technology | Purpose |
|---|---|---|
| **Runtime & Framework** | **.NET 9 (ASP.NET Core Web API)** | Latest high-performance LTS/STS runtime with native `IExceptionHandler` and Rate Limiter |
| **ORM** | **Entity Framework Core 9 + Npgsql 9** | Code-First Fluent configurations, parameterized queries, `.AsNoTracking()` projections, native `xmin` + `jsonb` |
| **Database** | **PostgreSQL 16** | ACID strong consistency + `JSONB` + `GIN` indexing |
| **Input Validation** | **FluentValidation 11** | Composable, unit-testable validators for DTOs, SKU uniqueness, price/stock bounds, and pagination |
| **Caching** | **Redis 7 (`IDistributedCache`)** | Distributed cache-aside with automatic In-Memory fallback in local development |
| **Authentication / RBAC** | **JWT Bearer + PBKDF2 (`PasswordHasher<User>`)** | Stateless auth with 3 roles (`Admin`, `Staff`, `Viewer`) and public read-only catalog access |
| **Logging & Observability** | **Serilog + Correlation ID Middleware** | Structured logging with `X-Correlation-Id` tracing and zero sensitive data leakage |
| **Storage Abstraction** | **`IFileStorageService` (`LocalFileStorageService`)** | UUID-named disk volume storage with magic-byte verification, easily swappable to AWS S3 / R2 |
| **API Documentation** | **Swagger / OpenAPI (`Swashbuckle 7`)** | Interactive API docs with Bearer JWT authentication |
| **Testing** | **xUnit + WebApplicationFactory + FluentAssertions** | Automated unit & end-to-end HTTP integration test suite |

---

## 4. API & Data Handling

### RESTful Endpoint Surface (`/api/v1`)

| Method | Endpoint | Access | Notes |
|---|---|---|---|
| `POST` | `/api/v1/auth/login` | Public (Rate Limited: 10/min) | Returns JWT + `UserDto` |
| `GET` | `/api/v1/auth/me` | Authenticated | Current user profile |
| `GET` | `/api/v1/categories` | Public | Cached (10 min), includes `attributeSchema` & product counts |
| `POST` | `/api/v1/categories` | `Admin` | Creates category with JSONB attribute schema |
| `GET` | `/api/v1/products` | Public | Paginated, searchable (`q`), filterable (category, status, brand, price range, size, color, inStock, JSONB attribute), sortable |
| `GET` | `/api/v1/products/stats` | Public | Dashboard KPI summary counts |
| `GET` | `/api/v1/products/{id}` | Public | Full detail + `ETag: W/"v{rowVersion}"` header |
| `POST` | `/api/v1/products` | `Admin`, `Staff` | Supports `Idempotency-Key` header (payload hash verified) |
| `PUT` | `/api/v1/products/{id}` | `Admin`, `Staff` | Optimistic Concurrency via `If-Match` or `rowVersion` (`409` on conflict) |
| `PATCH` | `/api/v1/products/{id}/status` | `Admin`, `Staff` | Transitions `Draft` / `Active` / `Archived` with concurrency check |
| `PATCH` | `/api/v1/products/{id}/variants/{variantId}/stock` | `Admin`, `Staff` | Atomic `delta` or `setQuantity` inside ACID transaction (blocks `< 0`) |
| `DELETE` | `/api/v1/products/{id}` | `Admin` | Soft delete (`is_deleted = true`) |
| `POST` | `/api/v1/products/{id}/images` | `Admin`, `Staff` | Multi-file upload (<= 5MB, JPEG/PNG/WebP magic-byte validated) |
| `PATCH` | `/api/v1/products/{id}/images/{imageId}/primary` | `Admin`, `Staff` | Atomic swap of primary image flag |
| `DELETE` | `/api/v1/products/{id}/images/{imageId}` | `Admin` | Deletes image record & physical file |
| `GET` | `/health` | Public | Verifies API + PostgreSQL connectivity |

### Input Validation & Output Mapping
- **Input Sanitization & Validation:** Strings are trimmed; emails lowercased; SKUs & currencies uppercased; FluentValidation checks all fields prior to DB execution; image uploads verify actual **file magic bytes** (JPEG/PNG/WebP) to block spoofed extensions.
- **Strict Output Mapping (No Entity Leakage):** Controllers never return EF Core entities. List queries project directly in SQL to lean `ProductSummaryDto` records; detail queries map to `ProductDetailDto`; auth responses omit `PasswordHash`.
- **Standardized Error Format:** Global `IExceptionHandler` maps all validation, domain, concurrency, unique-constraint (`23505`), check-constraint (`23514`), and unexpected errors into **RFC 7807 `ProblemDetails`** with `errorCode` and `traceId` (never exposing stack traces or SQL).

---

## 5. Performance: Caching & Concurrency

### Caching Strategy (Cache-Aside + Versioned Namespace Invalidation)
- Read endpoints (`GET /products`, `GET /products/{id}`, `GET /products/stats`, `GET /categories`) check Redis first.
- List cache keys follow the pattern `products:list:v{version}:{sha256(query)}`.
- On any write operation, the service deletes the affected detail key and atomically increments `cache-version:products` (**O(1) invalidation** — avoids blocking Redis with `KEYS *` scans).
- Graceful degradation: if Redis is temporarily unreachable, cache operations log a warning and fall back cleanly to PostgreSQL.

### Concurrency & Strong Consistency
- **Optimistic Concurrency Control (OCC):** `products` and `product_variants` map PostgreSQL's native `xmin` system column via EF Core `.IsRowVersion()`. Responses return `ETag: W/"v{rowVersion}"`. Updates supply `If-Match` or `rowVersion`; stale concurrent updates fail fast with **`409 Conflict`** and `currentVersion` instead of silently overwriting teammates' edits.
- **Atomic Inventory Updates:** `PATCH /stock` runs inside an explicit database transaction with variant-level concurrency checking and DB-level `CHECK (stock_quantity >= 0)` to prevent overselling.
- **Idempotency:** `POST /products` supports an optional `Idempotency-Key` header cached with a SHA-256 payload hash to prevent duplicate product creation on network retries (replaying identical requests returns `200` + `X-Idempotent-Replay: true`; reusing a key with a different payload returns `409 Conflict`).
- **Additional Optimizations:** `.AsNoTracking()` on all reads, Brotli/Gzip response compression, mandatory pagination (`pageSize <= 100`), `CancellationToken` propagation, and built-in `.NET 9` fixed-window rate limiting (`429`).

---

## 6. Edge Cases Covered & Automated Tests

All 11 automated tests (`dotnet test backend/FashionShop.sln`) pass with 0 warnings:
- Anonymous reads allowed (`200`), anonymous writes blocked (`401`).
- RBAC enforcement: `Viewer` writes blocked (`403`), `Staff` deletes blocked (`403`), `Admin` soft-deletes (`204`) followed by `404` on subsequent GET.
- Duplicate SKU inside the same request (`400`) or existing in DB (`409`).
- `Idempotency-Key` exact replay (`200` with same ID) and payload mismatch rejection (`409`).
- Stale `RowVersion` / `If-Match` concurrent update rejected (`409 Conflict`).
- Stock deduction below zero blocked (`400 insufficient_stock`).
- Spoofed text file renamed `.png` rejected (`415 Unsupported Media Type`); valid PNG uploaded (`201`).
- Dynamic `JSONB` attribute filtering (`?attributeKey=material&attributeValue=Linen`).

---

## 7. Postman Collection & Environment Variables

### Postman Files
- Collection: `postman/FashionShop.postman_collection.json`
- Environment: `postman/FashionShop.postman_environment.json`
- Includes test scripts that automatically save `accessToken`, `categoryId`, `productId`, `variantId`, and `productRowVersion` across requests, plus negative test cases (`409 Conflict` stale ETag and `400` negative stock guard).

### Environment Variables (`.env.example`)

| Variable | Description | Example |
|---|---|---|
| `POSTGRES_DB` / `POSTGRES_USER` / `POSTGRES_PASSWORD` | PostgreSQL 16 database credentials | `fashion_shop` / `fashionshop` |
| `POSTGRES_PORT` / `REDIS_PORT` | Host ports for PostgreSQL & Redis (avoid local conflicts) | `5433` / `6380` |
| `API_PORT` / `FRONTEND_PORT` | Host ports for Backend API & Frontend Nginx | `5080` / `3080` |
| `ConnectionStrings__DefaultConnection` | Npgsql connection string | `Host=postgres;Port=5432;Database=fashion_shop;...` |
| `ConnectionStrings__Redis` | Redis 7 connection string (empty falls back to MemoryCache) | `redis:6379` |
| `Jwt__Secret` | HMAC-SHA256 signing key (min 32 chars) | `<random-32+-char-secret>` |
| `Jwt__Issuer` / `Jwt__Audience` / `Jwt__ExpirationMinutes` | JWT validation & lifetime settings | `AtelierFashionShop.Api` / `120` |
| `Seed__Enabled` / `Seed__AdminEmail` / `Seed__AdminPassword` | Initial startup seeding configuration (plus Staff & Viewer) | `true` / `admin@atelier.vn` |
| `Storage__UploadPath` / `Storage__MaxFileSizeBytes` | Local upload directory & max image size (5 MB) | `uploads` / `5242880` |
| `Cors__AllowedOrigins__0` | Allowed frontend origin(s) | `http://localhost:3080` |

---

## 8. Limitations & Future Improvements

### Current Limitations
1. **Local Disk File Storage:** Uploaded images are stored on a local Docker volume (`LocalFileStorageService`), which is not shared across horizontally scaled API replicas.
2. **Basic Search:** Keyword search uses relational `ILIKE`/lowercase substring matching rather than a dedicated full-text/fuzzy search index.
3. **Synchronous Single-Product Creation:** Bulk catalog import (CSV/Excel for thousands of SKUs) is not yet implemented.
4. **In-Memory / Single-Node Rate Limiting:** Current `.NET` rate limiter tracks counters per API instance rather than distributed across nodes.
5. **Single Database Node:** All reads and writes hit the primary PostgreSQL instance.

### Proposed Future Improvements
1. **Cloud Object Storage + CDN + Pre-signed URLs:** Implement `S3FileStorageService` (AWS S3 / Cloudflare R2 / Azure Blob) behind the existing `IFileStorageService` interface, with pre-signed direct browser uploads and automated WebP thumbnail generation.
2. **Search Engine Integration:** Sync catalog updates via the **Transactional Outbox Pattern** (PostgreSQL → RabbitMQ/Kafka → Elasticsearch/Meilisearch) for typo-tolerant faceted search.
3. **Read-Write Splitting & Distributed Rate Limiting:** Route read-heavy catalog queries to PostgreSQL Read Replicas and back rate limiting + idempotency with Redis Lua scripts across horizontal replicas.
4. **Async Bulk Import Pipeline:** Add `POST /api/v1/products/bulk` returning `202 Accepted` + background worker (`Channel`/Hangfire) for chunked batch ingestion.
5. **Full Observability:** Export OpenTelemetry distributed traces and Prometheus metrics alongside Serilog JSON logs.
