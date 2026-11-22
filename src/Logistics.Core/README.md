# Nucleul (`src/Logistics.Core`, namespace `Logistics.`)

Aici e logica: planificarea, sosirile, depozitul, încărcarea, expedierile, foile pentru
colete și rutarea. Nucleul e C# simplu și **nu depinde de niciun framework**. Aplicația
(`src/Logistics.Web`, ASP.NET Core) e doar stratul care leagă nucleul de HTTP, de baza de date
și de fișiere.

**Regula:** în nucleu nu apar ASP.NET, Dapper, Npgsql sau `Logistics.Web`, iar „acum” și setările
vin doar din ce primește (`TimeProvider`, nu `DateTime.Now`; nu `Environment`).
`ArchitectureTest` (`CoreDoesNotDependOnAnyFramework`,
`CoreReadsTimeAndSettingsOnlyFromWhatItIsGiven`) pică dacă regula e încălcată. Bibliotecile
independente de framework sunt în regulă, de exemplu QRCoder pentru codurile QR.

## Straturile

```
 browser (src/*.js)
        │  JSON / HTML
 Logistics.Web ────────── controllere (pagini Razor și API): citesc cererea → apelează nucleul → răspuns
        │           Accounts/ (conturile, intrarea, sesiunea), Shell/ (fereastra paginilor)
        │           Modules/<Nume>: modulele (comenzi, planificare, foi ...), fiecare cu
        │             legăturile, controllerele, view-urile, meniul, căutarea și ce e de rezolvat
        │           Infrastructure/: baza de date, cheile, adresele, Vite
        ▼
 Logistics.Core ───────── logica; vorbește cu exteriorul doar prin interfețe
```

În nucleu, namespace-urile stau și ele pe straturi. Fiecare folosește doar ce e sub el,
deci nu există dependențe circulare:

```
 6  Labels       foile pentru colete
 5  Loading      încărcarea pe curse: planul confirmat + ce e cules
 5  Shipping     expedierile prin transportatori
 4  Planning     planul zilei
 4  Warehouse    stocul: locații, depozitare, culegere, mișcări
 3  Settings     ce a ales firma: program, depozit, praguri, firma
 3  Inbound      sosirile de marfă: avize, poartă, rampe, recepție
 2  Orders  Routing  History
 1  Geo  Transport  Fleet
 0  Shared       ceasul, adresele, rândurile din bază, câmpurile JSON
```

`ArchitectureTest.CoreLayersOnlyLookDown` pică dacă un namespace folosește ceva de pe stratul
lui sau de mai sus, sau dacă apare un namespace nou fără strat.

## Ce e în nucleu

