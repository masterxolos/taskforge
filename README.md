# TaskForge

> GitHub: https://github.com/masterxolos/taskforge

Linear/Trello benzeri, workspace bazlı proje yönetim uygulaması: Kanban panosu, görevler/alt görevler/bağımlılıklar, yorumlar, aktivite geçmişi, dashboard istatistikleri, takvim görünümü, rol tabanlı yetkilendirme + OpenAPI/Swagger ve MCP sunucusu (Claude entegrasyonu).

## Teknoloji Yığını

| Katman | Teknolojiler |
|---|---|
| Backend | .NET 10 Web API (ASP.NET Core), EF Core 10 + SQLite, JWT Bearer auth |
| Frontend | React 19, TypeScript, Vite, Ant Design 5, react-router-dom 7, @dnd-kit |
| Test | xUnit + `WebApplicationFactory` (backend entegrasyon), Vitest + Testing Library (frontend) |

## Çalıştırma

### Ön koşullar
- .NET SDK 10 (bu depoda sistem geneline kurulmadı; yerel kopya aşağıdaki gibi PATH'e eklenir)
- Node.js 20+ / npm

> **Not:** Bu ortamda `dotnet` global PATH'te değil. PowerShell'de her oturumda:
> ```powershell
> $env:Path = "C:\Users\Ozgur\AppData\Local\Temp\opencode\dotnet-sdk;$env:Path"
> ```

### 1) Backend (http://localhost:5080)

```powershell
$env:Path = "C:\Users\Ozgur\AppData\Local\Temp\opencode\dotnet-sdk;$env:Path"
dotnet run --project backend/src/TaskForge.Api
```

İlk çalıştırmada SQLite veritabanı (`backend/src/TaskForge.Api/taskforge.db`) oluşturulur ve demo verisi seed edilir. Temiz başlangç için bu dosyayı silmeniz yeterli.

### 2) Frontend (http://localhost:5173)

```powershell
cd frontend
npm install   # ilk seferde
npm run dev
```

Vite, `/api` isteklerini `http://localhost:5080`'a proxy'ler.

### Demo hesapları

| E-posta | Şifre | Rol (Acme Inc) |
|---|---|---|
| `demo@taskforge.dev` | `Demo1234!` | Admin |
| `alice@taskforge.dev` | `Demo1234!` | Member |
| `bob@taskforge.dev` | `Demo1234!` | Viewer |

> **Güvenlik notu:** `appsettings.json` içindeki JWT anahtarı ve demo hesapları yalnızca geliştirme/demo amaçlıdır; gerçek dağıtımda değiştirilmelidir.

## Testler

```powershell
# Backend entegrasyon testleri (83 test)
dotnet test backend/tests/TaskForge.Api.Tests --nologo

# Frontend birim/bileşen testleri (54 test)
cd frontend; npm run test
```

Backend testleri her sınıf için izole geçici SQLite dosyası + `WebApplicationFactory` kullanır (`SeedOnStartup=false`).

## Yapı

```
backend/
├── TaskForge.slnx
├── src/TaskForge.Api/        # Web API: Models, Data, Dtos, Services, Controllers, Middleware
└── tests/TaskForge.Api.Tests # xUnit entegrasyon testleri
frontend/
└── src/
    ├── api/       # axios client + endpoint sarmalayıcıları + tipler
    ├── context/   # AuthContext, WorkspaceContext, ThemeContext
    ├── components/# AppLayout, KanbanBoard, TaskCard, TaskModal...
    ├── pages/     # Login, Register, Dashboard, Projects, Board, Calendar, Activity, Members
    └── utils/     # tarih/renk/etiket yardımcıları (+ testleri)
```

## API & MCP

### REST API (OpenAPI / Swagger)

- **Swagger UI:** http://localhost:5080/docs — tüm uçları etkileşimli deneyin.
- **OpenAPI 3.0 şeması:** http://localhost:5080/openapi/v1.json
- Tüm `/api/*` uçları JWT korumalıdır (`Authorization: Bearer <token>`).

### MCP sunucusu (Claude entegrasyonu)

Backend, **MCP (Model Context Protocol)** sunucusu da barındırır: `POST http://localhost:5080/mcp`
(Streamable HTTP transport, JSON-RPC 2.0, stateless; aynı JWT yetkilendirmesi geçerlidir).

Sunulan araçlar (8): `list_workspaces`, `list_projects`, `list_tasks`, `get_task`, `create_task`,
`move_task`, `add_comment`, `dashboard_stats`.

**Claude'a ekleme:**

1. Uygulamada **API & MCP** sayfasını açın (http://localhost:5173/api-mcp) — oturumunuzun token'ı ile hazır yapılandırma oradadır.
2. Claude'u açın → Settings → Connectors → **Add custom connector**.
3. URL: `http://localhost:5080/mcp` · Auth: **Custom header** → `Authorization: Bearer <token>`.

Claude Desktop / diğer istemciler için `claude_desktop_config.json` örneği (API & MCP sayfasından kopyalanabilir):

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

**OpenAI Codex'e ekleme:** `~/.codex/config.toml` dosyasına snippet'i ekleyin (API & MCP sayfasından kopyalanabilir) ve Codex'i yeniden başlatın:

```toml
[mcp_servers.taskforge]
url = "http://localhost:5080/mcp"

[mcp_servers.taskforge.http_headers]
Authorization = "Bearer <JWT>"
```

Alternatif: token'ı config'e gömmek yerine `bearer_token_env_var = "TASKFORGE_TOKEN"` kullanabilirsiniz. Doğrulama: `codex mcp list`.

## Özellikler (özet)

- JWT auth: kayıt/giriş; rol tabanlı yetki (Admin/Member/Viewer) hem backend'de (`IWorkspaceAccessService`) hem frontend'de
- Workspace izolasyonu: üye olunmayan workspace'lere erişim 404 (varlık sızıntısı yok)
- Projeler, görevler (öncelik/durum/atama/deadline/etiket), alt görevler, bağımlılıklar (döngü reddi 409)
- Kanban drag-drop (`PATCH /api/tasks/{id}/move`), arama/filtre/sıralama, sayfalama
- Yorumlar, aktivite geçmişi (audit log), dashboard istatistikleri, takvim görünümü
- Dark/light mode, responsive antd arayüzü, demo verisi
- OpenAPI/Swagger dokümantasyonu + MCP sunucusu (Claude ve Codex entegrasyonu) ve "API & MCP" sayfası

Ayrıntılı teslim raporu: [REPORT.md](REPORT.md) · Plan ve teknik kararlar: [PLAN.md](PLAN.md)