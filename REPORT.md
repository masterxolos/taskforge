# TaskForge — Teslim Raporu

Tarih: 2026-12-17 · Durum: **Tamamlandı** (tüm fazlar bitti, testler yeşil; API & MCP + dışa/içe aktarma + çoklu dil dahil)

## 1. Kapsam ve Özet

Linear/Trello benzeri, workspace bazlı proje yönetim uygulaması sıfırdan geliştirildi: .NET 10 Web API + EF Core/SQLite backend, React 19 + TypeScript + Vite + Ant Design frontend. Gerçek backend entegrasyonu var (mock API yok); JWT auth, rol tabanlı yetkilendirme, workspace veri izolasyonu, Kanban drag-drop, görev alt yapısı (alt görevler, bağımlılıklar, etiketler, yorumlar), aktivite geçmişi, dashboard ve takvim görünümü mevcut. Ayrıca **OpenAPI/Swagger dokümantasyonu** (`/docs`, `/openapi/v1.json`) ve **MCP sunucusu** (`POST /mcp`, JSON-RPC 2.0 — Claude entegrasyonu) eklendi; frontend'de bunları yöneten "API & MCP" sayfası var. Son fazda **Ayarlar sayfası** eklendi: proje dışa aktarma (CSV/JSON), Jira/Trello/Linear/Asana CSV içe aktarma (kaynak algılama + kolon eşleme önizlemesi) ve 4 dilli arayüz desteği (EN/TR/ES/DE — ilk açılışta tarayıcı dili algılanır, Ayarlar'dan değiştirilir).

## 2. Test Sonuçları (gerçek çalıştırıldı)

| Suite | Sonuç | Not |
|---|---|---|
| Backend xUnit entegrasyon | **126/126 geçti** | `dotnet test backend/tests/TaskForge.Api.Tests` — AuthTests(9), WorkspaceTests(13), ProjectTests(8), TaskTests(14), DependencyTests(7), SubtaskCommentTests(8), DashboardActivityTests(6), McpTests(10), ProfileAndTagsTests(8), ExportImportTests(+43: CSV parser, kaynak algılama/eşleme sezgileri, export yapısı ve kaçışlar, Jira import uçtan uca, yetki 401/403/404) |
| Frontend Vitest | **75/75 geçti** (12 dosya) | `npm run test` — dates, labels, kanban, errors, client-token, tasksQuery, TaskCard, badges, Login + i18n algılama/kalıcılık, importExport API sarmalayıcıları, Settings sayfası (dil/export/import akışları) |
| Backend build | 0 hata / 0 uyarı | `dotnet build backend/src/TaskForge.Api` |
| Frontend build + tip | temiz | `npm run build`, `npx tsc --noEmit` |

Kapsanan davranışlar: kayıt/giriş/me, yanlış şifre ve çift kayıt reddi; workspace CRUD + izolasyon (yabancıya 404); rol matrisi (Viewer yazamaz, Member üye yönetemez, owner çıkarılamaz/rolü değişmez); proje CRUD; görev CRUD + sayfalama + filtre/sıralama/arama; kanban move ve kolon yeniden numaralama; alt görevler; bağımlılık ekleme + **circular dependency reddi (409)**; yorum yetkileri; aktivite log kaydı; dashboard stats; 401/403 durumları; validation hataları. MCP: initialize/tools-list, JWT'siz erişim 401, create→move→get round-trip, bilinmeyen araç JSON-RPC hatası (-32601), yabancı workspace izolasyonu (isError), notification → 202. Export/Import: CSV parser RFC 4180 uç durumları (tırnak/kaçış/CRLF), Jira başlık imzasından kaynak algılama, kolon eşleme prefix fallback, durum/priorite anahtar-kelime sezgileri, atanan kişi eşleşmeme toleransı, etiket idempotent resolve, export CSV hücre birleştirme + JSON yapısı, üye-only yetki. i18n: tarayıcı dili algılama (tr-TR→tr), ilk algılamayı kalıcı kaydetme, desteklenmeyen dilde EN fallback (kaydedilmez), 4 yerel dosyanın birebir aynı anahtar yapısı.

## 3. Teknik Kararlar

