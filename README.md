# TaskForge

> GitHub: https://github.com/masterxolos/taskforge

A Linear/Trello-style, **workspace-based project management app**. Kanban board, tasks (subtasks, dependencies, tags, comments), activity history, dashboard stats, calendar view, role-based authorization, **OpenAPI/Swagger + MCP server** (Claude/Codex integration), **CSV export/import** (Jira/Trello/Linear/Asana), and a **4-language UI** (EN/TR/ES/DE).

| Dashboard | Kanban Board |
|---|---|
| ![Dashboard](docs/screenshots/dashboard.jpeg) | ![Kanban Board](docs/screenshots/board.jpeg) |

---

## Features

### 🔐 Authentication & Roles
- JWT-based sign-up / sign-in; password hashing
- **3 roles per workspace**: **Admin** (everything + member management), **Member** (write tasks/projects), **Viewer** (read-only)
- Authorization enforced on both backend (`IWorkspaceAccessService`) and frontend
- Non-member access returns **404** (no entity leakage); central exception middleware (400/403/404/409)

### 🗂️ Workspaces & Projects
- Multiple workspaces per user; workspace switcher in the app
- Create workspaces, add members / change roles / remove members, member list
- Projects: color, description, status, task counts and completion percentage
- Workspace data isolation: every query is scoped to workspaces the user belongs to

### ✅ Tasks
- Title, description, status (Backlog / Todo / In Progress / Done), priority (Low / Medium / High / Urgent), assignee, due date, tags
- **Subtasks** with completion progress bars
- **Dependencies** — circular dependencies are rejected with **409** (DFS-based cycle detection)
- **Comments** and free-form tag entry (idempotent resolve — re-using a name never creates duplicates)
- Search (case-insensitive), filters (status/priority/assignee/tag), sorting, pagination
- **Drag & drop** Kanban (`PATCH /api/tasks/{id}/move` with column re-numbering)

### 📊 Dashboard, Calendar & Activity
- Dashboard: total / done / overdue tasks, upcoming due dates, status & priority breakdowns, project progress, recent activity
- **Calendar view**: month/year picker, due dates as colored badges on day cells
- **Activity history (audit log)**: task/project/tag/member/import events, paginated
- Profile picture upload (base64, up to 2 MB)

### ⚙️ Settings page (`/settings`)
- **Language**: English / Türkçe / Español / Deutsch — browser language is auto-detected and saved on first visit; changeable anytime (Ant Design component localization + date formats follow the language)
- **Export**: download a project's tasks as **CSV** (flat table; subtasks/dependencies/comments merged into cells) or **JSON** (full nested structure)
- **Import**: upload a CSV export from **Jira / Trello / Linear / Asana** — the source is auto-detected from header signatures, column mapping and sample rows are previewed before anything is imported. Status/priority/assignee/tags are mapped intelligently; unmatched assignees are reported and skipped without aborting the import

### 🔌 API & MCP
- **REST API**: OpenAPI 3.0 schema + Swagger UI (all endpoints JWT-protected)
- **MCP server** (`POST /mcp`, Streamable HTTP, JSON-RPC 2.0, stateless): 8 tools — `list_workspaces`, `list_projects`, `list_tasks`, `get_task`, `create_task`, `move_task`, `add_comment`, `dashboard_stats`
- Ready-to-copy configurations for Claude and OpenAI Codex on the "API & MCP" page

### 🎨 UI
- Ant Design 5 based, responsive (mobile-friendly) layout
- **Dark / light mode** (one-click toggle)
- i18n: every UI string available in 4 languages
- Demo data seeded on first run

---

## Screenshots

> The UI runs in 4 languages; screenshots below show the Turkish locale.

| Sign in | Projects |
|---|---|
| ![Login](docs/screenshots/login.jpeg) | ![Projects](docs/screenshots/projects.jpeg) |

| Calendar | Activity |
|---|---|
| ![Calendar](docs/screenshots/calendar.jpeg) | ![Activity](docs/screenshots/activity.jpeg) |

| Members | Settings (language + export/import) |
|---|---|
| ![Members](docs/screenshots/members.jpeg) | ![Settings](docs/screenshots/settings.jpeg) |

| API & MCP |
|---|
| ![API & MCP](docs/screenshots/api-mcp.jpeg) |

---

## Tech Stack