| Namespace | Ce face |
|---|---|
| `Logistics.Planning` | `PlanService` (planul de azi: calcul, mutări, confirmare) → `DayPlan` (ziua: fereastra, setările, confirmarea, mâine) → `Plan` (ce a hotărât planificarea) → `PlannedOrder` (comanda gata hotărâtă) și `Trip` (cursa gata făcută). `Planner` (propunerea și costurile), `FleetRoutes` (cursele flotei, regulă cu regulă), `Assignment` (comanda în lucru), `Route` (cursa în lucru, 2-opt), `TransportLookup` (transportul oricărei comenzi și filtrul din pagina Comenzi), `MoveTarget` (mutarea dispecerului), `PlanItem` (un rând al planului confirmat), `IPlanObserver` (cine află de un plan confirmat) |
| `Logistics.Settings` | `CompanySettings` (programul zilei, depozitul, regulile, firma; `WindowFor(zi)`), `PlanningRules` (pragurile din Setări), `Depot`, `Company` (datele firmei, logo-ul, regula CUI-ului), `SettingsDocument` (forma din API și din bază, cu valorile implicite), `SettingsSubmission` (ce trimite pagina Setări, pregătit) și `SettingsValidator` (regulile, FluentValidation), `SettingsStore` (citește, salvează, resetează, pune logo-ul), `ISettingsRepository` |
| `Logistics.Transport` | `Method` (neplanificat, flota, curierat), `Carrier` și `Carriers` (transportatorii firmei, din Setări; tot de aici vin coloanele planului), `InnoshipOptions` (ce cere integrarea Innoship, fără cheia API), `OrderTransport` (ce știm despre transportul unei comenzi) |
| `Logistics.History` | `HistoryLog` (cine a făcut o acțiune și când; o citește pe zile), `Entry` (o acțiune, cu valorile de atunci și textul ei), `HistoryAction`, `IHistoryRepository`. Scriu în el planificarea, foile, expedierile, sosirile, depozitul și încărcarea |
| `Logistics.Labels` | `ParcelLabels` (foile unei comenzi sau curse), `ParcelLabel` (foaia unui colet), `Recipient`, `Sender`, `TransportBlock`, `Content` (blocurile ei), `LabelFactory`, `LabelTransport`, `UitRequirement` (căsuța „UIT necesar”), `QrSvg` (codul QR, cu QRCoder), `LabelCorrections` și `CorrectionForm` (corecturile de mână, verificate și citite în tipul câmpului), `LabelField`, `ParcelList` (coletele zilei pe transport), `ParcelCode` (CMD-30337-03) |
| `Logistics.Inbound` | `InboundService` (pașii unei sosiri: poartă, rampă, recepție, plecare, anulare, diferențe lămurite; la recepție anunță `IReceiptObserver`-ii), `Arrival`, `ArrivalLine`, `ArrivalStatus`, `InboundRules`, `IArrivalRepository` |
| `Logistics.Warehouse` | `WarehouseService` (recepția în stoc, depozitarea cu locația sugerată, blocările), `PickingService` (listele de culegere, lipsurile și completarea lor, culegerea, încărcarea), `Pick`, `PickLine`, `PickStatus`, `Location`, `StockItem` (cât e și de când e în depozit cea mai veche marfă din locație: după ea se culege, FIFO), `StockMove`, `MoveKind`, `IWarehouseRepository`, `IPickRepository` |
| `Logistics.Loading` | `LoadingService` (încărcăturile planului confirmat: mașinile, cu ultima oprire întâi, apoi transportatorii; încărcarea doar când tot e cules), `Load`, `LoadOrder`, `LoadStatus`, `Loaded`, `ILoadRepository` |
| `Logistics.Shipping` | `ShippingService` (expedierile din planul confirmat, AWB scris sau generat, etichetă, stări de mână sau de la transportator), `Gateway.ICarrierGateway` și `Gateway.Gateways` (integrările), `Innoship.*` (adaptorul Innoship), `Shipment`, `ShipmentStatus` (mașina de stări, `Next`), `CarrierRequest` (generarea sau anularea AWB-ului cerută transportatorului, încă fără rezultat), `ShipmentEvent`, `IShipmentRepository` |
| `Logistics.Routing` | `DistanceMatrix` (distanțe reale sau estimate), `OsrmRoads` (serverul de rutare, cu cache), `EstimatedRoads` (fără server) |
| `Logistics.Geo` | `Point`, `Locations`: zone, localități, județe |
| `Logistics.Orders` | `Order` (și produsele de cules: liniile cu cod de produs), `Package`, `IOrderRepository` |
| `Logistics.Fleet` | `Vehicle`, `IFleetRepository` |
| `Logistics.Shared` | `RomanianClock`, `DocumentJson` (cum se citesc și se scriu documentele), `IUnitOfWork` (un caz de utilizare: tot sau nimic), `ConcurrentChangeException` (altcineva a schimbat între timp același lucru), `IUrlGenerator`, `Actor` și `ICurrentUser` (cine face acțiunea), `IHttpTransport` și `HttpClientTransport`, `ISecrets`, `RomanianFormat` (numerele pentru oameni, cu cultura `ro-RO`), `Quantities` (cantitățile de marfă: `decimal`, cel mult 3 zecimale) |

## Interfețele și implementările lor

| Interfață (nucleu) | În aplicație (`src/Logistics.Web`) | În teste (`tests/Logistics.Testing/Support/InMemory`) |
|---|---|---|
| `IOrderRepository` | `Modules/Orders/Infrastructure/DbOrderRepository` | `InMemoryOrders` |
| `IFleetRepository` | `Modules/Fleet/Infrastructure/DbFleetRepository` | `InMemoryFleet` |
| `ISettingsRepository` | `Infrastructure/DbSettingsRepository` | `InMemorySettings` |
| `IPlanRepository` (mutări, planuri confirmate) | `Modules/Planning/Infrastructure/DbPlanRepository` | `InMemoryPlans` |
| `IRoadCache` | `Modules/Planning/Infrastructure/DbRoadCache` | `InMemoryRoadCache` |
| `ILabelOverrideRepository` | `Modules/Labels/Infrastructure/DbLabelOverrideRepository` | `InMemoryLabelOverrides` |
| `IHistoryRepository` | `Modules/History/Infrastructure/DbHistoryRepository` | `InMemoryHistory` |
| `IShipmentRepository` | `Modules/Shipping/Infrastructure/DbShipmentRepository` | `InMemoryShipments` |
| `IArrivalRepository` | `Modules/Inbound/Infrastructure/DbArrivalRepository` | `InMemoryArrivals` |
| `IWarehouseRepository`, `IPickRepository` | `Modules/Warehouse/Infrastructure/DbWarehouseRepository` (stocul pe loturi de intrare; ținut pe loc cu `pg_advisory_xact_lock`), `DbPickRepository` (versiunea listei) | `InMemoryWarehouse` (aceleași loturi; ține minte ce produse s-au ținut pe loc), `InMemoryPicks` (aceeași versiune). `WarehouseRepositoryContractTest` le verifică pe amândouă cu aceleași teste |
| `ILoadRepository` | `Modules/Loading/Infrastructure/DbLoadRepository` | `InMemoryLoads` |
| `IRoadNetwork` | `OsrmRoads` din nucleu, cu `HttpClientTransport` și `DbRoadCache` | `EstimatedRoads` |
| `IUnitOfWork` | `Infrastructure/Database` (o tranzacție PostgreSQL; o unitate în alta e un savepoint) | `InMemoryUnitOfWork` (pașii rulează pe loc) |
| `IUrlGenerator` | `Infrastructure/AppUrls` | în `InMemoryCore` |
| `IHttpTransport` (integrări: orice metodă, antete, JSON) | `HttpClientTransport` | `FakeHttp` (server simulat) |
| `ISecrets` (chei API, criptate) | `Infrastructure/Keys/DbSecrets` | — |
| `ICurrentUser` | `Accounts/CurrentUser` (din cookie; în consolă, „Sistem”) | `FixedUser` |
| `TimeProvider` | `RomanianClock` | `TestClock.At(...)` (`FakeTimeProvider`) |