1. **SQLite + `EnsureCreated()`**: migration aracı gerektirmez; şema modelden üretilir, indexler `OnModelCreating`'de. Demo amaçlı yeterli (şema değişiminde DB silinir).
2. **DataAnnotations validation** + merkezi `ExceptionHandlingMiddleware`: `NotFoundException→404`, `ForbiddenAccessException→403`, `ConflictException→409`, `BadRequestException→400`; non-member erişimi 404 (varlık sızıntısı önlenir).
3. **`WorkflowStatus` enum adı**: `TaskStatus` ile `System.Threading.Tasks.TaskStatus` çakışması (CS0104) nedeniyle yeniden adlandırıldı; JSON değerleri string (`JsonStringEnumConverter`).
4. **JWT anahtarı testlerde override edilmez**: Program.cs anahtarı `Build()` öncesi okur, `TokenService` istek sırasında okur — override yalnızca bir tarafı değiştirip imza uyuşmazlığı (401) üretiyordu. Testler appsettings.json anahtarını kullanır.
5. **Seed sırası**: FK hedefleri kullanan varlıklar (User→Workspace.OwnerId, Task→TaskTag/Subtask/Comment/Dependency) önce kaydedilir; EF Core unsaved entity Id'sini 0 bırakdığından tek SaveChanges ile FK ihlali oluşuyordu.
6. **Arama case-insensitive**: SQLite'ta `string.Contains` → `instr()` (case-sensitive); iki taraf da `ToLower()` ile normalize edilir.
7. **Workspace listesi sorgusu**: `OrderBy`, DTO projeksiyonundan önce entity alanına uygulanır — EF Core, subquery içeren record ctor'lı OrderBy anahtarını çeviremez.
8. **İki aşamalı görev okuma**: EF Core koleksiyon projeksiyonunu Select içinde çeviremediği için liste/detay sorguları scalar projeksiyon + ikinci sorgu + bellek birleştirme kullanır.
9. **PUT /api/tasks/{id} semantiği**: Title/Status/Priority null = koru; Description/AssigneeId/DueDate null = temizle; TagIds null = değişmez, boş liste = değiştir. Frontend her zaman tüm alanları gönderir.
10. **Kanban move**: `PATCH /api/tasks/{id}/move {status, orderIndex?}` hedef kolonu (ve değiştiyse eskisini) yeniden numaralar; OrderIndex 0-based int.
11. **Circular dependency**: DFS ile graf yürünür; döngü oluşacaksa 409 ("circular").
12. **State yönetimi**: Context + hook'lar (Redux yok); veri çekme axios sarmalayıcıları + basit query hook'ları.
13. **Subagent kullanımı**: Frontend implementasyonu ve backend test altyapısı paralel subagent'lara devredildi; entegrasyon, hata avı ve doğrulama ana oturumda yapıldı.
14. **OpenAPI built-in + Swagger UI lokal**: .NET 9+'ın yerel `AddOpenApi`/`MapOpenApi` desteği (`Microsoft.AspNetCore.OpenApi`) şemayı üretir; UI için `Swashbuckle.AspNetCore.SwaggerUi` — asset'ler lokal servis edilir, CDN/internet gerektirmez.
15. **MCP stateless JSON-RPC 2.0**: Her `POST /mcp` bağımsız işlenir (session id/SSE yok); notification'lara 202 Accepted. Yetki = aynı JWT bearer akışı; araç hataları HTTP 500 yerine JSON-RPC `isError: true` ile döner, protokol hataları (-32601/-32602) ayrı katmanda yönetilir.
16. **MCP, iş kurallarını tekrarlamaz**: Araç uygulamaları REST controller'larıyla aynı servisleri (`ITaskOperationsService`, `IActivityLogService`, `IWorkspaceAccessService`) kullanır; MCP üzerinden yapılan değişiklikler de aktivite loguna yazılır.
17. **Şema yükseltmesi (SchemaMigrator)**: `EnsureCreated` mevcut DB'ye yeni kolon eklemez; `Users.Avatar` gibi sonradan eklenen kolonlar açılışta `PRAGMA table_info` + `ALTER TABLE` ile eklenir — kullanıcı verisi korunur.
18. **Etiket resolve idempotent**: Serbest etiket girişi (Select mode="tags") için `POST /api/tags/resolve` adları çözer: mevcut etiketi case-insensitive eşleştirir, olmayanı oluşturur; aynı istek tekrarlanınca yeni kopya üretmez. SQLite'ın case-sensitive `Contains`'inden kaçınmak için eşleştirme bellek içinde yapılır.
19. **Profil fotoğrafı base64**: Fotoğraf `data:image/...` data URL olarak `Users.Avatar` kolonunda saklanır (backend'de 2 MB ikili veri sınırı ≈ 2.8M base64 karakteri); istemci açılışta `/auth/me` ile kullanıcıyı tazeleyerek değişiklikleri her sayfa yenilemede yansıtır.
20. **Workspace geçişinde board doğrulaması**: URL parametresi (`projectId`) her workspace değişiminde yeni proje listesiyle doğrulanır; bayat parametre eski workspace'in görevlerini göstermesin diye ilk geçerli projeye düşurulur ve liste gelene kadar eski kartlar temizlenir. `fetchTasks` ayrıca id'nin yüklenen listede varlığını doğrular (doğrudan geçişte 404 turu olmaz).
21. **React 19 + antd v5 toast yamas**: Statik `message.*` metodları React 19 ile DOM'a hiç basmıyordu (resmi uyumluluk sorunu; "sessiz" hissin kök nedeni). `@ant-design/v5-patch-for-react-19` en üste import edilerek tüm çağrı noktalarına dokunulmadan çözüldü.
22. **El yazımı RFC 4180 CSV parser**: Tırnaklı alanlar, kaçışlanmış çift tırnak ve CRLF/LF desteklenir; harici NuGet bağımlılığı eklenmez. Import'ta kaynak algılama başlık imzalarından yapılır (ör. "issue key" → Jira); kolon eşlemesi aday listeleri + prefix fallback ile çözülür, kullanıcıdan manuel eşleme istenmez — yalnızca önizleme gösterilir.
23. **Import hata toleransı**: Tek satırdaki sorun (örn. eşleşmeyen atanan kişi) tüm içe aktarmayı durdurmaz; satır sayılır ve sonuç özetinde raporlanır. Max 500 satır / ~2 MB içerik sınırı bellek koruması için.
24. **i18n'de EN taban dil**: Tüm UI metinleri İngilizce yazıldığından en.json kaynak dosyası; tr/es/de çevirileri alt-ajanlarla üretildi ve anahtar yapısı birebir testle doğrulanır (eksik/fazla anahtar suite'i kırar). Dil tercihi localStorage'da (`taskforge_lang`); ilk açılışta tarayıcı dili algılanıp kaydedilir, desteklenmeyen dilde EN'e düşülür (fallback KAYDEDİLMEZ — sonraki açılışta yeniden denenir). antd ConfigProvider locale + dayjs locale dil değişimine bağlı olarak güncellenir.

