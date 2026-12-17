# TaskForge — Proje Yönetim Uygulaması Planı

> Linear/Trello benzeri, workspace bazlı proje yönetim uygulaması.
> Bu dosya proje ilerledikçe güncellenir. Görev durumları: `[ ]` bekliyor, `[~]` devam ediyor, `[x]` tamamlandı.

## 1. Teknoloji Yığını

| Katman | Teknolojiler |
|---|---|
| Backend | .NET 10 Web API (ASP.NET Core), EF Core 10 + SQLite, JWT Bearer auth |
| Frontend | React 19, TypeScript, Vite, Ant Design 5, react-router-dom, @dnd-kit (kanban DnD) |
| Test | xUnit + Microsoft.AspNetCore.Mvc.Testing (backend entegrasyon testleri), Vitest + Testing Library (frontend) |

## 2. Dizin Yapısı

```
opencode-test/
├── PLAN.md                  # bu dosya
├── README.md                # çalıştırma talimatları
├── REPORT.md                # teslim raporu
├── backend/
│   ├── TaskForge.sln
│   ├── src/TaskForge.Api/       # Web API + EF Core + JWT
│   └── tests/TaskForge.Api.Tests/  # xUnit entegrasyon testleri (in-memory SQLite)
└── frontend/
    ├── package.json, vite.config.ts, tsconfig*.json, index.html
    └── src/
        ├── api/       # axios client + endpoint sarmalayıcıları + tipler
        ├── context/   # AuthContext, ThemeContext
        ├── components/# Layout, KanbanBoard, TaskCard, TaskModal, ...
        ├── pages/     # Login, Register, Dashboard, Board, Calendar, Activity, Members...
        └── utils/     # tarih, renk, etiket yardımcıları (+ testleri)
```

## 3. Veri Modeli (EF Core)

- **User**: Id, Email (unique), PasswordHash, DisplayName, CreatedAt
- **Workspace**: Id, Name, Description, OwnerId→User, CreatedAt
- **WorkspaceMember**: Id, WorkspaceId, UserId, Role (`Admin|Member|Viewer`) — (WorkspaceId,UserId) unique index
- **Project**: Id, WorkspaceId, Name, Description, Color, Status (`Active|Paused|Completed`), CreatedById, CreatedAt, UpdatedAt
- **TaskItem**: Id, ProjectId, Title, Description, Status (`Backlog|Todo|InProgress|Done`), Priority (`Low|Medium|High|Urgent`), AssigneeId?→User, DueDate?, OrderIndex (kanban sırası), CreatedById, CreatedAt, UpdatedAt
- **Subtask**: Id, TaskItemId, Title, IsCompleted — hafif alt görev checklist'i
- **TaskDependency**: Id, TaskId, DependsOnTaskId — "TaskId, DependsOnTaskId'ye bağımlıdır"; circular engeli servis katmanında
- **Tag**: Id, WorkspaceId, Name, Color — (WorkspaceId,Name) unique
- **TaskTag**: TaskItemId, TagId (composite PK)
- **Comment**: Id, TaskItemId, AuthorId→User, Content, CreatedAt
- **ActivityLog**: Id, WorkspaceId, ProjectId?, TaskItemId?, UserId, Action (enum: `TaskCreated|TaskUpdated|TaskDeleted|TaskMoved|CommentAdded|...`), Details (JSON), CreatedAt

**Indexler:** TaskItem(ProjectId,Status,OrderIndex), TaskItem(AssigneeId), TaskItem(DueDate), Comment(TaskItemId,CreatedAt), ActivityLog(WorkspaceId,CreatedAt desc), WorkspaceMember(UserId), Project(WorkspaceId), Tag(WorkspaceId,Name) unique.

## 4. Yetkilendirme Matrisi (workspace rolü bazlı)

| İşlem | Admin | Member | Viewer |
|---|:-:|:-:|:-:|
| Workspace okuma / üye listesi | ✅ | ✅ | ✅ |
| Proje oluşturma/düzenleme/silme | ✅ | ✅ (silme ❌) | ❌ |
| Görev CRUD + taşıma + yorum | ✅ | ✅ | ❌ |
| Üye ekleme/rol değiştirme/çıkarma | ✅ | ❌ | ❌ |
| Workspace silme | ✅ (sahibi) | ❌ | ❌ |

- JWT: `sub`=userId, `email`, `name` claim'leri; 12 saat geçerlilik.
- Backend'de her workspace endpoint'inde `IWorkspaceAccessService` ile rol kontrolü; frontend'de buton/görünürlük kontrolü (ikinci katman).
- Workspace veri izolasyonu: tüm sorgular `workspaceId` + üyelik filtresinden geçer; başka workspace'e erişim 404/403.