Legăturile sunt în modulele care le folosesc: `Register` din
`src/Logistics.Web/Modules/<Nume>/<Nume>Module.cs`, puse în aplicație de `AddModules`.

## Convenții

- **În nucleu se lucrează cu obiecte.** Repository-urile primesc și dau obiecte (`Order`,
  `Vehicle`, `PlannedOrder`, `OrderTransport` ...), iar momentele ca `DateTimeOffset` cu ora
  României. Transformarea în rânduri și înapoi o fac implementările din aplicație.
- **JSON există doar la margini:** documentele tipizate (`SettingsDocument`, `Package`, `OrderLine`, răspunsurile Innoship și OSRM; System.Text.Json, `DocumentJson`) și
  `ToJson()` (forma din API). Rândurile din bază le citesc implementările din aplicație, în
  record-uri, și dau mai departe obiectele domeniului.
- **Planul, odată făcut, doar se citește.** Tot ce ajunge din `DayPlan` e imuabil (`record` cu
  `init`, liste copiate), iar `PlanIsReadOnlyTest` verifică asta. Doar `Assignment` și `Route`
  se schimbă, în `Planner`, cât se face planul, apoi devin `PlannedOrder` și `Trip`.
- **Foaia unui colet** e un obiect cu blocuri tipizate. O foaie corectată e o foaie nouă
  (`label.With(...)`), iar `LabelField` spune ce câmpuri se pot corecta.
- „Acum” vine din `TimeProvider`, niciodată din `DateTime.Now`. Așa planul unei zile se poate
  calcula și testa la orice oră.
- **Un caz de utilizare care scrie se salvează tot sau deloc.** Serviciul își pune pașii în
  `IUnitOfWork.RunAsync` (o culegere: mișcările de stoc, lista și istoricul). Granița o pune
  serviciul, nu controllerul și nici repository-ul: el știe ce înseamnă cazul de utilizare.
  Repository-urile nu știu de unitate, iar observatorii (`IReceiptObserver`) rulează în
  unitatea celui care îi anunță. Un pas pe mai multe obiecte deodată („toate listele”) e câte
  o unitate pe obiect, ca unul care nu se poate face să nu le oprească pe celelalte. Altfel e
  când obiectele țin unul de altul: încărcarea unei mașini e o singură unitate, pentru că marfa
  nu pleacă doar pentru o parte din comenzi.
  `UnitOfWorkTest` și `AllOrNothingTest` (în `Logistics.Web.Tests`) o verifică pe PostgreSQL.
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
  furnizori; tot ce ține de firmă (nume, logo, depozit) vine din Setări.

## Testele

```sh
dotnet test --project tests/Logistics.Core.Tests
```

- Datele testelor sunt fixe (`tests/Support/fixtures/`, citite prin `TestData`), iar ceasul e
  oprit la 18.11.2026, 17:00.
- Testele cu instantanee (`tests/Logistics.Core.Tests/Snapshots`, și cele din `Logistics.Web.Tests` care
  citesc tabelele) compară rezultatul întreg, ca JSON, cu `tests/Support/snapshots/{nume}.json`.
  La o diferență, testul spune primul rând diferit și scrie rezultatul în `{nume}.received.json`.
  Dacă schimbi **intenționat** comportamentul, rulezi testele cu `LOGISTICS_UPDATE_SNAPSHOTS=1` și
  verifici diferența în git.
- Testele pe reguli (`tests/Logistics.Core.Tests/Unit`) testează nucleul în memorie, câte un test pe
  regulă: când schimbi o regulă, testul ei spune pe nume ce s-a stricat. Instantaneele spun *că*
  s-a schimbat ceva, testele pe reguli spun *ce*.
- Testele nu folosesc serverul de rutare (distanțele sunt estimate).

## Ce e încă provizoriu

- Nu știm încă ce produs e în fiecare colet. Pe foaie, câmpul „Conținut” rămâne gol și se scrie
  de mână sau se completează din aplicație, până vin datele din ERP.
- Lista paginată din pagina Comenzi și `/api/orders` sunt interogări de afișare, în
  `src/Logistics.Web/Modules/Orders/Infrastructure/OrderSearch`, nu în nucleu.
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