| Layer | Technologies |
|---|---|
| Backend | .NET 10 Web API (ASP.NET Core), EF Core 10 + SQLite, JWT Bearer auth |
| Frontend | React 19, TypeScript, Vite, Ant Design 5, react-router-dom 7, @dnd-kit, i18next |
| Tests | xUnit + `WebApplicationFactory` (backend integration), Vitest + Testing Library (frontend) |

---

## Installation

Two options — **Docker (recommended, no prerequisites)** or **local dev**.

### Option A — Docker 🐳

Prerequisite: Docker Desktop only.

```bash
git clone https://github.com/masterxolos/taskforge.git
cd taskforge
docker compose up --build -d
```

Then open **http://localhost:5173** — the app, API, MCP endpoint and Swagger docs are all wired up:

| Service | URL |
|---|---|
| Web UI | http://localhost:5173 |
| REST API | http://localhost:5080/api |
| Swagger UI | http://localhost:5080/docs |
| MCP endpoint | http://localhost:5080/mcp |

The SQLite database lives in a Docker volume (`taskforge-data`) and is seeded automatically on first start — it survives container restarts and rebuilds. To reset it: `docker compose down -v`.

To stop: `docker compose down`.

**JWT signing key:** the key in `appsettings.json` is a public development key and is only used in Development/Testing. In any other environment (including Docker) a random key is generated on first start and stored in `Jwt:KeyFile` (Docker: `/data/jwt.key`, on the same volume as the database). To use your own key instead, set the `Jwt__Key` environment variable (at least 32 characters).

> The frontend container (nginx) proxies `/api`, `/mcp`, `/docs` and `/openapi` to the backend, so everything runs same-origin — no CORS configuration needed.

### Option B — Local development

Prerequisites:
- .NET SDK 10
- Node.js 20+ / npm

> **Note:** In the original build environment `dotnet` was not on the global PATH; a local SDK copy was used:
> ```powershell
> $env:Path = "C:\Users\Ozgur\AppData\Local\Temp\opencode\dotnet-sdk;$env:Path"
> ```

