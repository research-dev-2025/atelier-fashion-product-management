# Atelier — Fashion Shop Product Management Platform

A full-stack retail product management application built with **.NET 9**, **Entity Framework Core 9**, **PostgreSQL 16 (Hybrid Relational + JSONB)**, **Redis 7**, and **React 18 + TypeScript + Vite + Tailwind CSS**.

Designed for **strong consistency**, **scalability**, **extensible product attributes**, and **role-based access control (RBAC)**.

---

## Architecture Overview

```text
React 18 + TypeScript + Vite (Nginx / Port 3080)
  ├── TanStack Query v5 + Zustand + Axios + Zod (Input & Response Validation)
  └── react-dropzone (Multi-Image Upload)
          │
          ▼  REST API (/api/v1) + JWT Bearer + ETag / If-Match + Idempotency-Key
.NET 9 Web API — Clean Architecture (Port 5080)
  ├── Domain        (Entities, Enums, Domain Exceptions)
  ├── Application   (Immutable DTOs, FluentValidation, Services, Interfaces)
  ├── Infrastructure(EF Core 9 + Npgsql, Redis Cache-Aside, JWT, IFileStorageService)
  └── Api           (v1 Controllers, Serilog + Correlation ID, RFC 7807 Errors, Rate Limiter)
          │                                 │
          ▼                                 ▼
PostgreSQL 16 (6 Tables + JSONB + GIN)    Redis 7 (Versioned Cache-Aside)
```

---

## Repository Structure

```text
fashion-shop-product-management/
├── backend/                     # .NET 9 Clean Architecture solution + xUnit tests
│   ├── FashionShop.sln
│   ├── Dockerfile
│   ├── src/
│   │   ├── FashionShop.Domain/
│   │   ├── FashionShop.Application/
│   │   ├── FashionShop.Infrastructure/
│   │   └── FashionShop.Api/
│   └── tests/FashionShop.Tests/ # 11 unit & end-to-end integration tests
├── frontend/                    # React 18.3 + TypeScript 5.6 + Vite 5.4 + Tailwind 3.4
│   ├── Dockerfile
│   ├── nginx.conf
│   └── src/
├── postman/                     # Ready-to-import Postman collection & environment
├── docs/
│   ├── BACKEND_REPORT.md        # Complete Backend technical report
│   └── FRONTEND_REPORT.md       # Complete Frontend technical report
├── docker-compose.yml           # One-command stack (PostgreSQL + Redis + API + Frontend)
└── .env.example                 # Template environment variables
```

---

## Quick Start (1-Command Docker Compose)

Works natively on Apple Silicon (OrbStack / Docker Desktop) and Linux/Windows:

```bash
cp .env.example .env
docker compose up --build
```

Once running:
- **Frontend App:** http://localhost:3080
- **Backend API:** http://localhost:5080
- **Swagger UI:** http://localhost:5080/swagger
- **Health Check:** http://localhost:5080/health

### Default Seeded Local Accounts (configured via `.env`)

| Role | Email | Default Local Password | Permissions |
|---|---|---|---|
| **Admin** | `admin@atelier.vn` | `ChangeMeAdmin!2026` | Full access (create/edit/delete products, images, categories, stock) |
| **Staff** | `staff@atelier.vn` | `ChangeMeStaff!2026` | Create/edit products, upload images, adjust stock (cannot delete or create categories) |
| **Viewer** | `viewer@atelier.vn` | `ChangeMeViewer!2026` | Read-only catalog access |
| **Guest** | *(not signed in)* | — | Public read-only catalog browsing (`GET`); all write endpoints return `401` |

> **Security Note:** Never commit `.env` with real production passwords or JWT secrets. Replace placeholder values in `.env` before deploying.

---

## Local Development (Without Full Docker Build)

1. **Start PostgreSQL 16 & Redis 7:**
   ```bash
   docker compose up -d postgres redis
   ```
2. **Run Backend API (.NET 9):**
   ```bash
   dotnet run --project backend/src/FashionShop.Api
   ```
3. **Run Backend Unit & Integration Tests (zero Docker required):**
   ```bash
   dotnet test backend/FashionShop.sln
   ```
4. **Run Frontend Dev Server (Node 18+):**
   ```bash
   cd frontend
   npm install
   npm run dev
   ```
   Open http://localhost:5173 (proxies `/api` and `/uploads` to `http://localhost:5080`).

---

## Postman Collection & Reports

- **Postman:** Import `postman/FashionShop.postman_collection.json` and `postman/FashionShop.postman_environment.json`. Run `1. Health & Auth -> Login as Admin` first to auto-populate `accessToken`.
- **Backend Report:** See [docs/BACKEND_REPORT.md](docs/BACKEND_REPORT.md)
- **Frontend Report:** See [docs/FRONTEND_REPORT.md](docs/FRONTEND_REPORT.md)
