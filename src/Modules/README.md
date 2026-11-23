# Modulele (`src/Modules`)

Aplicația e un **modular monolith**: un singur proces și o singură bază, împărțite în module.
Un modul e un proiect, `src/Modules/Logistics.<Nume>`, cu tot ce ține de el, în trei părți:

```
Logistics.Warehouse/
  Domain/            logica: regulile, serviciile, interfețele (namespace Logistics.Warehouse.Domain)
  Infrastructure/    infrastructura: repository-urile și interogările (PostgreSQL), observatorii,
                     ce rulează în fundal
  Http/              web: controllerele (paginile și API-ul)
  Search/            web: ce se găsește în modul din căutarea aplicației (Ctrl K)
  Attention/         web: ce e de rezolvat în modul
  Views/Warehouse/   web: paginile Razor (Razor Class Library: ~/Views/Warehouse/Index.cshtml)
  WarehouseModule.cs le leagă: legăturile din DI, meniul, căutarea, permisiunile
```

## Proiectele

```
 browser (src/Logistics.Host/Assets)
        │  JSON / HTML
 Logistics.Host ─────────── pornirea, modulele instalate (InstalledModules), conturile, fereastra
        │                   paginilor, Setările (modulul platform), schema bazei, comenzile
        │                   instalării; leagă modulele între ele
        ▼
 Modules/Logistics.<Nume> ─ un modul: logica în Domain/, iar alături partea de ASP.NET și PostgreSQL
        │
        ▼
 Logistics.Platform ─────── pe ce se construiesc modulele: contractul unui modul (Module, meniul,
        │                   pornit sau oprit), baza (Database, DbSession), căutarea, „De rezolvat”,
        │                   ce folosesc paginile (Pager, Vite, pagina de eroare)
        ▼
 Logistics.Kernel ───────── ce împart toate modulele (logică): ceasul, unitatea de lucru, cine face
                            acțiunea, cantitățile, formatele, Geo
```

## Regulile

- **.NET și ASP.NET ne ajută peste tot; granițele sunt între cele trei părți.** `ArchitectureTest`
  (în `Logistics.Host.Tests`) pică dacă o parte folosește ce nu are voie:

  | Partea | Poate folosi | Nu poate folosi |
  |---|---|---|
  | **Logica**: Kernel și `Domain/` | .NET, `Microsoft.Extensions.*` (DI, `ILogger`, `IOptions`, configurarea), FluentValidation, QRCoder, logica altor module | ASP.NET web (`Microsoft.AspNetCore.*`), baza (Npgsql, Dapper, EF Core), Platform, infrastructura, web-ul |
  | **Infrastructura**: `Infrastructure/` | logica, baza, `Platform.Data`, `Microsoft.Extensions.*`, `EnabledModules` | ASP.NET web, web-ul |
  | **Web**: `Http/`, `Search/`, `Attention/`, view-urile | logica, tot ASP.NET, Platform (fără `Platform.Data`) | infrastructura, baza |

  Clasa modulului (`<Nume>Module`) le leagă pe toate. Ce citește web-ul din bază îi vine printr-o
  interfață din `Domain/` (`IOrderSearch`, `IShipmentSearch` ...), implementată în
  `Infrastructure/`. Așa configurarea bazei se schimbă fără să atingă logica sau paginile. În
  logică, „acum” vine din `TimeProvider` (nu `DateTime.Now`), iar setările din configurare (nu
  `Environment`). Un folder nou dintr-un modul trebuie trecut într-o parte (`ArchitectureTest.PartOf`).
- **Un modul folosește alt modul doar prin `Domain/`-ul lui**, nu prin paginile, controllerele
  sau repository-urile lui. Așa un modul se poate opri fără să strice altul. `ModuleArchitectureTest`
  (în `Logistics.Host.Tests`) pică altfel.
- **Ce module folosește un modul se vede în `.csproj`-ul lui.** Referințele nu trec mai departe
  (`DisableTransitiveProjectReferences`, în `src/Modules/Directory.Build.props`), iar compilatorul
  nu lasă două module să depindă unul de altul în cerc.