## 5. API Sözleşmesi (özet — ayrıntı kodda)

```
POST   /api/auth/register | /api/auth/login        → { token, user }
GET    /api/auth/me                                → user
GET    /api/workspaces                             → benim workspace'lerim
POST/PUT/DELETE /api/workspaces[/{id}]
GET/POST      /api/workspaces/{id}/members         PUT/DELETE .../members/{memberId}
GET    /api/projects?workspaceId=                  POST /api/projects
GET/PUT/DELETE  /api/projects/{id}
GET    /api/tasks?projectId&status&priority&assigneeId&tagIds&search&sortBy&sortDir&page&pageSize
POST   /api/tasks                                  GET/PUT/DELETE /api/tasks/{id}
PATCH  /api/tasks/{id}/move        { status, orderIndex }        (kanban drag-drop)
GET    /api/tasks/{id}/subtasks                    POST /api/tasks/{id}/subtasks
PUT/DELETE /api/subtasks/{id}
POST   /api/tasks/{id}/dependencies { dependsOnTaskId }   DELETE /api/dependencies/{id}
GET/POST  /api/tasks/{id}/comments                 DELETE /api/comments/{id}
GET    /api/tags?workspaceId=                      POST /api/tags
POST   /api/tags/resolve                           → adları çözer (var olanı eşleştirir, yenisini oluşturur)
GET    /api/workspaces/{id}/activity?page&pageSize
GET    /api/dashboard/stats?workspaceId=           → durum/priorite dağılımı, gecikmiş, yaklaşan deadline'lar, proje ilerlemeleri, son aktiviteler
GET    /api/projects/{id}/export?format=csv|json   → proje görevlerini dışa aktar (CSV düz tablo / JSON tam yapı; üye-only)
POST   /api/import/preview                         → CSV analiz: kaynak algılama (Jira/Trello/Linear/Asana/Generic), kolon eşlemesi, örnek satırlar, uyarılar
POST   /api/import                                 → hedef projeye içe aktarma (Admin/Member; max 500 satır)
```

Tüm listelerde pagination: `{ items, totalCount, page, pageSize, totalPages }`. Hatalar RFC7807 ProblemDetails + doğrulama hataları 400 `errors` dictionary.

## 6. Frontend Sayfaları

- **Login / Register** — antd form, JWT localStorage
- **Dashboard** — workspace istatistik kartları, durum/priorite grafikleri (basit bar/progress), yaklaşan deadline'lar, son aktiviteler
- **Board (Kanban)** — 4 kolon (Backlog/Todo/InProgress/Done), @dnd-kit ile sürükle-bırak → `PATCH /move`, görev kartında öncelik rozeti, atanan kişi, deadline, etiketler, alt görev ilerlemesi; arama/filtre/sıralama çubuğu
- **Task Modal** — oluşturma/düzenleme: başlık, açıklama, durum, öncelik, atama, deadline, etiketler, alt görevler, bağımlılıklar (ekle/kaldır), yorumlar
- **Calendar** — ay görünümü, deadline'ları olan görevler gün hücrelerinde (antd Calendar)
- **Activity** — workspace aktivite akışı (pagination)
- **Members** — üye listesi, davet (email ile mevcut kullanıcı ekleme), rol değiştirme, çıkarma (Admin)
- **Projects** — proje kartları, oluşturma/düzenleme
- **Settings** (`/settings`) — dil seçici (EN/TR/ES/DE), proje dışa aktarma (CSV/JSON indirme), Jira/Trello/Linear/Asana CSV içe aktarma (dosya yükle → önizleme: algılanan kaynak + kolon eşlemesi + örnek satırlar + uyarılar → içe aktar → sonuç özeti)
- **i18n** — i18next/react-i18next; ilk girişte tarayıcı dili algılanır ve localStorage'a kaydedilir (`taskforge_lang`), sonra Ayarlar'dan değiştirilebilir; antd ConfigProvider locale + dayjs yerelleşmesi dile bağlı
- Layout: sol sidebar (workspace seçici + navigasyon), üst bar (kullanıcı menüsü, dark/light toggle)
- Dark/light mode: antd ConfigProvider theme algorithm + localStorage kalıcılığı

## 7. Test Planı

**Backend (≥30 xUnit entegrasyon testi, in-memory SQLite + WebApplicationFactory):**
auth (register/login/me/yanlış şifre/çift kayıt), workspace CRUD + izolasyon, rol matrisi (Viewer yazamaz, Member üye yönetemez...), proje CRUD, görev CRUD + pagination + filtre/sıralama/arama, kanban move, alt görevler, bağımlılık ekleme + **circular dependency reddi**, yorumlar, aktivite log kaydı, dashboard stats, 401/403 durumları, validation hataları.

