# TaskForge

> GitHub: https://github.com/masterxolos/taskforge

Linear/Trello benzeri, **workspace bazlı proje yönetim uygulaması**. Kanban panosu, görevler (alt görevler, bağımlılıklar, etiketler, yorumlar), aktivite geçmişi, dashboard istatistikleri, takvim görünümü, rol tabanlı yetkilendirme, **OpenAPI/Swagger + MCP sunucusu** (Claude/Codex entegrasyonu), **CSV dışa/içe aktarma** (Jira/Trello/Linear/Asana) ve **4 dilli arayüz** (EN/TR/ES/DE).

| Panel (Dashboard) | Kanban Panosu |
|---|---|
| ![Dashboard](docs/screenshots/dashboard.jpeg) | ![Kanban Board](docs/screenshots/board.jpeg) |

---

## Özellikler

### 🔐 Kimlik doğrulama ve roller
- JWT tabanlı kayıt / giriş; parola hash'leme
- Workspace başına **3 rol**: **Admin** (her şey + üye yönetimi), **Member** (görev/proje yazma), **Viewer** (salt okuma)
- Yetkilendirme hem backend'de (`IWorkspaceAccessService`) hem frontend'de uygulanır
- Non-member erişimi **404** döner (varlık sızıntısı yok); merkezi exception middleware'i (400/403/404/409)

### 🗂️ Workspace'ler ve projeler
- Çoklu workspace; her kullanıcı birden fazla workspace'e üye olabilir
- Workspace oluşturma, üye ekleme/rol değiştirme/çıkarma, üye listesi
- Projeler: renk, açıklama, durum, görev sayısı ve tamamlanma yüzdesi
- Workspace veri izolasyonu: sorgular her zaman üye olunmuş workspace ile sınırlı

### ✅ Görevler
- Başlık, açıklama, durum (Bekleme/Yapılacak/Devam/Tamamlandı), öncelik (Düşük/Orta/Yüksek/Acil), atama, deadline, etiketler
- **Alt görevler** ve tamamlanma progress bar'ı
- **Bağımlılıklar** — döngü oluşturan bağımlılık **409** ile reddedilir (DFS tabanlı circular kontrol)
- **Yorumlar** ve serbest etiket girişi (idempotent resolve — aynı ad tekrarlanınca yeni kopya oluşturmaz)
- Arama (case-insensitive), filtre (durum/öncelik/atanan/etiket), sıralama, sayfalama
- Kanban'da **drag & drop** ile kolon değiştirme (`PATCH /api/tasks/{id}/move` — kolon yeniden numaralama ile)

### 📊 Panel, takvim ve aktivite
- Dashboard: toplam/tamamlanan/gecikmiş görevler, yaklaşan deadline'lar, durum ve öncelik dağılımları, proje ilerlemeleri, son aktiviteler
- **Takvim görünümü**: ay/yıl seçici, deadline'ların gün hücrelerinde renkli rozetleri
- **Aktivite geçmişi (audit log)**: görev/proje/etiket/üye/import olaylarının zaman içindeki kaydı, sayfalı
- Profil fotoğrafı yükleme (base64, maks 2 MB)

### ⚙️ Ayarlar sayfası (`/settings`)
- **Dil**: English / Türkçe / Español / Deutsch — ilk açılışta tarayıcı dili algılanır ve kaydedilir; sonradan değiştirilebilir (antd bileşen yerelleştirmesi + tarih biçimleri de dile uyar)
- **Dışa aktarma**: proje görevlerini **CSV** (düz tablo; alt görevler/bağımlılıklar/yorumlar hücre içinde) veya **JSON** (tam yapı) olarak indir
- **İçe aktarma**: **Jira / Trello / Linear / Asana** CSV dışa aktarımlarını yükle — kaynak başlık imzalarından otomatik algılanır, kolon eşlemesi ve örnek satırlar önizlenir, sonra hedef projeye aktarılır. Durum/priorite/atanan/etiket akıllı eşlenir; eşleşmeyen atananlar raporlanarak atlanır (içe aktarma durmaz)

### 🔌 API & MCP
- **REST API**: OpenAPI 3.0 şeması + Swagger UI (tüm uçlar JWT korumalı)
- **MCP sunucusu** (`POST /mcp`, Streamable HTTP, JSON-RPC 2.0, stateless): 8 araç — `list_workspaces`, `list_projects`, `list_tasks`, `get_task`, `create_task`, `move_task`, `add_comment`, `dashboard_stats`
- Claude ve OpenAI Codex için hazır yapılandırmalar "API & MCP" sayfasında tek tıkla kopyalanabilir

### 🎨 Arayüz
- Ant Design 5 tabanlı, responsive (mobil uyumlu) düzen
- **Dark / light mode** (tek tuşla geçiş)
- i18n: tüm arayüz metinleri 4 dilde
- Demo verisi ile ilk açılışta hazır workspace'ler/projeler/görevler

---

## Ekran görüntüleri

> Arayüz 4 dilde çalışır; aşağıdaki görüntüler Türkçe yereldedir.

| Giriş | Projeler |
|---|---|
| ![Login](docs/screenshots/login.jpeg) | ![Projects](docs/screenshots/projects.jpeg) |

| Takvim | Aktivite geçmişi |
|---|---|
| ![Calendar](docs/screenshots/calendar.jpeg) | ![Activity](docs/screenshots/activity.jpeg) |

| Üyeler | Ayarlar (dil + export/import) |
|---|---|
| ![Members](docs/screenshots/members.jpeg) | ![Settings](docs/screenshots/settings.jpeg) |