## 4. Entegrasyon Sırasında Bulunup Düzeltilen Hatalar

| # | Belirti | Kök neden | Düzeltme |
|---|---|---|---|
| 1 | Tüm authenticated istekler 401 | Test factory'si `Jwt:Key`'i override ediyordu; Program.cs/TokenService farklı anahtar görüyordu | Override kaldırıldı (bkz. karar 4) |
| 2 | Seed'de FK constraint failed | Workspace'ler, kaydedilmemiş User Id'leri ile oluşturuluyordu | Kullanıcılar önce kaydedilir (karar 5) |
| 3 | Seed'de TaskTag.TaskItemId unknown | TaskTag/Subtask/Comment, kaydedilmemiş Task Id'leri ile ekleniyordu | Görevler arada kaydedilir |
| 4 | `GET /api/workspaces` 500 | OrderBy, subquery içeren DTO projeksiyonundan sonra | OrderBy projeksiyondan önceye taşındı (karar 7) |
| 5 | Test istemcilerinde JSON deserialization hatası (`$.myRole`) | Sunucu enum'ları string yazıyor, test istemcisi sayı bekliyordu | Paylaşılan `JsonSerializerOptions` + `JsonStringEnumConverter` |
| 6 | 10 testte üye ekleme 400 | Testler kullanıcıyı kaydetmeden workspace'e ekliyordu; sunucu kayıtlı e-posta bekliyor | Kayıt sırası öne alındı (test tarafı) |
| 7 | Arama testi boş dönüyor | SQLite `instr()` case-sensitive | `ToLower()` normalizasyonu (karar 6) |
| 8 | Uygulama 404 / "useWorkspaces must be used within WorkspaceProvider" | `WorkspaceProvider` route'ları sarmalamıyordu; `/` yolunda redirect yoktu | Provider ProtectedRoute altına sarıldı; `/ → /dashboard` redirect'i eklendi |

## 5. Bilinen Eksikler / Sınırlamalar

- **Workspace güncelleme/silme ve etiket CRUD ekranları yok**: API endpoint'leri ve frontend api sarmalayıcıları mevcut, ancak UI ekranı yazılmadı (Members sayfası üye yönetimini kapsıyor).
- **Kanban ikon değişimi**: `KanbanOutlined` antd'de bulunmadığından `TableOutlined` kullanıldı.
- **Board filtre davranışı**: durum dışındaki filtreler API'ye gönderilir; kolonlar kendi status gruplarını gösterir (durum filtresi kolon yapısıyla zaten gömülü).
- **Arama index kullanmaz** (`instr` + ToLower): demo ölçeğinde sorun değil, büyük veride full-text index değerlendirilebilir.
- **antd v5 ↔ React 19 uyum uyarıları** konsolda cosmetic warning üretir (çalışmayı etkilemez); antd'nin resmi React 19 desteği için `@ant-design/v5-patch-for-react-19` eklenebilir.
- **Migration yok**: şema değişiminde veritabanı silinip yeniden seed edilir (karar 1).

## 6. Doğrulama Adımları

1. `dotnet build backend/src/TaskForge.Api` → yeşil (0 hata, 0 uyarı).
2. `dotnet test backend/tests/TaskForge.Api.Tests --nologo` → 126/126.
3. `cd frontend; npm run build; npx tsc --noEmit; npm run test` → yeşil, 75/75.
4. Canlı smoke: backend :5080 + Vite :5173; login (demo), dashboard/board/calendar/activity/members sayfaları konsol hatasız açıldı; `GET /api/workspaces`, `GET /api/projects`, arama uçları doğrulandı.
5. API & MCP smoke: `/docs` Swagger UI ve `/openapi/v1.json` yanıt veriyor; `POST /mcp` initialize + tools/list (8 araç) JWT ile 200, tokensuz 401; frontend `/api-mcp` sayfası "Bağlantıyı test et" ile canlı doğrulama yapıyor.
6. Ayarlar smoke: dil değiştirme (EN→TR→ES→DE) tüm sayfaya anında yansıyor ve yenilemede korunuyor; proje CSV/JSON export indirme; Jira formatlı CSV import önizleme + çalıştırma akışı canlı doğrulandı.