- **Când un modul de jos are nevoie de unul de sus, își face o interfață în `Domain/`**, iar
  modulul de sus o implementează: `IReceiptObserver` (Sosiri → Depozit: marfa recepționată intră
  în stoc), `IPlanObserver` (Planificare → Expedieri: expedierile planului confirmat),
  `IOrderTransports` (Comenzi ← Planificare: cu ce pleacă o comandă, în pagina Comenzi).

## Modulele și dependențele lor

Fiecare folosește și Kernel și Platform.

```
 Loading     → Planning, Warehouse, Orders, Fleet, Settings, History
 Labels      → Planning, Orders, Fleet, Settings, History
 Shipping    → Planning, Orders, Settings, History
 Planning    → Orders, Fleet, Settings, History
 Warehouse   → Inbound, Orders, History
 Orders      → Settings
 Inbound     → History
 Settings    (setările firmei și transportatorii)
 Fleet
 History
```

`Requires` din `<Nume>Module` e altceva: ce trebuie pornit pentru firmă ca paginile modulului să
aibă sens. Vehiculele, de exemplu, cer Planificarea pentru încărcarea din curse, fără să-i
folosească codul.

**Settings** nu e un modul care se pornește sau se oprește: e logica setărilor și a
transportatorilor, folosită de celelalte. Paginile Setărilor sunt în gazdă, la modulul
`platform`, pentru că folosesc Planificarea (flota, planul refăcut după salvare).

## Ce e în logică

