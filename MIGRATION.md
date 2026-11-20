# Migrarea de la Laravel la .NET

Platforma trece de pe Laravel (PHP) pe ASP.NET Core (.NET 10, C# 14), pe ramura
`dotnet`. Motivul: clienții țintă sunt firme mari, care lucrează pe Dynamics AX și au
departamente IT obișnuite cu tehnologia Microsoft.

**Regula migrării:** .NET face exact ce face PHP. Cât durează migrarea nu apar funcții
noi. Laravel s-a șters complet (21.11.2026). Produsul e descris în [README](README.md), iar
documentul acesta rămâne istoria migrării: ce s-a portat, diferențele voite și ce e de hotărât.

**Fără multi-tenant (hotărât pe 20.11.2026).** Platforma e un produs: o instalare e a unei
singure firme și are o singură bază de date. Partea multi-firmă din Laravel nu se portează:
stancl/tenancy, baza centrală (`tenants`, `domains`) și alegerea firmei după subdomeniu.
Schema bazei .NET e cea a bazei unei firme din Laravel. Nucleul nu știa oricum de firme.

## Ordinea

1. ~~.NET 10 SDK, soluția, CI~~
2. ~~Nucleul (`core/` → `src/Tms.Core`), strat cu strat, cu testele lui~~
3. ~~**Platforma** (`src/Tms.Web`): o singură bază de date, autentificare (ASP.NET Identity), secretele~~
4. ~~Modulele, pe rând: Comenzi, Planificare (cu Setările), Depozit, Încărcare, Sosiri, Expedieri, Flotă, Etichete, Istoric~~
5. ~~Paginile: Blade → Razor. JS-ul și SCSS-ul rămân, cu Vite.~~
6. ~~Laravel se șterge; testul e2e (`tests/e2e/navigare.mjs`) trece pe .NET~~ (21.11.2026)
   - ~~codul PHP (Laravel, nucleul PHP), testele PHP și joburile lor din CI~~
   - ~~interfața în `src/Tms.Web/Assets`, cu Vite fără pluginul Laravel; resturile paginii
     Aspect; testul e2e pe .NET; README-ul scris din nou, pentru .NET~~

**Fără e-Transport (hotărât pe 20.11.2026).** Declarațiile RO e-Transport (XML-ul ANAF, schema,
rezumatul cursei, „De rezolvat” pentru datele firmei) nu se portează. Codul portat deja în nucleu
(`ETransport`, cu `LibxmlText` și schema XSD) s-a șters, cu testele lui. A rămas doar regula
„ce partidă cere cod UIT”, pentru căsuța „UIT necesar” de pe foi: `Tms.Labels.UitRequirement`
(peste 500 kg brut sau 10.000 lei fără TVA), ca foile să rămână identice cu cele din PHP.
Fișierul golden `etransport-v1.json` s-a șters cu testele PHP. Interfața n-are nici ea
e-Transport: pagina Curse a pierdut butonul și fereastra (`Assets/pages/trips.js`, stilurile
`.etr-*`, adresa `etransport` din `navigator.js`). În Setări, datele firmei sunt „expeditorul
de pe foile coletelor”.

**Fără date sintetice (hotărât pe 20.11.2026).** Comanda `tms:date-sintetice` umplea în Laravel
o firmă de dezvoltare cu comenzi, sosiri, stoc, planuri și expedieri, cât încă nu erau date din
ERP. Un produs real nu are date sintetice, deci nu se portează nimic din ele: nici
`app/Synthetic` (`SyntheticData`, `Timeline`, `Catalog`, `Cui`), nici `synthetic()` din fiecare
modul, nici `SyntheticDataTest`, partea lor din `ModulesTest` sau CUI-urile aleatorii din
`ArrivalTest`. Rândul `synthetic` din settings, dacă e într-o bază preluată din Laravel, e
ignorat: .NET citește rândurile după nume. Codul lor a plecat cu Laravel. Testele .NET au
datele lor fixe (`tests/Support/fixtures`).

**Fără pagina Aspect (hotărât pe 20.11.2026).** Aplicația are o singură temă, cea standard:
tokenurile `--tms-*` din `Assets/styles/_tokens.scss` (gri rece, albastru doar pe acțiuni, după
SAP Horizon), colțuri drepte, IBM Plex, bara de sus deschisă. Tema, culoarea de accent,
colțurile, fontul și bara de sus nu se mai aleg. Ce se portase la pasul 3
(`Appearance/CompanyAppearance`, `Themes`, `/api/appearance`, `AppearanceTest`,
`AppearanceApiTest`) s-a șters, iar în Administrare a rămas doar Setările. Rândul `appearance`
din settings, dacă e într-o bază preluată din Laravel, e ignorat. Nici migrarea de date a
aspectului (`move_sidebar_choice_to_shell`, cu `AppearanceShellMigrationTest`) nu se
portează. Paginile Razor nu pun tokenuri din server și nici `data-scheme`. La pasul 6 și-a
pierdut și interfața resturile: pagina Aspect (`appearance.js`, `_appearance.scss`), regulile
pentru `data-scheme="dark"` din `_skin.scss`, tokenul `--tms-scheme` și schimbul lui
`#tms-theme` și `data-scheme` din `navigator.js`.

## Nucleul: ce e portat

Straturile sunt cele din nucleul PHP (`core/README.md`, acum
[`src/Tms.Core/README.md`](src/Tms.Core/README.md)), cu o singură diferență: `Shared` stă
singur dedesubt, pentru că în .NET are și citirea rândurilor (`Row`) și a JSON-ului
(`JsonFields`), pe care le folosesc toate celelalte.

| Strat | Namespace | Stare |
|---|---|---|
| 0 | Shared | portat |
| 1 | Geo, Transport, Fleet | portat |
| 2 | Orders, Routing, History | portat |
| 3 | Settings, Inbound | portat |
| 4 | Planning, Warehouse | portat |
| 5 | Loading, Shipping | portat (ETransport: șters, vezi mai sus) |
| 6 | Labels | portat |

| Test PHP | În .NET |
|---|---|
| `tests/Unit/ArchitectureTest.php` | `ArchitectureTest`: nucleul fără framework și straturile (modulele vin cu Tms.Web) |
| `tests/Unit/TimeZoneTest.php` | `TimeZoneTest` |
| `tests/Unit/CarriersTest.php` | `CarriersTest` |
| `tests/Unit/SettingsTest.php` | `SettingsTest` |
| `tests/Unit/PlanningRulesTest.php` | `PlanningRulesTest` |
| `tests/Unit/ArrivalTest.php` | `ArrivalTest`; fără CUI-urile datelor sintetice (nu se portează) |
| `tests/Unit/InboundServiceTest.php` | `InboundServiceTest` |
| `tests/Characterization/PlanningCharacterizationTest.php` | `PlanningCharacterizationTest`: `plan-cu-mutari.json`, `plan-fara-mutari.json`, `tinte-mutari.json`, `localitati.json`, `setari.json`, în memorie; `zi-confirmata.json` citește tabelele, deci e în Tms.Web.Tests (`ConfirmedDayCharacterizationTest`) |
| `tests/Unit/OrderTest.php` | `OrderTest` |
| `tests/Unit/HistoryTest.php` | `HistoryTest`, plus descrierea fiecărei acțiuni (valori din PHP) |
| `tests/Unit/PlanServiceTest.php` | `PlanServiceTest`; „același plan ca prin bază” e `PlanningCharacterizationTest.PlanWithMoves`, pentru că în .NET nucleul se testează tot în memorie |
| `tests/Unit/PlannerTest.php` | `PlannerTest` |
| `tests/Unit/RouteTest.php` | `RouteTest` |
| `tests/Unit/TransportLookupTest.php` | `TransportLookupTest` |
| `tests/Unit/PlanIsReadOnlyTest.php` | `PlanIsReadOnlyTest`: fără `set` public (doar `init`, ca la record), fără liste care se pot schimba, nici la rulare |
| `tests/Unit/WarehouseServiceTest.php` | `WarehouseServiceTest` |
| `tests/Unit/PickingServiceTest.php` | `PickingServiceTest` |
| `tests/Unit/LoadingServiceTest.php` | `LoadingServiceTest` |
| `tests/Unit/ETransportTest.php` | `UitRequirementTest` (doar pragul UIT); restul s-a șters cu e-Transport |
| `tests/Unit/TripDeclarationsTest.php` | — (e-Transport nu se portează) |
| `tests/Unit/ShippingTest.php` | `ShippingTest` |
| `tests/Unit/ShippingIntegrationTest.php` | `ShippingIntegrationTest` |
| `tests/Unit/InnoshipTest.php` | `InnoshipTest` |
| `tests/Unit/LabelBlocksTest.php` | `LabelBlocksTest` |
| `tests/Unit/ParcelLabelTest.php` | `ParcelLabelTest` |
| `tests/Unit/ParcelLabelsTest.php` | `ParcelLabelsTest`; „aceleași foi ca prin bază” e `LabelsCharacterizationTest.LabelsForTrip` |
| `tests/Characterization/LabelsAndETransportCharacterizationTest.php` | `LabelsCharacterizationTest`: `foi-comenzi.json`, `foi-cursa-v1.json`, `corecturi-foi.json` (cu amprenta fiecărui cod QR); `etransport-v1.json` nu (e-Transport nu se portează) |
| `tests/Characterization/OrdersAndRoutingCharacterizationTest.php` | `RoutingCharacterizationTest` (`rutare.json`, cu cache-ul în memorie); căutarea comenzilor vine cu modulul Comenzi |

Testele noi, fără pereche în PHP, verifică ce în PHP făcea limbajul sau Laravel: `Row`,
`JsonFields`, formatele (`FormatsTest`), clientul HTTP, rutarea cu server (`RoutingTest`)
și comparația cu fișierele golden (`GoldenTest`).

## Platforma: ce e portat

Testele aplicației (`tests/Tms.Web.Tests`) rulează pe PostgreSQL, pe baza `tms_dotnet_test`.
La pornire baza se creează dacă lipsește și se refac tabelele din migrări. Înaintea fiecărui
test tabelele se golesc, iar id-urile pornesc de la 1, ca în referințele PHP. Testele rulează
una după alta.

| PHP | În .NET |
|---|---|
| migrările bazei unei firme și ale modulelor | `Infrastructure/Schema/0001_schema.sql` (DbUp): aceleași tabele, coloane, indexuri și chei |
| `app/Infrastructure/DbSettingsRepository.php` | `DbSettingsRepository` |
| `app/Modules/*/Infrastructure/Db*.php` | `Modules/*/Infrastructure/Db*.cs`, câte unul pentru fiecare |
| `tests/Integration/DbRepositoriesTest.php` | `DbRepositoriesTest`; numărătoarea expedierilor are doar stările cunoscute (vezi mai jos) |
| `zi-confirmata.json` (`PlanningCharacterizationTest`) | `ConfirmedDayCharacterizationTest` |
| `rutare.json` cu cache-ul din bază | `RoutingCharacterizationTest` din Tms.Web.Tests (rândurile scrise direct în tabele, ca în PHP) |
| ruta `/up` | `MapHealthChecks("/up")`: aplicația e pornită, baza nu se verifică |
| Fortify: `POST /login`, `POST /logout` | `Accounts/LoginController`, cu ASP.NET Identity pe tabela users |
| `App\Models\User` (rolul, numele afișat, inițialele) | `Accounts/User` |
| parolele (bcrypt, `BCRYPT_ROUNDS=12`) | formatul Identity (PBKDF2); o parolă bcrypt pusă de Laravel e recunoscută și refăcută la prima intrare (`UserPasswordHasher`) |
| `lowercase_usernames` | `LowercaseNormalizer`: emailul se caută cu litere mici |
| limiterul `login` (5 pe minut, email + IP) | `LoginThrottle`; a șasea încercare primește 429 |
| sesiunea (2 ore, `expire_on_close` oprit) și cookie-ul „remember” (400 de zile) | `SessionCookie`: un singur cookie; fiecare cerere îl mută cu 2 ore, cel „ținut minte” ține 400 de zile |
| `remember_token`, schimbat la ieșire | același: un cookie „ținut minte” mai e bun doar cât tokenul lui e cel din bază |
| utilizatorul citit din bază la fiecare cerere (`auth()->user()`) | la fiecare cerere, în `SessionCookie`; un cont șters iese, un rol schimbat se vede imediat (`CurrentUser`) |
| `LaravelCurrentUser` | `CurrentUser` (`ICurrentUser`) |
| CSRF: `@csrf` (`_token`), antetul `X-CSRF-TOKEN`, 419 | antiforgery cu aceleași nume; 419 din `CsrfExpiredFilter` |
| `$errors`, `old()` după o redirecționare | `TempData.Errors`, `TempData.Old` (`Flash`, într-un cookie) |
| `php artisan tms:utilizator acme ana@firma.ro --nume=... --rol=...` | `dotnet Tms.Web.dll tms:utilizator ana@firma.ro --nume=... --rol=...` (fără firmă) |
| `tests/Feature/AuthTest.php` | `AuthTest`: intrarea și ieșirea; cine vede paginile și API-ul vin cu ele, cine schimbă setările vine cu Setările. `testUnknownCompanyIs404` nu se portează: nu mai sunt firme alese după domeniu |
| `APP_KEY` (`php artisan key:generate`) | `Tms:AppKey`, la o instalare în variabila `Tms__AppKey` (`dotnet Tms.Web.dll key:generate`); fără ea aplicația nu pornește |
| criptarea cu `APP_KEY` (`Crypt`, cookie-urile) | ASP.NET Data Protection: cheile lui stau în `data_protection_keys` (`0002_data_protection_keys.sql`), criptate cu cheia aplicației (`AppKeyXmlEncryptor`, AES-256-GCM) |
| `app/Infrastructure/DbSecrets.php` | `Infrastructure/Keys/DbSecrets`: același rând din settings („secrets”, `{"data": "..."}`) |
| `tests/Feature/InnoshipFlowTest.php` (cheia API) | `KeysTest` pentru secrete și chei; cheia API din pagina de Setări vine cu Setările |
| `permission:setari.schimba` (`RequirePermission`, Gate) | `[Authorize(Permissions.ChangeSettings)]`; 403 cu `{"error": "Doar un administrator poate face asta."}` în API |
| `json(..., JSON_UNESCAPED_UNICODE \| JSON_UNESCAPED_SLASHES)` | JSON-ul din API cu `UnsafeRelaxedJsonEscaping`: diacriticele și „/” ca atare |
| `app/Appearance`, `Api/AppearanceController.php`, testele lor | — (fără pagina Aspect, vezi mai sus) |

**Setările** (`Api/SettingsController.php`, logo-ul) au venit cu modulul Planificare, la pasul 4:
salvarea lor trece prin `PlanService`, care face planul zilei din nou neconfirmat, iar
pagina arată și flota.

Pagina de login a venit cu paginile, la pasul 5 (vezi „Paginile: ce e portat”). `POST /login`
primește formularul, iar la o greșeală se întoarce la `/login` cu erorile, ca în Laravel.

**Diferențe față de Laravel, la autentificare:**
- Emailul unui cont nou se salvează cu litere mici. Laravel îl lăsa cum era scris, dar la
  intrare îl căuta cu litere mici, deci un cont cu majuscule în email nu putea intra.
- Cine nu e autentificat e trimis la `/login?ReturnUrl=...`, nu la `/login` cu adresa ținută
  în sesiune. După intrare ajunge tot la pagina cerută.
- Fortify răspundea și cu JSON la `POST /login`. Pagina nu folosea asta, deci nu e portat.
- Cine nu e în cont și cere o adresă care nu există e trimis la login, ca la orice pagină
  (toate cer cont, dacă nu sunt marcate altfel). Laravel arăta 404.

**Cheile**, ca în Laravel: una singură, în configurare, nu în bază. O copie a bazei nu decriptează
nimic. Aplicația repornită, sau a doua instanță cu aceeași cheie, citește aceleași secrete și
păstrează sesiunile. Cu altă cheie toată lumea iese din cont, iar secretele trebuie puse din nou
din Setări, ca la o cheie schimbată în Laravel. Data Protection face o cheie nouă la 90 de zile,
iar pe cele vechi le păstrează pentru ce a criptat cu ele. Secretele criptate de Laravel nu se
pot citi în .NET, deci sunt ca lipsă: la o bază preluată din Laravel, cheile API se pun din nou.

`DbRoundTripTest` e nou. Sosirile, depozitul, culegerea, încărcarea și scrierea în cache-ul
de rutare le acopereau în PHP testele paginilor. Până vin paginile, testul ăsta citește înapoi
ce scrie fiecare repository.

**Schema** e identică cu cea din Laravel (verificat coloană cu coloană, cu indexurile și
constrângerile). Singura diferență: id-urile se numerotează cu `GENERATED BY DEFAULT AS
IDENTITY`, nu cu o secvență separată. Tabelele doar pentru Laravel (`migrations`, `sessions`,
`password_reset_tokens`) lipsesc; jurnalul migrărilor e `schemaversions`, al lui DbUp. În
plus e `data_protection_keys` (`0002`), pentru cheile de criptare (vezi „Cheile”). După
migrare (21.11.2026), `0003` a scos ce lăsase Fortify pentru funcțiile oprite acolo
(verificarea emailului, autentificarea în doi pași, passkey-urile): coloanele
`email_verified_at` și `two_factor_*` din `users` și tabela `passkeys`. Nu le folosea nimeni
(`SchemaTest`). Toate
comenzile sunt `IF NOT EXISTS`, deci .NET preia și o bază făcută de Laravel (încercat pe o
copie a bazei demo: datele rămân neatinse). Baza trebuie să aibă rulate toate migrările
Laravel înainte (`php artisan tenants:migrate`, dintr-o versiune dinainte de 21.11.2026: Laravel
nu mai e în repository).

## Modulele: ce e portat

| PHP | În .NET |
|---|---|
| `App\Modules\Module` | `Modules/Module` (proprietăți: `Id`, `Title`, `Requires`, `Menu`, `Search`, `Attention`, `Permissions` ...) |
| `App\Modules\Modules` | `ModuleCatalog` (lista, verificată la pornire) + `EnabledModules` (ce e pornit, pe cerere, asincron) |
| `config/modules.php` | `InstalledModules` |
| `Area`, `MenuItem` | aceleași |
| `module:id` (`RequireModule`) | `RequireModuleAttribute`, pus singur pe controller-ele din folderul modulului (`ModuleRoutes`) |
| modulele alese în datele firmei (baza centrală) | rândul „modules” din settings (`ModuleChoice`); fără rând, toate |
| `php artisan tms:module acme ...` | `dotnet Tms.Web.dll tms:module ...` (fără firmă) |
| `permissions()` (Gate) | `Permissions`, înregistrate ca politici; `setari.schimba` e a modulului Platformă |
| `App\Search\Search`, `SearchHit`, `SearchGroup`, `SearchSource` | `Search/AppSearch`, `SearchHit`, `SearchGroup`, `ISearchSource` |
| `App\Attention\Attention`, `AttentionCenter`, `Severity` | `Attention/AttentionItem`, `AttentionCenter`, `Severity` |
| `Platform/Http/SearchController`, `AttentionController` | la fel: `GET /api/search`, `GET /api/attention` |
| `Orders/Http/OrdersApiController`, `OrderSearch`, `OrderSearchSource` | `Modules/Orders/...`: `GET /api/orders`, căutarea, Ctrl K |
| `tests/Unit/ModulesTest.php` | `ModulesTest` (și scurtăturile din `NavigationTest`) |
| regula modulelor din `ArchitectureTest.php` | `ModuleArchitectureTest`, pe DLL-ul compilat (Mono.Cecil) |
| `cautare-comenzi.json` | `OrderSearchCharacterizationTest` |
| `AppSmokeTest.php` (căutarea, API-ul comenzilor) | `SearchAndOrdersApiTest`; expedierile, vehiculele și drumurile vin cu modulele lor |
| `tests/Feature/CompanyModulesTest.php` | `CompanyModulesTest`: API-ul, căutarea și comanda; meniul în `PagesTest`; linkurile din paginile modulelor vin cu ele |
| `Planning/PlanningModule` (legăturile, `PlanController`, `RoutesController`, `PlanAttention`) | `Modules/Planning/...`: `/api/plan`, mutările, confirmarea, `/api/routes`, „De rezolvat” |
| `Fleet/FleetModule`, `VehicleSearchSource` | `Modules/Fleet/...`: legătura flotei și vehiculele în Ctrl K |
| `History/HistoryModule` | `Modules/History/HistoryModule`: legătura istoricului (`HistoryLog`) |
| `Api/SettingsController`, `CompanyLogoController`, `LogoFiles` | `Http/Controllers/...`, `Infrastructure/LogoFiles`: `/api/settings`, logo-ul (`/company-logo`) |
| `getimagesize` (tipul și mărimea logo-ului) | `ImageProbe`: din primii octeți, fără o bibliotecă de imagini (PNG, JPEG, WebP) |
| `services.osrm.url` (`ROUTING_OSRM_URL`) | `Tms:Routing:OsrmUrl` (`Tms__Routing__OsrmUrl`); implicit `http://localhost:5050` |
| clientul HTTP al OSRM (20 s, conectare 2 s) și al integrărilor (30 s, conectare 5 s) | aceiași timpi, cu `IHttpClientFactory` |
| `storage/app/uploads` (logo-ul) | `{Tms:StoragePath}/uploads`; implicit `storage/` lângă aplicație |
| `AppSmokeTest.php` (planul, setările, drumurile, vehiculele în căutare) | `PlanApiTest`, `SettingsApiTest`, `SearchAndOrdersApiTest` |
| `AttentionTest.php` (planul) | `PlanApiTest`; expedierile în `ShipmentsTest`; e-Transport nu se portează |
| `AuthTest.php` (dispecerul planifică, administratorul schimbă setările) | `PlanApiTest`, `SettingsApiTest` |
| `InnoshipFlowTest.php` (cheia API în Setări) | `SettingsApiTest.TheApiKeyIsKeptEncryptedAndNeverSentBack`; restul vine cu Expedierile |
| `Inbound/InboundModule`, `ArrivalsApiController`, `ArrivalSearchSource`, `ArrivalAttention` | `Modules/Inbound/...`: pașii sosirii (`/api/arrivals/{id}/...`), Ctrl K, „De rezolvat” |
| `tests/Feature/InboundTest.php` | `InboundTest`: paginile, API-ul, istoricul, căutarea, „De rezolvat” (vezi și „Paginile: ce e portat”) |
| `Warehouse/WarehouseModule`, `WarehouseApiController`, `PickingApiController` | `Modules/Warehouse/...`: depozitarea, blocarea locațiilor, listele de culegere (`/api/stock/putaway`, `/api/locations/{code}/...`, `/api/picks/...`) |
| `StockOnReceipt` (observatorul recepției) | același: la recepție, marfa bună intră în zona de recepție, dacă Depozitul e pornit |
| `StockSearchSource`, `StockAttention` | aceleași: produsele și locațiile în Ctrl K; lipsuri, liste neculese, marfă uitată în recepție, locații blocate |
| `tests/Feature/WarehouseTest.php`, `PickingTest.php` | `WarehouseTest`, `PickingTest`: paginile, API-ul, stocul, istoricul, căutarea, „De rezolvat” (vezi și „Paginile: ce e portat”) |
| `Loading/LoadingModule`, `LoadingApiController` | `Modules/Loading/...`: `POST /api/loads/load` (o încărcătură pleacă doar când tot e cules) |
| `tests/Feature/LoadingTest.php` | `LoadingTest`: pagina, API-ul, ordinea opririlor și starea încărcăturilor (prin `LoadingService`) |
| `Labels/LabelsModule`, `ParcelsController` | `Modules/Labels/...`: `/api/parcels` (coletele planului, câmpurile foii, corecturile); foile de tipărit sunt la „Paginile: ce e portat” |
| `LaravelUrlGenerator` (`url()`) | `AppUrls`: din cererea curentă; fără cerere, din `Tms:Url` (ca `APP_URL`) |
| `Controller::dayParam()` (`?date=`, implicit mâine) | `Request.Day(clock)`; o zi care nu există e ca lipsă (mâine) |
| `AppSmokeTest.php` (foile, partea de API), `HistoryPageTest.php` (partea de API) | `ParcelsApiTest` (și pagina Istoric: ordinea, căutarea, ziua); foile de tipărit în `LabelsPagesTest` |
| `Shipping/ShippingModule` (`ShipmentsApiController`, `InnoshipWebhookController`) | `Modules/Shipping/...`: AWB, generare, stări, pași, urmărire, eticheta PDF, adresa webhook-ului (doar admin), `POST /webhooks/innoship/{token}` (fără cont și fără CSRF) |
| `ShipmentsOnConfirm` (observatorul planului), `ShipmentSearch`, `ShipmentSearchSource`, `ShipmentAttention` | aceleași: expedierile la confirmare (dacă modulul e pornit), Ctrl K, „De rezolvat” |
| `services.innoship.api_url`, `query_url` | `Tms:Innoship:ApiUrl`, `Tms:Innoship:QueryUrl` (implicit cele de producție) |
| `php artisan tms:urmarire [firma]` | `dotnet Tms.Web.dll tms:urmarire` (fără firmă) |
| `Schedule::command('tms:urmarire')->everyFifteenMinutes()->withoutOverlapping()` | `ShipmentTracking`, în aplicație: la 15 minute, una după alta; `Tms:Shipping:TrackEveryMinutes` = 0 o oprește (de exemplu pe a doua instanță) |
| `tests/Feature/ShipmentsTest.php`, `InnoshipFlowTest.php` | `ShipmentsTest`, `InnoshipFlowTest`: API-ul, Innoship simulat (`FakeHttp`), webhook-ul, comanda și urmărirea periodică; pagina în „Paginile: ce e portat” |

Încărcarea logo-ului are teste noi (tipul, mărimea, servirea, ștergerea): în PHP nu avea.

`AppSearchTest` e nou: în PHP, ordinea grupurilor și limita pe sursă se vedeau doar cu mai
multe module pornite. La fel testul „numărul exact primul”: în datele de test niciun număr nu
e conținut în altul.

**Nu se portează:** „modulele au tabelele lor” din `ModulesTest`. Schema e un singur fișier
(`0001_schema.sql`), nu câte unul pe modul.

**O diferență voită:** `/api/orders` refuză o oră care nu există (`2026-02-30 10:00:00`); PHP o
muta în martie. Ca la data de pe foi.

## Paginile: ce e portat

Paginile sunt controllere MVC cu view-uri Razor. View-urile platformei stau în `Views/`, ale unui
modul în `Modules/<Modul>/Views/`. JS-ul și SCSS-ul rămân aceleași, cu Vite.

| PHP | În .NET |
|---|---|
| `layouts/admin.blade.php`, `partials/shell`, `tabbar`, `statusbar`, `attention` | `Views/Shared/_Layout.cshtml`, `_Shell`, `_TabBar`, `_StatusBar`, `_Attention` (același HTML) |
| `View::composer` din `AppServiceProvider` (firma, navigarea, bara de status) | `Shell/PageFrames` → `PageFrame`, făcut o dată pe pagină, în layout |
| `App\Navigation\Navigation`, `Section` | `Shell/Navigation`, `Section` |
| `@vite('src/main.js')` (laravel-vite-plugin) | `Infrastructure/Vite`: aceleași fișiere, din `wwwroot` (`hot` cât rulează `npm run dev`, altfel `build/manifest.json`); `/build` se servește și fără cont |
| interfața în `src/` (`main.js`, `pages/`, `styles/`, `tms/` ...), lângă Laravel | `src/Tms.Web/Assets/`, aceleași fișiere; `vite.config.js` fără pluginul Laravel: construiește în `src/Tms.Web/wwwroot/build`, iar `npm run dev` scrie `wwwroot/hot` (pluginul mic `hotFile`, cât rulează serverul Vite, pe portul 5173) |
| `public/favicon.ico`, `public/robots.txt` | `src/Tms.Web/wwwroot/`, servite de `UseStaticFiles` |
| `tests/e2e/navigare.mjs` pe aplicația Laravel | același test, pe .NET (`TMS_URL`, implicit `http://localhost:5000`), fără pagina Aspect; sesiunea expirată duce la `/login?ReturnUrl=/planning` |
| `HomeController`, `planning::dashboard` | `Http/Controllers/HomeController`, `Modules/Planning/Views/Dashboard.cshtml` (`Module.Home` e calea view-ului) |
| `Route::view('settings', 'setari.index')` | `SettingsPageController`, `Views/Settings/Index.cshtml` |
| `auth/login.blade.php` (Fortify, `guest`) | `GET /login` în `LoginController`, `Views/Account/Login.cshtml`; cine e în cont merge la `/` |
| `errors/403`, `404`, `419`, `500`, `errors/layout` | `ErrorsController`, `Views/Errors/Error.cshtml`: o eroare fără conținut se face din nou acolo (`UseStatusCodePagesWithReExecute`), o excepție la fel (`UseExceptionHandler`), dacă `Tms:Debug` e oprit |
| `APP_DEBUG` | `Tms:Debug` (`Tms__Debug`): local pornit, la o instalare oprit |
| `config('app.version')` (`APP_VERSION`) | `Tms:Version` (`Tms__Version`), implicit „0.1” |
| `tests/Unit/NavigationTest.php` | `NavigationTest`; scurtăturile sunt în `ModulesTest` |
| `AppSmokeTest.php` (bara de sus, panoul cu paginile, bara de status), `AuthTest.php` (loginul, Setările dispecerului), `AttentionTest.php` (lista de pe panou), `CompanyModulesTest.php` (meniul) | `PagesTest` (și paginile care se deschid, din `testPagesRender`; lista crește cu paginile portate) |
| `Planning`: `Route::view('planning')`, `Route::view('trips')`; `Fleet`: `Route::view('vehicles')` | `PlanningPagesController`, `FleetPagesController` și view-urile lor (statice: le desenează JS-ul din `/api/plan`); Curse fără fereastra e-Transport |
| `ViteTest` | nou: în Laravel, `@vite` era al framework-ului |
| `paginate()->withQueryString()`, `onEachSide(2)`, `pagination/tms.blade.php` | `Shell/Pager` (paginile, „...”, adresele cu filtrele păstrate, `?page=`) și `Views/Shared/_Pagination.cshtml`; teste în `PagerTest` |
| `number_format($n, $d, ',', '.')` | `Tms.Shared.Numbers.Format(n, d)` (și în căutarea vehiculelor, unde era scris pe loc) |
| `Orders/Http/OrdersController` și `orders::index` | `Modules/Orders/Http/OrdersPagesController`, `Modules/Orders/Views/Index.cshtml`; totalurile și pagina din `OrderSearch` (`TotalsAsync`, `RowsAsync` cu `offset`) |
| `AppSmokeTest.php` (pagina Comenzi, căutarea), `CompanyModulesTest.php` (linkul spre foi) | `OrdersPageTest`, plus teste noi pentru paginare, filtre, transportul fiecărei comenzi și totaluri |
| `@class([...])` din Blade | `Css.Classes("prima", ("alta", condiție), ...)`; orele cu `.Format("HH:mm")` (`Shell/Css.cs`) |
| `Inbound/Http/InboundController` (`inbound`, `inbound/docks`, `inbound/receive/{id}`, `inbound/issues`) și `inbound::*` | `Modules/Inbound/Http/InboundPagesController`, `Modules/Inbound/Views/*.cshtml`; lista și rampele au modelele lor (`ArrivalsPage`, `DocksPage`: fereastra zilei, pozițiile) |
| `InboundController::day()` (`?date=`, implicit azi) | `Request.DayOrToday(clock)`; o zi care nu există e azi (PHP o muta: 30.02 → 2.03), ca la `Request.Day` |
| `InboundTest.php` (paginile) | `InboundTest`, plus teste noi pentru listă (stări, filtre, butoane), rampe (fereastra, rampele, pozițiile, culorile), recepție și Neconformități |
| `Warehouse/Http/WarehouseController` (`warehouse`, `/putaway`, `/picking`, `/locations`, `/moves`) și `warehouse::*` | `Modules/Warehouse/Http/WarehousePagesController`, `Modules/Warehouse/Views/*.cshtml`; modelele paginilor în `WarehousePages.cs` (`StockPage`, `PutawayPage`, `PickingPage`, `LocationsPage` cu `RackRow`, `MovesPage`) |
| `WarehouseTest.php`, `PickingTest.php` (paginile) | `WarehouseTest`, `PickingTest`, plus teste noi pentru Stoc (totaluri, rafturi, căutare), Depozitare (raftul sugerat, fără raft liber), Locații (rânduri, niveluri, blocate, căutare), Mișcări și Culegere (rândurile listelor, butoanele, lipsurile) |
| `Labels/Http/LabelsController` (`labels/order/{nr}`, `labels/trip/{duba}`, `labels/parcel/{nr}/{n}`, `POST .../preview`), `Route::view('labels')`, `labels::index`, `labels::print` | `Modules/Labels/Http/LabelsPagesController`, `Modules/Labels/Views/Index.cshtml` și `Print.cshtml` (foile A6 sau câte 4 pe A4, `?embed=1`, `?date=`); modelul `LabelSheets` |
| `abort(404, "Comanda X nu există.")` (mesajul pe pagina de eroare) | `ErrorPage.NotFound(HttpContext, "...")`: răspunsul rămâne gol, iar pagina 404 arată mesajul |
| `AppSmokeTest.php` (foile), `AuthTest.php` (`labels/trip/v1` fără cont), `CompanyModulesTest.php` (foile fără modul) | `LabelsPagesTest`, plus teste noi pentru ce scrie pe foi (expeditorul, transportul, oprirea, AWB-ul, UIT-ul), A4, previzualizare și tema paginii de tipărit |
| `Shipping/Http/ShipmentsController` și `shipping::index` | `Modules/Shipping/Http/ShipmentsPagesController`, `Modules/Shipping/Views/Index.cshtml`; lista câte 50, cu `Pager`; `ShipmentSearch` are acum filtrul separat (`Filter`), rândurile unei pagini și numărătoarea |
| `ShipmentsTest.php`, `InnoshipFlowTest.php` (pagina) | `ShipmentsTest` (meniul stărilor, filtrele, rândurile, acțiunile, comanda ștearsă, starea necunoscută), `InnoshipFlowTest` (Generează AWB, urmărirea, eticheta) |
| `Loading/Http/LoadingController` și `loading::index` (`warehouse/loading`) | `Modules/Loading/Http/LoadingPagesController`, `Modules/Loading/Views/Index.cshtml`; fără `?date=` (sau cu una care nu există), ultimul plan confirmat (`Request.AskedDay`) |
| `History/Http/HistoryController` și `history::index` | `Modules/History/Http/HistoryPagesController`, `Modules/History/Views/Index.cshtml`; `?date=` implicit azi |
| `LoadingTest.php`, `HistoryPageTest.php` (paginile) | `LoadingTest` (plus un test nou: ordinea, opririle, ce e de cules, butonul, cine a încărcat, fără plan), `ParcelsApiTest` (Istoricul) |

**Diferențe față de Laravel, la pagini:**
- Pagina 429 („Prea multe încercări”) e ca celelalte. Laravel n-avea una a lui și arăta pagina
  lui, în engleză („Too Many Requests”).
- În API și din JavaScript, o eroare nu primește pagină: răspunsul rămâne cum era (gol sau JSON).
- `/errors/404`, deschisă direct, nu e o pagină: 404.
- Formularul de login duce mai departe pagina cerută înainte (`?ReturnUrl=`). Laravel o ținea
  în sesiune.
- Linkurile sunt relative la aplicație (`/orders`), nu adrese întregi (`http://firma/orders`).
  Browserul le deschide la fel.
- Diacriticele rămân ca atare în HTML (`WebEncoderOptions`), ca în Blade.
- În adrese, spațiul din căutare e `%20`, nu `+` (`http_build_query`). Browserul le citește la fel.
- **Pagina Comenzi spune când nu e nicio comandă.** În Blade, `@if (! $orders)` întreba de
  obiectul paginator, care e mereu adevărat, deci „Nicio comandă pentru filtrele alese.” nu
  apărea niciodată. .NET îl arată când pagina n-are rânduri.
- `?per_page=` trebuie să fie chiar 20, 50 sau 100. PHP lua și „50abc” ca 50 (`(int)`).
- Rândurile listei de cules (`data-lines`, JSON) au cantitățile ca `6`, nu `6.0` (`json_encode`).
  JavaScript-ul citește același număr.
- Encoderul HTML din .NET scrie câteva semne ca entități (`+` ca `&#x2B;`, `'` ca `&#x27;`).
  Browserul le arată la fel. Unde Blade le scria ca atare și textul e sigur (Locații: „+1”),
  .NET le scrie tot ca atare.
- **Logo-ul firmei se vede și fără cont** (hotărât pe 21.11.2026, după migrare). În PHP,
  `/company-logo` cerea cont (`AuthTest.testGuestSeesOnlyTheLoginPage`), deci pe pagina de
  login imaginea primea o redirecționare spre login și nu apărea. Încărcarea și ștergerea
  logo-ului rămân ale administratorului.
- Foile de tipărit nu încarcă interfața: bara lor de sus își ia culorile din tema standard,
  scrisă în pagină (aceleași valori ca `_tokens.scss`, verificate de test). Laravel le punea din
  pagina Aspect, iar fără ea rămâneau culorile vechi de rezervă.

## Cum se traduce codul

| PHP | C# |
|---|---|
| `Tms\Fleet\Vehicle` | `Tms.Fleet.Vehicle` (proiectul `Tms.Core`, folderul `Fleet/`) |
| `final readonly class` | `sealed record`; egalitatea compară și listele din el, unde e nevoie (`Carrier`) |
| `interface FleetRepository` | `interface IFleetRepository` |
| repository-uri, HTTP, secrete | asincrone: `Task<IReadOnlyList<Vehicle>> AllAsync(CancellationToken)` |
| `toArray()`, `jsonSerialize()` | `ToJson()` → `JsonObject`, cu cheile în aceeași ordine |
| `fromRow(array $row)` | `FromRow(Row row)`: `row.GetString("id")`, `row.GetInt32("cargo_l")` |
| `fromArray(array $row)` | `FromArray(JsonObject row)`: `row["color"].ReadInt32(fallback: 1)` |
| array asociativ (ordinea contează) | `OrderedDictionary` expus ca `IReadOnlyDictionary` |
| tabel de căutare (ordinea nu contează) | `FrozenDictionary` |
| `enum Method: string` | `enum Method` + `Method.Flota.Value`, `.Title`, `.Label`, `Method.TryFrom("flota")` |
| metode fără parametri care doar citesc | proprietăți: `key()` → `Key`, `colorToken()` → `ColorToken` |
| `int\|float` (praguri, costuri, tarife) | `double`, ca float în PHP: costurile din plan sunt estimări, iar sumele trebuie să iasă la fel |
| `Clock`, `SystemClock` | `TimeProvider`; în aplicație `RomanianClock` (fusul Europe/Bucharest) |
| `FixedClock`, `MovableClock` (teste) | `TestClock.At(new DateTime(...))` → `FakeTimeProvider` |
| ora locală din bază | `RomanianClock.At(dateTime)` → `DateTimeOffset` cu decalajul zilei |
| `LogicException` | `ArgumentException` / `InvalidOperationException` |
| `number_format`, `sprintf` | aceleași rezultate, verificate cu valori luate din PHP (`FormatsTest`) |
| `round()` | `Rounding.Round(value, digits)`: jumătatea în sus, pe valoarea zecimală (2,675 → 2,68) |
| JSON păstrat întocmai (liniile comenzii, detaliile din istoric) | `JsonElement`, care nu se mai schimbă; se citește cu `.Field("qty").ReadDouble()` |
| ora ca text `Y-m-d H:i:s` (`receivedAt`) | `DateTime` (ora României); în JSON, același text |
| `Point::of($array)`, `Geometry::key($array)` | `new Point(lat, lng)`, `point.Key` |
| array-urile rutării (`matrix`, `route`) | `RoadMatrix`, `RoadRoute`, `RoadDistance` |
| `Routing\HttpClient` + `LaravelHttpClient` | `IHttpTransport` (una singură pentru rutare și integrări) |
| `LaravelHttpTransport` | `HttpClientTransport`, în nucleu: `HttpClient` e parte din .NET, nu din framework |
| `DomainException` | `Tms.Shared.DomainException`; excepțiile domeniului au sufixul `Exception` (`InvalidArrivalStepException`) |
| `Settings::DEFAULTS` / `Settings::defaults()` | `CompanySettings.DefaultValues()` (JSON, o copie nouă) / `CompanySettings.Defaults()` |
| `trim`, `mb_substr`, `mb_strlen`, `strtoupper` | `Texts.Trim`, `Texts.Left`, `Texts.Length`, `Texts.UpperAscii` (aceleași rezultate) |
| `(string) $float` | `Texts.Number(value)`: 2.0 → „2”, 2.5 → „2.5” |
| `is_numeric($value)` | `node.IsNumeric`; un text e număr doar dacă arată ca unul („9.5”, nu „9,5” sau „NaN”) |
| `with([...])` pe un obiect readonly | `this with { ... }` pe record |
| o proprietate și o metodă statică cu același nume (`$plate`, `plate()`) | metoda primește alt nume: `Arrival.NormalizePlate` |
| `MoveTarget::method()`, `vehicle()`, `carrier()` | `MoveTarget.ToMethod`, `ToVehicle`, `ToCarrier` (numele simple sunt ale tipurilor `Method`, `Vehicle`, `Carrier`) |
| `spl_object_id($assignment)` ca cheie | `Dictionary<Assignment, PlannedOrder>`: cheia e chiar obiectul |
| `isTarget(mixed $target)` | `IsTargetAsync(JsonNode? target)`: ce a trimis pagina, oricum ar fi |
| liste primite de la repository-uri, puse în plan | copiate (`[.. list]`): planul nu se poate schimba prin ele |
| o metodă cu numele clasei (`Pick::pick()`) | alt nume: `Pick.Collect(...)`; în serviciu rămâne `PickingService.PickAsync` |
| `Location::RECEIVING` și `Location::receiving()` | `Location.ReceivingCode` (textul) și `Location.Receiving()` (locația) |
| chei compuse ca text („A-02-1\|SKU-1”) | tuple: `(Location, Sku)` |
| corpul unui răspuns HTTP (string în PHP, adică octeți) | `HttpResponse.Content` (octeți: eticheta PDF rămâne întreagă); `Body` e textul, pentru JSON |
| `Gateways`: cheie → `fn (Carrier) => adaptor` | cheie → `(Carrier, CancellationToken) => ValueTask<ICarrierGateway>`: adaptorul își citește cheia API din `ISecrets`, asincron |
| `ShipmentEvent::MANUAL`, `PLAN`, `CARRIER` | `ShipmentEventSource` (enum, cu `Value` ca în bază) |
| coletele cererii ca array-uri `l, w, h, kg` | `Package` |
| `InnoshipConfig` cu adrese text | `Uri`; fără adresă, cele de producție |
| trait-ul `Correctable` (`withValue` după numele proprietății) | `ParcelLabel.Set`: câte un `with` pentru fiecare `LabelField`, verificat de compilator |
| câmpuri `int\|float\|string` pe foaie (greutatea, oprirea) | `LabelValue`: număr din comandă, text scris de mână, la fel în JSON |
| `QrSvg` (chillerlan/php-qrcode) | `QrSvg.Render` cu QRCoder: tot textul într-un segment de octeți (`forceUtf8`), deci aceeași matrice și același SVG, octet cu octet |
| query builder-ul Laravel (`$this->db->table(...)`) | SQL scris de mână, prin Dapper: `await using var db = await database.OpenAsync(ct)`, apoi `db.RowsAsync(sql, new { number })` |
| `whereIn('number', $numbers)` | `number = ANY(@numbers)`, cu un tablou (`string[]`) |
| `updateOrInsert` | `INSERT ... ON CONFLICT (...) DO UPDATE` |
| `insert(array_chunk($rows, 100))` | un singur `INSERT ... SELECT FROM unnest(@a, @b) WITH ORDINALITY`, în ordinea listei |
| `$db->transaction(fn () => ...)` | `await using var db = await database.BeginAsync(ct)` ... `await db.CommitAsync()`; fără commit se anulează |
| `$at->format('Y-m-d H:i:s')` spre bază | `DbValues.Local(at)`: ora României, la secundă |
| `new DateTimeImmutable($row->at)` | `row.GetTime("at")` (`GetTimeOrNull`, `GetDay`) |
| `json_encode(..., JSON_UNESCAPED_UNICODE)` | `DbValues.Json(...)`: diacriticele rămân ca atare |
| ordinea lăsată de PostgreSQL (fără `orderBy`) | `ORDER BY` explicit: distanțele după `from_key, to_key` (ordinea din `rutare.json`), corecturile după cheie, încărcăturile și listele de culegere după id |
| `php artisan migrate` | `dotnet Tms.Web.dll migrate` (`Migrator`, cu DbUp): scripturile noi din `Infrastructure/Schema`, în ordinea numelui |
| PHPStan | analizoarele .NET (`latest-recommended`); avertismentele sunt erori |

**De știut în C# 14:** în proprietățile din blocurile `extension(...)`, parametrul nu se
poate numi `field`. Acolo `field` e cuvântul pentru câmpul din spatele proprietății, iar
compilatorul refuză blocul.

**O diferență voită:** data de pe foaie (`LabelField.Date`) trebuie să fie o zi care există.
PHP accepta „2026-02-30” și o muta în 2 martie; .NET o refuză („Alege o dată.”). Pagina
trimite oricum o dată din calendar.

**Încă o diferență voită: căutarea în istoric caută textul așa cum e scris.** PHP punea un
backslash în fața lui `%` și `_` (`addcslashes`), dar îi spunea bazei că escape-ul e `!`
(`ESCAPE '!'`). Așa că o căutare cu `%`, `_` sau `!` căuta de fapt și un backslash, deci nu
găsea nimic. .NET le escapează cu `!`, deci „CMD_1” găsește „CMD_1”, ca în istoricul din
memorie. Testul PHP („%” nu găsește nimic) trece la fel.

**Numărătoarea expedierilor** (`CountsAsync`) are doar stările cunoscute: cheia e
`ShipmentStatus`. În PHP avea și stările necunoscute („stare-veche”), dar `ShippingService`
le arăta oricum doar pe cele cunoscute. Pagina vede aceleași numere.

**Nume schimbate.** O clasă nu poate purta numele namespace-ului ei. Din alt namespace,
`History` ar însemna namespace-ul, nu clasa. Așa că `History\History` devine
`HistoryLog`, iar `Settings\Settings` devine `CompanySettings`.
`History\Action` devine `HistoryAction`, pentru că `Action` e delegatul din `System`.

În nucleu nu se citește direct `DateTime.Now`, `DateTimeOffset.UtcNow`,
`TimeProvider.System` sau `Environment.GetEnvironmentVariable`. Ora vine din
`TimeProvider`-ul primit, iar setările de la aplicație. `ArchitectureTest` pică altfel.

## Cum se verifică

- **Fișierele golden** (`tests/Support/golden/*.json`) le-a făcut aplicația PHP, pe datele de
  test (`tests/Support/fixtures/*.json`). Ce dă .NET trebuie să fie identic: aceleași chei, în
  aceeași ordine, aceleași texte și numere. `Golden.AssertMatches` compară valorile, nu textul,
  deci `207.0` din PHP e egal cu `207` din .NET. Iar `[]`, cum scrie PHP un obiect gol, e egal
  cu `{}`. De acum le citește doar .NET: o schimbare voită de comportament se face în fișier,
  de mână, și se verifică diferența în git.
- **Testele PHP** se portează unu-la-unu, cu aceleași nume (fără prefixul `test`).
- **Comparațiile se verifică și ele:** după ce un test golden trece, se strică temporar
  codul, ca să se vadă că testul pică. Planurile pică la volumul util al dubei și la
  2-opt. Culegerea pică (6 teste) dacă ia și de pe rafturile blocate. Costul de pornire
  a unei mașini (50 km) nu se putea verifica; s-a înlocuit cu regula lui (vezi mai jos).
- **Testul în browser** (`tests/e2e/navigare.mjs`, 34 de verificări) a trecut pe .NET pe
  21.11.2026, fără nicio eroare de server. Baza era o copie a bazei de dezvoltare din Laravel,
  cu datele mutate pe ziua de azi, peste care a rulat `migrate`.

## Hotărât după migrare

Lucruri găsite la portare care păreau greșite sau inutile în PHP. La portare au rămas ca în
PHP, iar după ștergerea lui Laravel s-au hotărât (21.11.2026):

- **Logo-ul pe pagina de login:** se vede și fără cont (vezi „Diferențe față de Laravel, la
  pagini”).
- **Coloanele pentru funcțiile de autentificare oprite:** scoase din schemă (`0003`, vezi
  „Schema”).
- **Costul de pornire a unei mașini (`START_KM`, 50 km) nu schimba nicio decizie, deci s-a
  scos.** O comandă mare intra pe o cursă pornită cu un ocol de cel mult depozit → comandă →
  depozit, adică exact cât ar face o mașină nouă, pentru că cel mai scurt drum între două
  opriri nu e mai lung decât ocolul prin depozit. Cursa pornită era deci mereu mai ieftină, iar
  peste `MaxDetourBigKm` era exclusă oricum. Ce rămâne e regula pe care o dădeau cei 50 km,
  scrisă direct (`FleetRoutes.IsBetter`): o cursă pornită, în limita ocolului din Setări, are
  întâietate față de o mașină nouă. Planurile golden au rămas identice. Doar pe distanțe reale
  ciudate (un drum mai rapid, dar mult mai lung decât ocolul prin depozit) .NET ia acum cursa
  pornită și când PHP ar fi pornit altă mașină: acolo contează limita din Setări, ca în textul
  ei („Mai departe de cursă, pornește altă mașină”). Testul: `PlannerTest.BigOrderTakesAStartedTripBeforeANewVan`.

Pornirea, configurarea și testele: în [README](README.md).

## Structura

```
Tms.slnx                  soluția
global.json               SDK-ul .NET (10.0.4xx) și motorul de teste
Directory.Build.props     setările comune: net10.0, nullable, avertismente = erori
Directory.Packages.props  versiunile pachetelor NuGet, într-un singur loc
src/Tms.Core/             nucleul (din core/; straturile și convențiile în README.md)
src/Tms.Web/              aplicația (din app/): Infrastructure/ (baza, migrările, setările;
                          Keys/: cheia aplicației și secretele), Accounts/ (conturile, intrarea,
                          sesiunea), Http/Controllers/ (API-ul, paginile platformei, erorile),
                          Shell/ (navigarea, fereastra paginilor), Views/ (Razor: layout-ul,
                          bara de sus, loginul, erorile, Setările),
                          Modules/ (cadrul și modulele: Platform/, Orders/ ...), Search/, Attention/,
                          Modules/<Modul>/Infrastructure/ (repository-urile din bază) și
                          Modules/<Modul>/Views/ (paginile modulului),
                          Assets/ (interfața: JS, SCSS, scena 3D) și wwwroot/ (ce se servește
                          ca atare; build/ îl face Vite)
package.json, vite.config.js  interfața: Vite, Bootstrap, Leaflet, three.js
tests/Tms.Testing/        ce folosesc toate testele: golden, datele fixe, ceasul, nucleul în memorie
tests/Tms.Core.Tests/     testele nucleului (din tests/Unit și tests/Characterization)
tests/Tms.Web.Tests/      testele aplicației, pe PostgreSQL (din tests/Integration și tests/Feature)
tests/Support/            datele fixe (fixtures/) și referințele (golden/), făcute de PHP
tests/e2e/                testul în browser (navigarea fără reîncărcare)
```