| API & MCP |
|---|
| ![API & MCP](docs/screenshots/api-mcp.jpeg) |

---

## Teknoloji Yığını

| Katman | Teknolojiler |
|---|---|
| Backend | .NET 10 Web API (ASP.NET Core), EF Core 10 + SQLite, JWT Bearer auth |
| Frontend | React 19, TypeScript, Vite, Ant Design 5, react-router-dom 7, @dnd-kit, i18next |
| Test | xUnit + `WebApplicationFactory` (backend entegrasyon), Vitest + Testing Library (frontend) |

## Kaynak Tüketimi — Neden Lightweight?

TaskForge kasıtlı olarak **minimal kurulum ve düşük kaynak tüketimi** için tasarlandı (canlı ölçümler, demo verisiyle):

| Kaynak | Ölçülen | Not |
|---|---|---|
| Backend RAM (~155 MB working set, ~70 MB gerçek özel bellek) | `TaskForge.Api.exe` | .NET 10 minimum yüzey; yüklenen EF Core + JWT + MCP kadardır, arka plan işçi/servis yok |
| Veritabanı | **2 MB tek dosya** (`taskforge.db`) | SQLite gömmedir — ayrı DB sunucusu, servisi, portu yok; kurulum = `dotnet run` |
| Frontend | 1,6 MB JS (gzip ~510 KB) | Statik derlenmiş bundle; runtime'da sunucu gerektirmez |
| Bağımlılık | 3 NuGet paketi + React/antd | Harici cache/message-queue/container gerekmiyor |

**Lightweight kararların özeti:**
- **SQLite + EF Core**: PostgreSQL/SQL Server gibi ayrı veritabanı süreci yerine tek dosyalık gömme DB — RAM'de ayrı bir süreç değil, sadece dosya I/O. Demo/edge/küçük ekip dağıtımı için ideal; üretimde aynı provider ile PostgreSQL'e geçiş tek satır yapılandırma.
- **Stateless backend**: Oturum/sunucu tarafı state yok (JWT), MCP uçları stateless JSON-RPC — ölçeklemek için stateful altyapı gerekmez, yatay ölçekleme kolaydır.
- **El yazımı CSV parser**: Import için dahi harici kütüphane (CsvHelper vb.) eklenmedi — bağımlılık yüzeyi ve bundle boyutu küçük.
- **Swagger UI lokal paketle** servis edilir: CDN/internet bağımlılığı yok, soğuk başlatmada ek istek yok.
- **Tek proses**: API + MCP + OpenAPI + statik entegrasyon aynı süreçte; konteyner/sunucu başına tek process düşer.

> Not: Çalışma anındaki ~155 MB working set .NET runtime'ın paylaşılan sayfalarını da içerir; uygulamanın gerçek özel belleği (private bytes) ~70 MB civarındadır ve boşta kalınca GC ile geri verir. Karşılaştırma: aynı işi yapan tipik bir PostgreSQL + .NET yığını yalnızca DB süreci için ~300-400 MB ek harcar.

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

İlk çalıştırmada SQLite veritabanı (`backend/src/TaskForge.Api/taskforge.db`) oluşturulur ve demo verisi seed edilir. Temiz başlangıç için bu dosyayı silmeniz yeterli.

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
# Backend entegrasyon testleri (126 test)
dotnet test backend/tests/TaskForge.Api.Tests --nologo

# Frontend birim/bileşen testleri (75 test)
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
    ├── api/       # axios client + endpoint sarmalayıcıları + tipler (+ importExport)
    ├── context/   # AuthContext, WorkspaceContext, ThemeContext
    ├── components/# AppLayout, KanbanBoard, TaskCard, TaskModal...
    ├── i18n/      # i18next kurulumu + en/tr/es/de yerel dosyaları
    ├── pages/     # Login, Register, Dashboard, Projects, Board, Calendar, Activity, Members, ApiMcp, Settings
    └── utils/     # tarih/renk yardımcıları (+ testleri)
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

## Dışa / İçe Aktarma ve Çoklu Dil (Ayarlar sayfası)

Uygulamada **Ayarlar** (`/settings`, sol menüde) üç bölüm içerir:

1. **Dil** — English / Türkçe / Español / Deutsch. İlk açılışta tarayıcı dili algılanır ve kaydedilir; sonra buradan değiştirilebilir (antd bileşen yerelleştirmesi ve tarih biçimleri de dile uyar).
2. **Export** — Seçilen projenin görevleri CSV (düz tablo; alt görevler/bağımlılıklar/yorumlar hücre içinde) veya JSON (tam yapı) olarak indirilir. Uç: `GET /api/projects/{id}/export?format=csv|json`.
3. **Import** — CSV dosyası yükleyin; kaynak otomatik algılanır (**Jira / Trello / Linear / Asana / Generic CSV**), kolon eşlemesi ve örnek satırlar önizlenir, sonra hedef projeye içe aktarılır. Durum/priorite/atanan/etiket alanları akıllı eşlenir; eşleşmeyen atananlar atlanmaz, raporlanır. Uçlar: `POST /api/import/preview`, `POST /api/import` (Admin/Member; max 500 satır).

Örnek Jira CSV başlıkları yeterli: `Issue Key,Summary,Status,Priority,Assignee,Labels,Description`.

Ayrıntılı teslim raporu: [REPORT.md](REPORT.md) · Plan ve teknik kararlar: [PLAN.md](PLAN.md)