| Namespace | Ce face |
|---|---|
| `Logistics.Planning.Domain` | `PlanService` (planul de azi: calcul, mutări, confirmare) → `DayPlan` (ziua: fereastra, setările, confirmarea, mâine) → `Plan` (ce a hotărât planificarea) → `PlannedOrder` (comanda gata hotărâtă) și `Trip` (cursa gata făcută). `Planner` (propunerea și costurile), `OrderRules` (pragurile din Setări aplicate unei comenzi: mare, cât costă), `FleetRoutes` (cursele flotei, regulă cu regulă), `Assignment` (comanda în lucru), `Route` (cursa în lucru, 2-opt), `TransportLookup` (transportul oricărei comenzi) și `PlannedOrderTransports` (același, pentru pagina Comenzi), `MoveTarget` (mutarea dispecerului), `PlanItem` (un rând al planului confirmat), `IPlanObserver` (cine află de un plan confirmat) |
| `Logistics.Planning.Domain.Dashboard` | `DashboardLayout` (aranjarea panoului principal: widgeturile, locul și mărimea lor; `Kinds`, `Default`), `DashboardLayoutValidator`, `DashboardLayouts` (aranjarea salvată sau cea implicită), `IDashboardLayoutStore` |
| `Logistics.Planning.Domain.Routing` | `DistanceMatrix` (distanțe reale sau estimate), `OsrmRoads` (serverul de rutare, cu cache), `EstimatedRoads` (fără server) |
| `Logistics.Settings.Domain` | `CompanySettings` (programul zilei, depozitul, regulile, firma; `WindowFor(zi)`), `PlanningRules` (pragurile din Setări), `Depot`, `Company` (datele firmei și regula CUI-ului), `SettingsDocument` (forma din API și din bază, cu valorile implicite), `SettingsSubmission` (ce trimite pagina Setări, pregătit) și `SettingsValidator` (regulile, FluentValidation), `SettingsStore` (citește, salvează, resetează), `ISettingsRepository` |
| `Logistics.Settings.Domain.Transport` | `Method` (neplanificat, flota, curierat), `Carrier` și `Carriers` (transportatorii firmei, din Setări; tot de aici vin coloanele planului), `InnoshipOptions` (ce cere integrarea Innoship, fără cheia API), `OrderTransport` (ce știm despre transportul unei comenzi) |
| `Logistics.History.Domain` | `HistoryLog` (cine a făcut o acțiune și când; o citește pe zile), `Entry` (o acțiune, cu valorile de atunci și textul ei), `HistoryAction`, `IHistoryRepository`, `IHistorySearch` (pagina Istoric). Scriu în el planificarea, foile, expedierile, sosirile, depozitul și încărcarea |
| `Logistics.Labels.Domain` | `ParcelLabels` (foile unei comenzi sau curse), `ParcelLabel` (foaia unui colet), `Recipient`, `Sender`, `TransportBlock`, `Content` (blocurile ei), `LabelFactory`, `LabelTransport`, `UitRequirement` (căsuța „UIT necesar”), `QrSvg` (codul QR, cu QRCoder), `LabelCorrections` și `CorrectionForm` (corecturile de mână, verificate și citite în tipul câmpului), `LabelField`, `ParcelList` (coletele zilei pe transport), `ParcelCode` (CMD-30337-03) |
| `Logistics.Inbound.Domain` | `InboundService` (pașii unei sosiri: poartă, rampă, recepție, plecare, anulare, diferențe lămurite; la recepție anunță `IReceiptObserver`-ii), `Arrival`, `ArrivalLine`, `ArrivalStatus`, `InboundRules`, `IArrivalRepository`, `IArrivalSearch` și `ArrivalSummary` (căutarea aplicației) |
| `Logistics.Warehouse.Domain` | `WarehouseService` (recepția în stoc, depozitarea cu locația sugerată, blocările), `PickingService` (listele de culegere, lipsurile și completarea lor, culegerea, încărcarea), `Pick`, `PickLine`, `PickStatus`, `Location`, `StockItem` (cât e și de când e în depozit cea mai veche marfă din locație: după ea se culege, FIFO), `StockMove`, `MoveKind`, `IWarehouseRepository`, `IPickRepository` |
| `Logistics.Loading.Domain` | `LoadingService` (încărcăturile planului confirmat: mașinile, cu ultima oprire întâi, apoi transportatorii; încărcarea doar când tot e cules), `Load`, `LoadOrder`, `LoadStatus`, `Loaded`, `ILoadRepository` |
| `Logistics.Shipping.Domain` | `ShippingService` (expedierile din planul confirmat, AWB scris sau generat, etichetă, stări de mână sau de la transportator), `Gateway.ICarrierGateway` și `Gateway.Gateways` (integrările), `Innoship.*` (adaptorul Innoship), `Shipment`, `ShipmentStatus` (mașina de stări, `Next`), `CarrierRequest` (generarea sau anularea AWB-ului cerută transportatorului, încă fără rezultat), `ShipmentEvent`, `IShipmentRepository`, `IShipmentSearch`, `ShipmentQuery` și `ShipmentRecord` (lista, căutarea, „De rezolvat”) |
| `Logistics.Orders.Domain` | `Order` (și produsele de cules: liniile cu cod de produs), `Package`, `IOrderRepository`, `IOrderTransports` (cu ce pleacă comenzile; îl dă Planificarea), `IOrderSearch`, `OrderQuery`, `OrderSort`, `OrderRecord` și `OrderTotals` (lista, `/api/orders`, căutarea) |
| `Logistics.Fleet.Domain` | `Vehicle`, `IFleetRepository` |
| `Logistics.Kernel` | `RomanianClock`, `DocumentJson` (cum se citesc și se scriu documentele), `IUnitOfWork` (un caz de utilizare: tot sau nimic), `ConcurrentChangeException` (altcineva a schimbat între timp același lucru), `IUrlGenerator`, `Actor` și `ICurrentUser` (cine face acțiunea), `IHttpTransport` și `HttpClientTransport`, `ISecrets`, `RomanianFormat` (numerele pentru oameni, cu cultura `ro-RO`), `Quantities` (cantitățile de marfă: `decimal`, cel mult 3 zecimale) |
| `Logistics.Kernel.Geo` | `Point`, `Locations`: zone, localități, județe |

## Interfețele și implementările lor