**Frontend (≥15 Vitest testi):**
utils (tarih biçimleme, öncelik/durum renk+etiketleri, sayfalama helper), api client interceptor mantığı, TaskCard render, StatusBadge/PriorityTag, Kanban kolon mantığı (orderIndex hesaplama), AuthContext reducer'ı, EmptyState/Loading bileşenleri.

## 8. Görev Listesi

### Faz 0 — Ortam
- [x] Node.js v24 + npm kontrolü
- [x] .NET SDK 10 kurulumu (yerel, `dotnet-install.ps1` → geçici alan; sistem geneli değil) — SDK 10.0.405
- [x] NuGet/npm erişim doğrulama

### Faz 1 — Backend
- [x] Proje iskeleti + solution (.slnx) + paketler (JwtBearer, Sqlite 10.0.16; NU1903 güvenlik uyarısı Bcl.Cryptography 10.0.16 pin ile çözüldü)
- [x] Entities + DbContext + indexler + EnsureCreated + DemoSeeder
- [x] Auth: register/login/me, JWT üretimi, PasswordHasher
- [x] WorkspaceAccessService (rol kontrolü) + middleware exception handling + validation davranışı
- [x] WorkspacesController + members
- [x] ProjectsController
- [x] TasksController (+move, subtasks, dependencies+circular kontrol, comments)
- [x] TagsController, ActivityController, DashboardController
- [x] `dotnet build` yeşil (0 hata, 0 uyarı)

### Faz 2 — Frontend
- [x] Vite + React 19 + TS + antd iskeleti, router, API client (axios + interceptor) — subagent tamamladı
- [x] AuthContext + Login/Register sayfaları
- [x] AppLayout (sidebar, workspace seçici, theme toggle)
- [x] Dashboard sayfası
- [x] Kanban board (dnd-kit) + TaskCard + filtre/arama/sıralama
- [x] TaskModal (tüm alanlar, alt görevler, bağımlılıklar, yorumlar)
- [x] Calendar, Activity, Members, Projects sayfaları
- [x] `npm run build` + `tsc --noEmit` yeşil
- [x] Entegrasyon düzeltmeleri: WorkspaceProvider route'lara sarıldı, `/` → `/dashboard` yönlendirmesi eklendi

### Faz 3 — Testler
- [x] Backend xUnit testleri (≥30) → **65/65 geçti** (WebApplicationFactory + izole SQLite); MCP + profil/etiket testleriyle **83/83**
- [x] Frontend Vitest testleri (≥15) → **54/54 geçti** (9 dosya)

### Faz 4 — Entegrasyon + Teslim
- [x] Backend'i ayağa kaldır, frontend'den uçtan uca akış doğrula (login→dashboard→board→calendar→activity→members; API smoke testleri)
- [x] README.md (çalıştırma talimatları), REPORT.md (özellikler, test sonuçları, kararlar, eksikler)

### Faz 5 — API & MCP + GitHub Yayını
- [x] OpenAPI entegrasyonu: built-in `AddOpenApi`/`MapOpenApi` → `/openapi/v1.json`; Swagger UI (`Swashbuckle.AspNetCore.SwaggerUi` 11.0.1) → `/docs`
- [x] MCP sunucusu: `POST /mcp` (Streamable HTTP, JSON-RPC 2.0, stateless, JWT korumalı) — 8 araç (list_workspaces, list_projects, list_tasks, get_task, create_task, move_task, add_comment, dashboard_stats); REST ile aynı iş kuralları/rol kontrolleri
- [x] MCP testleri: 10 xUnit testi (initialize, tools/list, 401, tools/call round-trip, unknown tool -32601, izolasyon, notification 202, yanlış-tip argüman → isError, yanlış-tip method → -32600) → **75/75 yeşil**
- [x] Frontend "API & MCP" sayfası (`/api-mcp`): Swagger/OpenAPI bağlantıları, MCP URL kopyala, canlı bağlantı testi (tools/list), Claude Desktop config JSON kopyala, tek tuşla Claude'u açma
- [x] README/PLAN/REPORT güncellendi (API & MCP bölümü)
- [x] Git repo + GitHub'a yayın → https://github.com/masterxolos/taskforge (public, `main`)