**1) Backend (http://localhost:5080)**

```powershell
dotnet run --project backend/src/TaskForge.Api
```

On first run the SQLite database (`backend/src/TaskForge.Api/taskforge.db`) is created and demo data is seeded. Delete that file for a clean start.

**2) Frontend (http://localhost:5173)**

```powershell
cd frontend
npm install   # first time only
npm run dev
```

Vite proxies `/api` requests to `http://localhost:5080`.

### Demo accounts

| Email | Password | Role (Acme Inc) |
|---|---|---|
| `demo@taskforge.dev` | `Demo1234!` | Admin |
| `alice@taskforge.dev` | `Demo1234!` | Member |
| `bob@taskforge.dev` | `Demo1234!` | Viewer |

> **Security note:** The JWT key in `appsettings.json` and the demo accounts are for development/demo purposes only — change them for any real deployment. The repository contains **no real secrets, API keys or credentials** (verified: no `.env` files, no tokens, demo passwords are PBKDF2-hashed at seed time).

---

## Resource Footprint — Why It's Lightweight

TaskForge is deliberately built for a **minimal footprint** (measured live, with demo data):

| Resource | Measured | Notes |
|---|---|---|
| Backend RAM | ~73 MB in-container (working set incl. shared runtime pages) | .NET 10 minimal surface: EF Core + JWT + MCP only, no background workers/services |
| Database | **2 MB single file** (`taskforge.db`) | SQLite is embedded — no separate DB server, service or port; setup = one command |
| Frontend | 1.6 MB JS bundle (~510 KB gzip), ~10 MB RAM in nginx | Static build; no server runtime needed |
| Docker images | backend 405 MB (build-time SDK dropped), frontend 104 MB (nginx:alpine) | Multi-stage builds; final images carry runtime only |
| Dependencies | 3 NuGet packages + React/antd | No external cache / message queue / container required |

**Lightweight design decisions:**
- **SQLite + EF Core**: a single-file embedded database instead of a separate DB process (a typical PostgreSQL setup alone consumes ~300-400 MB extra RAM); same provider code switches to PostgreSQL in production with one config line.
- **Stateless backend**: no server-side session state (JWT); MCP endpoints are stateless JSON-RPC — horizontal scaling needs no stateful infrastructure.
- **Hand-rolled RFC 4180 CSV parser**: even the import feature adds no external dependency (no CsvHelper etc.).
- **Swagger UI served from a local package**: no CDN/internet dependency, no cold-start fetch.
- **Single process**: REST API + MCP + OpenAPI + auth all run in one process — one container, minimal orchestration.

> Note: .NET working-set numbers include shared runtime pages; the app's actual private memory is ~70 MB and is returned to the OS by GC when idle.

---

## Tests

```powershell
# Backend integration tests (126 tests)
dotnet test backend/tests/TaskForge.Api.Tests --nologo

# Frontend unit/component tests (75 tests)
cd frontend; npm run test
```

Backend tests use an isolated temporary SQLite file + `WebApplicationFactory` per test class (`SeedOnStartup=false`).

## Project Structure

```
├── docker-compose.yml        # backend + frontend (nginx) with a persistent DB volume
├── Dockerfile                # backend: multi-stage .NET 10 SDK → aspnet runtime
├── Dockerfile.frontend       # frontend: node build → nginx:alpine + API proxy
├── backend/
│   ├── TaskForge.slnx
│   ├── src/TaskForge.Api/    # Web API: Models, Data, Dtos, Services, Controllers, Middleware
│   └── tests/TaskForge.Api.Tests # xUnit integration tests
└── frontend/
    └── src/
        ├── api/       # axios client + endpoint wrappers + types (+ importExport)
        ├── context/   # AuthContext, WorkspaceContext, ThemeContext
        ├── components/# AppLayout, KanbanBoard, TaskCard, TaskModal...
        ├── i18n/      # i18next setup + en/tr/es/de locale files
        ├── pages/     # Login, Register, Dashboard, Projects, Board, Calendar, Activity, Members, ApiMcp, Settings
        └── utils/     # date/color helpers (+ tests)
```

## API & MCP

### REST API (OpenAPI / Swagger)

- **Swagger UI:** http://localhost:5080/docs — try every endpoint interactively.
- **OpenAPI 3.0 schema:** http://localhost:5080/openapi/v1.json
- All `/api/*` endpoints are JWT-protected (`Authorization: Bearer <token>`).

### MCP server (Claude integration)

The backend also hosts an **MCP (Model Context Protocol)** server: `POST http://localhost:5080/mcp`
(Streamable HTTP transport, JSON-RPC 2.0, stateless; same JWT authorization applies).

Tools (8): `list_workspaces`, `list_projects`, `list_tasks`, `get_task`, `create_task`,
`move_task`, `add_comment`, `dashboard_stats`.

**Add to Claude:**

1. Open the **API & MCP** page in the app (http://localhost:5173/api-mcp) — ready-to-use config with your session token is there.
2. Open Claude → Settings → Connectors → **Add custom connector**.
3. URL: `http://localhost:5080/mcp` · Auth: **Custom header** → `Authorization: Bearer <token>`.

Example `claude_desktop_config.json` for Claude Desktop / other clients (copyable from the API & MCP page):

```json
{
  "mcpServers": {
    "taskforge": {
      "url": "http://localhost:5080/mcp",
      "headers": { "Authorization": "Bearer <JWT>" }
    }
  }
}
```

**Add to OpenAI Codex:** append the snippet to `~/.codex/config.toml` (copyable from the API & MCP page) and restart Codex:

```toml
[mcp_servers.taskforge]
url = "http://localhost:5080/mcp"

[mcp_servers.taskforge.http_headers]
Authorization = "Bearer <JWT>"
```

Alternative: use `bearer_token_env_var = "TASKFORGE_TOKEN"` instead of embedding the token. Verify with `codex mcp list`.

## Export / Import & Multi-Language (Settings page)

The **Settings** page (`/settings`, in the left menu) has three sections:

1. **Language** — English / Türkçe / Español / Deutsch. Browser language is detected and saved on first visit; change it here anytime (Ant Design component localization and date formats follow the language).
2. **Export** — download the selected project's tasks as CSV (flat table; subtasks/dependencies/comments merged into cells) or JSON (full structure). Endpoint: `GET /api/projects/{id}/export?format=csv|json`.
3. **Import** — upload a CSV file; the source is auto-detected (**Jira / Trello / Linear / Asana / Generic CSV**), column mapping and sample rows are previewed, then it is imported into the target project. Status/priority/assignee/tag fields are mapped intelligently; unmatched assignees are skipped and reported. Endpoints: `POST /api/import/preview`, `POST /api/import` (Admin/Member; max 500 rows).

Example Jira CSV headers are enough: `Issue Key,Summary,Status,Priority,Assignee,Labels,Description`.

Detailed delivery report: [REPORT.md](REPORT.md) · Plan & technical decisions: [PLAN.md](PLAN.md)