| Interfață (logica) | În aplicație | În teste (`tests/Logistics.Testing/Support/InMemory`) |
|---|---|---|
| `IOrderRepository` | `Logistics.Orders/Infrastructure/DbOrderRepository` | `InMemoryOrders` |
| `IOrderTransports` | `Logistics.Planning/Domain/PlannedOrderTransports` | — (pagina Comenzi se testează prin HTTP) |
| `IOrderSearch` (pagina Comenzi, `/api/orders`, Ctrl K) | `Logistics.Orders/Infrastructure/OrderSearch` | — (prin HTTP și `OrderSearchSnapshotTest`) |
| `IShipmentSearch` (pagina Expedieri, Ctrl K, „De rezolvat”) | `Logistics.Shipping/Infrastructure/ShipmentSearch` | — (prin HTTP) |
| `IHistorySearch` (pagina Istoric) | `Logistics.History/Infrastructure/DbHistoryRepository` | — (prin HTTP) |
| `IArrivalSearch` (Ctrl K) | `Logistics.Inbound/Infrastructure/ArrivalSearch` | — (prin HTTP) |
| `IDashboardLayoutStore` (aranjarea panoului) | `Logistics.Planning/Infrastructure/DbDashboardLayoutStore` | — (prin HTTP) |
| `IFleetRepository` | `Logistics.Fleet/Infrastructure/DbFleetRepository` | `InMemoryFleet` |
| `ISettingsRepository` | `Logistics.Settings/Infrastructure/DbSettingsRepository` | `InMemorySettings` |
| `IPlanRepository` (mutări, planuri confirmate) | `Logistics.Planning/Infrastructure/DbPlanRepository` | `InMemoryPlans` |
| `IRoadCache` | `Logistics.Planning/Infrastructure/DbRoadCache` | `InMemoryRoadCache` |
| `ILabelOverrideRepository` | `Logistics.Labels/Infrastructure/DbLabelOverrideRepository` | `InMemoryLabelOverrides` |
| `IHistoryRepository` | `Logistics.History/Infrastructure/DbHistoryRepository` | `InMemoryHistory` |
| `IShipmentRepository` | `Logistics.Shipping/Infrastructure/DbShipmentRepository` | `InMemoryShipments` |
| `IArrivalRepository` | `Logistics.Inbound/Infrastructure/DbArrivalRepository` | `InMemoryArrivals` |
| `IWarehouseRepository`, `IPickRepository` | `Logistics.Warehouse/Infrastructure/DbWarehouseRepository` (stocul pe loturi de intrare; ținut pe loc cu `pg_advisory_xact_lock`), `DbPickRepository` (versiunea listei) | `InMemoryWarehouse` (aceleași loturi; ține minte ce produse s-au ținut pe loc), `InMemoryPicks` (aceeași versiune). `WarehouseRepositoryContractTest` le verifică pe amândouă cu aceleași teste |
| `ILoadRepository` | `Logistics.Loading/Infrastructure/DbLoadRepository` | `InMemoryLoads` |
| `IRoadNetwork` | `OsrmRoads` (`Logistics.Planning/Domain/Routing`), cu `HttpClientTransport` și `DbRoadCache` | `EstimatedRoads` |
| `IUnitOfWork` | `Logistics.Platform/Data/Database` (o tranzacție PostgreSQL; o unitate în alta e un savepoint) | `InMemoryUnitOfWork` (pașii rulează pe loc) |
| `IUrlGenerator` | `Logistics.Host/Infrastructure/AppUrls` | în `InMemoryDomain` |
| `IHttpTransport` (integrări: orice metodă, antete, JSON) | `HttpClientTransport` (Kernel) | `FakeHttp` (server simulat) |
| `ISecrets` (chei API, criptate) | `Logistics.Host/Infrastructure/Keys/DbSecrets` | — |
| `ICurrentUser` | `Logistics.Host/Accounts/CurrentUser` (din cookie; în consolă, „Sistem”) | `FixedUser` |
| `TimeProvider` | `RomanianClock` | `TestClock.At(...)` (`FakeTimeProvider`) |

Căile din a doua coloană sunt sub `src/` (modulele sub `src/Modules/`). Legăturile le face
fiecare modul, în `Register` din `<Nume>Module.cs`; le pune în aplicație `AddModules`, cu lista
din `InstalledModules` (gazda).

## Un modul nou