### Faz 6 — Kullanıcı geri bildirimi: düzeltmeler + iyileştirmeler
- [x] **Kök neden bulgu:** antd v5 statik `message` API'si React 19 ile sessizce çalışmıyor (resmi uyumluluk sorunu) → tüm toast'lar görünmüyordu; `@ant-design/v5-patch-for-react-19` ile 42 çağrı noktasının tamamı tek satırla düzeltildi
- [x] Board workspace geçiş hatası: URL'deki `projectId` yeni workspace'in proje listesiyle doğrulanır; geçersizse ilk projeye düşer, eski board gösterilmez (benzer tarama: diğer sayfalar selectedId bağımlı → etkilenmiyor)
- [x] Üye ekleme: kayıtsız e-posta artık modal içinde kalıcı kırmızı uyarı gösterir (toast'a güven yok); backend 400 mesajı aynen yansır
- [x] MCP'ye Codex desteği: `~/.codex/config.toml` snippet'i (`[mcp_servers.taskforge]` + `http_headers.Authorization`) kopyalanabilir; `bearer_token_env_var` alternatifi notu
- [x] Workspace oluşturma: isim alanı default "my first project" ile gelir; header'a her zaman erişilebilir "+" butonu eklendi
- [x] Görev modalına "Assign to me" link butonu (assignee select'in altında, UI düzeni korunarak)
- [x] Etiketler: Select `mode="tags"` + virgül ayraç — serbest ad Enter/comma ile eklenir, mevcutlar dropdown'da listelenir; kaydetmede `/api/tags/resolve` idempotent çözer (var olanı eşleştirir, yenisini oluşturur)
- [x] Profil fotoğrafı: base64 data URL `Users.Avatar` kolonunda (SQLite ALTER TABLE migrasyonu ile mevcut DB'ye eklenir); header avatar + modal yükleme/kaldırma; `/auth/me/avatar` ucu; açılışta `/auth/me` senkronu
- [x] Testler: backend **83/83** (+8: avatar 5, tag resolve 3), frontend **54/54**

### Faz 7 — Dışa/içe aktarma + çoklu dil (EN/TR/ES/DE)
- [x] **Export**: `GET /api/projects/{id}/export?format=csv|json` — CSV'de alt görevler/bağımlılıklar/yorumlar hücre içinde birleştirilir (`[x]`/`[ ]` işaretleri); JSON tam yapı (camelCase + string enum'lar); Content-Disposition dosya adı; üye-only (üye olmayan 404)
- [x] **Import**: `POST /api/import/preview` + `POST /api/import` — RFC 4180 CSV parser (bağımlılıksız, `Services/CsvParser.cs`); başlık imzalarından kaynak algılama (Jira/Trello/Linear/Asana/Generic); kolon eşleme aday listeleri + prefix fallback; durum/priorite anahtar-kelime sezgileri; çoklu tarih formatları; atanan kişi workspace üyeleriyle case-insensitive eşleşme (eşleşmeyenler sayılır, görev yine oluşturulur); etiketler idempotent resolve (`ITagService.ResolveAsync`); max 500 satır / ~2 MB; aktivite log'u `TaskImported`
- [x] **Frontend Settings sayfası** (`/settings` + sidebar menüsü): dil kartı, export kartı (proje seçici + CSV/JSON blob indirme), import kartı (Upload.Dragger → önizleme tablosu/eşleme/uyarılar → sonuç özeti)
- [x] **i18n altyapısı**: i18next + react-i18next; `src/i18n/index.ts` (tarayıcı dili algılama → ilk açılışta KAYDETME, fallback EN); 4 yerel dosya (en/tr/es/de — tr/es/de çeviri alt-ajanlarıyla üretildi, anahtar yapısı birebir aynı doğrulandı); tüm sayfa/bileşenler `useTranslation()` ile kaplandı; labels.ts'te sabit metinler → i18n anahtarları (renkler kodda kaldı); antd locale + dayjs locale dil değişimine bağlı
- [x] Testler: backend **126/126** (+43: CsvParser, eşleme sezgileri, export CSV/JSON yapısı ve kaçışlar, Jira import uçtan uca, preview kaynak algılama, yetki 401/403/404), frontend **75/75** (+21: i18n algılama/kalıcılık, fileNameFromDisposition/exportProject/triggerDownload, Settings sayfası dil+export+import akışları)
- [x] `tsc --noEmit` + `npm run build` yeşil; canlı tarayıcı doğrulaması (dil değiştirme, export indirme, import önizleme/çalıştırma)

## 9. Teknik Kararlar

1. **SQLite + EnsureCreated**: Migration aracı (dotnet-ef global tool) gerektirmez; şema modelden üretilir, indexler OnModelCreating'de tanımlı. Demo amaçlı yeterli.
2. **DataAnnotations validation** + merkezi `ValidationProblemDetails`: ek bağımlılık yok, ModelState otomatik 400 döner.
3. **PasswordHasher<T>** (Microsoft.Extensions.Identity.Core): BCrypt'e gerek kalmadan standart, güvenli hash.
4. **Rol kontrolü servis katmanında** (`IWorkspaceAccessService`): controller'lar inceltir, test edilebilirlik artar.
5. **Circular dependency**: bağımlılık eklenirken DependsOnTaskId'den başlanarak graf yürünür (DFS); hedefe ulaşılıyorsa 409/400.
6. **Kanban sırası**: kolon içinde `OrderIndex` float/int; drop edilen konumun iki komşusu arasına yerleştirme, gerekirse kolon yeniden numaralama (PATCH /move).
7. **@dnd-kit** kanban için: React 19 uyumlu, bakımlı, HTML5 drag-drop'a göre touch destekli.
8. **State yönetimi**: Context + hook'lar (Redux gereksiz); veri çekme axios sarmalayıcıları + basit `useQuery` benzeri hook'lar.
9. **Demo verisi**: DB boşsa otomatik seed — demo kullanıcısı, workspace, projeler, görevler, yorumlar, etiketler, aktiviteler.
10. **Enum'lar JSON'da string** (`JsonStringEnumConverter` hem sunucuda hem test istemcisinde): frontend tipleriyle uyum; test tarafında paylaşılan `JsonSerializerOptions` ile eşitlendi.
11. **Seed sırası**: FK referansları (OwnerId, TaskItemId) kullanılan varlıklar önce kaydedilir — EF Core unsaved entity Id'leri 0 bırakır ve FK ihlali üretir.
12. **Arama case-insensitive**: SQLite'ta `string.Contains` → `instr()` (büyük/küçük harfe duyarlı); iki taraf da `ToLower()` ile normalize edilir.
13. **JWT anahtarı testlerde override edilmez**: Program.cs anahtarı Build öncesi okur, TokenService istek sırasında okur; override imza uyuşmazlığı (401) yaratıyordu.
14. **Workspace listesi sorgusu**: OrderBy, DTO projeksiyonundan önce entity alanına uygulanır (EF Core record+subquery'li OrderBy'yi çeviremez).
15. **OpenAPI built-in + Swagger UI**: .NET 9+'ın yerel `AddOpenApi`/`MapOpenApi` desteği şemayı üretir (`Microsoft.AspNetCore.OpenApi` paketi); UI için Swashbuckle.AspNetCore.SwaggerUi (assets lokal servis edilir, CDN gerektirmez).
16. **MCP stateless JSON-RPC**: Her `POST /mcp` bağımsız işlenir (session id/SSE yok) — ölçekleme ve test kolaylığı; MCP spec'in notification'ları için 202 Accepted döner. Yetkilendirme REST ile aynı JWT akışıdır; araçlar `IWorkspaceAccessService` rol kurallarına saygı duyar, hata durumları JSON-RPC `isError: true` ile döner (HTTP 500 değil).
17. **MCP araç uygulamaları controller'ları tekrarlamaz**: aynı servisler (`ITaskOperationsService`, `IActivityLogService`) kullanılır; aktivite logları MCP üzerinden yapılan değişikliklerde de yazılır.
18. **CSV parser el yazımı (RFC 4180)**: tırnaklı alanlar, kaçışlanmış çift tırnak, CRLF/LF satır sonları desteklenir; harici NuGet bağımlılığı eklenmez. Import'ta kaynak algılama başlık imzalarından yapılır (ör. "issue key" → Jira), eşleme aday kolon listeleriyle çözülür — kullanıcıdan manuel eşleme istenmez, yalnızca önizleme gösterilir.
19. **Import'ta hata toleransı**: tek satırdaki sorun (örn. eşleşmeyen atanan kişi) tüm içe aktarmayı durdurmaz; satır atlanır/sayılır ve sonuç özetinde raporlanır. Max 500 satır + ~2 MB içerik sınırı bellek koruması için.
20. **i18n'de EN taban dil**: mevcut tüm UI metinleri İngilizce olduğu için en.json kaynak dosyası olarak yazıldı; tr/es/de alt-ajanlarla çevrildi ve anahtar yapısı birebir doğrulandı (eksik/fazla anahtar testle engellenir). Dil tercihi localStorage'da (`taskforge_lang`); ilk açılışta tarayıcı dili algılanıp kaydedilir, desteklenmeyen dilde EN'e düşülür (fallback KAYDEDİLMEZ — sonraki açılışta yeniden denenir).