1. `src/Modules/Logistics.<Nume>/Logistics.<Nume>.csproj`: `Sdk="Microsoft.NET.Sdk.Razor"`, cu o
   `ProjectReference` pentru fiecare modul folosit (Kernel și Platform vin din
   `src/Modules/Directory.Build.props`).
2. Logica în `Domain/`, apoi, după nevoie, `Infrastructure/`, `Http/`, `Search/`, `Attention/`, `Views/<Nume>/` (cu
   `Views/_ViewImports.cshtml`, ca la celelalte module) și clasa `<Nume>Module : Module`.
3. Un rând în `InstalledModules` și o `ProjectReference` în `Logistics.Host.csproj` (altfel
   `ArchitectureTest` pică: nu-l vede), în `tests/Logistics.Testing/Logistics.Testing.csproj` și
   în `Logistics.slnx`.
4. Pagina JS în `src/Logistics.Host/Assets/pages/<nume>.js`, tabelele într-un script nou în
   `src/Logistics.Host/Infrastructure/Schema`.

## Convenții

- **În logică se lucrează cu obiecte.** Repository-urile primesc și dau obiecte (`Order`,
  `Vehicle`, `PlannedOrder`, `OrderTransport` ...), iar momentele ca `DateTimeOffset` cu ora
  României. Transformarea în rânduri și înapoi o fac implementările din `Infrastructure/`.
- **JSON există doar la margini.** Documentele tipizate (`SettingsDocument`, `Package`, `OrderLine`,
  răspunsurile Innoship și OSRM) folosesc System.Text.Json. Forma din API a vehiculului și a
  planului zilnic este definită în `Logistics.Planning/Http`, în `VehicleResponse` și `DayPlanResponse`.
- **Planul, odată făcut, doar se citește.** Tot ce ajunge din `DayPlan` e imuabil (`record` cu
  `init`, liste copiate), iar `PlanIsReadOnlyTest` verifică asta. Doar `Assignment` și `Route`
  se schimbă, în `Planner`, cât se face planul, apoi devin `PlannedOrder` și `Trip`.
- **Foaia unui colet** e un obiect cu blocuri tipizate. O foaie corectată e o foaie nouă
  (`label.With(...)`), iar `LabelField` spune ce câmpuri se pot corecta.
- „Acum” vine din `TimeProvider`, niciodată din `DateTime.Now`. Așa planul unei zile se poate
  calcula și testa la orice oră.
- **Un caz de utilizare care scrie se salvează tot sau deloc,** chiar și peste module. Serviciul
  își pune pașii în `IUnitOfWork.RunAsync` (o culegere: mișcările de stoc, lista și istoricul).
  Granița o pune serviciul, nu controllerul și nici repository-ul: el știe ce înseamnă cazul de
  utilizare. Repository-urile nu știu de unitate, iar observatorii (`IReceiptObserver`) rulează
  în unitatea celui care îi anunță. Un pas pe mai multe obiecte deodată („toate listele”) e câte
  o unitate pe obiect, ca unul care nu se poate face să nu le oprească pe celelalte. Altfel e
  când obiectele țin unul de altul: încărcarea unei mașini e o singură unitate, pentru că marfa
  nu pleacă doar pentru o parte din comenzi.
  `UnitOfWorkTest` și `AllOrNothingTest` (în `Logistics.Host.Tests`) o verifică pe PostgreSQL.
- **Mai mulți oameni deodată.** Un pas care mută sau alocă stoc ține întâi pe loc produsele lui
  (`IWarehouseRepository.LockAsync`, o dată, la începutul unității), apoi verifică: ce a citit
  rămâne adevărat până salvează. Un obiect pe care îl pot schimba doi oameni deodată are o
  versiune (`Pick.Version`, `Shipment.Version`): salvarea peste o versiune veche aruncă
  `ConcurrentChangeException`, aplicația răspunde 409 (`ConcurrentChangeFilter`), iar pasul se
  reia pe ce e acum. Nu e o `DomainException`: pasul e corect, doar că pe date vechi.
  `StockConcurrencyTest` pornește pași deodată pe PostgreSQL, în ordinea hotărâtă de test.
- **Un apel la un sistem din afară nu stă într-o tranzacție.** Ce i se cere (generarea unui AWB)
  se notează întâi pe obiect, în unitatea ei (`Shipment.Asked`); apoi se face apelul, în afara
  tranzacției și până la capăt; apoi rezultatul se salvează, în altă unitate. Un al doilea clic
  găsește cererea și e refuzat. Integrarea spune dacă a refuzat clar (`GatewayException`) sau
  dacă nu se știe ce a făcut (`UncertainGatewayException`): atunci cererea rămâne, iar omul o
  lămurește după ce verifică la ea (`ShippingService.ResolveAsync`), niciodată o reîncercare pe
  ascuns, care ar putea face al doilea AWB.
- Erorile de domeniu sunt excepții (`DomainException` și subclasele cu sufixul `Exception`).
  Controllerul le transformă în coduri HTTP.
- **Adresele sunt în engleză** (`/orders?method=…&date=…`, `/labels/parcel/{nr}/{n}`,
  `/api/plan/moves`). Textele pentru utilizator sunt în română. Nu apar nume de clienți sau
  furnizori; numele firmei și depozitul vin din Setări.

## Testele

```sh
dotnet test --project tests/Logistics.Domain.Tests
```

- Datele testelor sunt fixe (`tests/Support/fixtures/`, citite prin `TestData`), iar ceasul e
  oprit la 18.11.2026, 17:00.
- Testele cu instantanee compară rezultatul întreg, ca JSON, cu `tests/Support/snapshots/{nume}.json`.
  Instantaneele planului zilnic se verifică prin HTTP în `Logistics.Host.Tests/Feature/PlanApiTest.cs`.
  La o diferență, testul spune primul rând diferit și scrie rezultatul în `{nume}.received.json`.
  Dacă schimbi **intenționat** comportamentul, rulezi testele cu `LOGISTICS_UPDATE_SNAPSHOTS=1` și
  verifici diferența în git.
- Testele pe reguli (`tests/Logistics.Domain.Tests/Unit`) testează logica în memorie, câte un test
  pe regulă: când schimbi o regulă, testul ei spune pe nume ce s-a stricat. Instantaneele spun
  *că* s-a schimbat ceva, testele pe reguli spun *ce*.
- Testele nu folosesc serverul de rutare (distanțele sunt estimate).

## Ce e încă provizoriu

- Interfața (`src/Logistics.Host/Assets`) și schema bazei (`src/Logistics.Host/Infrastructure/Schema`)
  sunt încă în gazdă, nu în module: un singur build Vite și un singur jurnal de migrări.
- Nu știm încă ce produs e în fiecare colet. Pe foaie, câmpul „Conținut” rămâne gol și se scrie
  de mână sau se completează din aplicație, până vin datele din ERP.
- Listele paginate (Comenzi, Expedieri, Istoric) și căutarea aplicației sunt interogări de
  afișare: în logică e doar interfața lor (`IOrderSearch` ...), SQL-ul e în `Infrastructure/`. Nu
  au variantă în memorie: le verifică testele prin HTTP, pe PostgreSQL.
- Unitatea de lucru e pusă în Depozit (`WarehouseService`, `PickingService`), în Sosiri
  (`InboundService`), în Expedieri (`ShippingService`) și în Încărcare (`LoadingService`).
  Planificarea și foile încă scriu pas cu pas: fiecare repository se salvează singur.
- Versiunea există pe listele de culegere și pe expedieri. Sosirile încă nu au: același pas
  trimis de două ori deodată (de exemplu o recepție) salvează sosirea de două ori. Stocul e
  totuși ferit, pentru că intrarea unui aviz se face o singură dată și sub blocarea produselor.
  Încărcăturile nu au nevoie de versiune: o mașină încărcată de două ori deodată e refuzată a
  doua oară, pentru că listele ei se citesc din nou după blocarea stocului.
- Coada de trimitere (outbox) pentru ERP vine odată cu integrarea ERP: abia atunci există cine
  s-o consume. Până atunci, singurul sistem din afară e transportatorul, întrebat ca mai sus.
