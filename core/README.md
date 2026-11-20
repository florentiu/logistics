# Nucleul TMS (`core/`, namespace `Tms\`)

Aici e logica de transport: planificarea, foile pentru colete, e-Transport și rutarea.
Nucleul e PHP simplu și **nu depinde de niciun framework**. Laravel (în `app/`) e
doar stratul care leagă nucleul de HTTP, bazele de date ale firmelor și fișiere.

**Regula:** în `core/` nu apar clase din framework (`Illuminate\`, `Laravel\`,
`Stancl\`…) sau din `App\`, helperi (`app()`, `config()`, `env()`, `url()`,
`now()`…) sau constantele framework-ului.
[`tests/Unit/ArchitectureTest.php`](../tests/Unit/ArchitectureTest.php) pică dacă
regula e încălcată. Bibliotecile independente de framework sunt în regulă, de
exemplu `chillerlan/php-qrcode` pentru codurile QR.

## Straturile

```
 browser (src/, JS)
        │  JSON / HTML
 app/   Laravel ────── Controllers: citesc cererea → apelează nucleul → răspuns HTTP
        │              Fortify (autentificare), CSRF, rolurile (Gate), firmele (stancl/tenancy)
        │              Modules/<Nume>: modulele (comenzi, planificare, foi ...), fiecare cu
        │                legăturile, rutele, meniul, view-urile și migrările lui
        │              Infrastructure/: adaptoarele comune (baza firmei, HTTP, URL, fișiere)
        │              Views (Blade) comune, comenzile tms:*
        ▼
 core/  Tms\ ───────── logica; vorbește cu exteriorul doar prin interfețe
```

Nucleul nu știe de firme. Laravel alege baza firmei după domeniu și o face
conexiunea implicită, iar implementările din `app/Infrastructure` lucrează pe
conexiunea curentă.

În nucleu, namespace-urile stau și ele pe straturi. Fiecare folosește doar ce e
sub el, deci nu există dependențe circulare:

```
 5  Labels       foile pentru colete
 4  Loading      încărcarea pe curse: planul confirmat + ce e cules
 4  ETransport   declarațiile pentru cursele din plan
 4  Shipping     expedierile prin transportatori
 3  Planning     planul zilei
 3  Warehouse    stocul: locații, depozitare, culegere, mișcări
 2  Settings     ce a ales firma: program, depozit, praguri, firma
 2  Inbound      sosirile de marfă: avize, poartă, rampe, recepție
 1  Orders  Routing  History
 0  Shared  Geo  Transport  Fleet
```

`ArchitectureTest::testCoreLayersOnlyLookDown` pică dacă un namespace folosește
ceva de pe stratul lui sau de mai sus, sau dacă apare un namespace nou fără strat.

## Ce e în nucleu

| Namespace | Ce face |
|---|---|
| `Tms\Planning` | `PlanService` (planul de azi: calcul, mutări, confirmare) → `DayPlan` (ziua: fereastra, setările, confirmarea, mâine) → `Plan` (ce a hotărât planificarea) → `PlannedOrder` (comanda gata hotărâtă) și `Trip` (cursa gata făcută). `Planner` (propunerea și costurile), `FleetRoutes` (cursele flotei, regulă cu regulă), `Assignment` (comanda în lucru), `Route` (cursa în lucru, 2-opt), `TransportLookup` (transportul oricărei comenzi și filtrul din pagina Comenzi; primește planul zilei, nu îl calculează), `MoveTarget` (mutarea dispecerului), `PlanItem` (un rând al planului confirmat: comanda, coloana, mașina, oprirea), `Insertion` |
| `Tms\Settings` | `Settings` (programul zilei, depozitul, regulile, firma; `windowFor($zi)`), `PlanningRules` (pragurile din Setări: ce e o comandă mare, pe unde pleacă cele mici, cât costă), `Depot` (depozitul ales), `Company` (datele firmei, logo-ul, regula CUI-ului), `SettingsForm` (validarea din pagina Setări, câmp cu câmp), `SettingsStore` (citește, salvează, resetează, pune logo-ul), interfața `SettingsRepository` |
| `Tms\Transport` | `Method` (enum: neplanificat, flota, curierat), `Carrier` și `Carriers` (transportatorii firmei, din Setări: cheie, nume, lei pe colet, integrare, culoare; tot de aici vin coloanele planului), `OrderTransport` (ce știm despre transportul unei comenzi: flota, un transportator, „mâine” sau necunoscut) |
| `Tms\History` | `History` (ține minte cine a făcut o acțiune și când, din `CurrentUser` și `Clock`; o citește pe zile), `Entry` (o acțiune, cu valorile de atunci și textul ei), `Action` (enum: mutare, mutări anulate, plan confirmat, foaie corectată, corecturi șterse, expedieri create, AWB introdus, stare expediere, pașii sosirilor), interfața `HistoryRepository`. Scriu în el `PlanService`, `ParcelLabels`, `ShippingService` și `InboundService` |
| `Tms\Labels` | `ParcelLabels` (foile unei comenzi sau curse: alege contextul), `ParcelLabel` (foaia unui colet), `Recipient`, `Sender`, `TransportBlock`, `Content` (blocurile ei), `Correctable` (schimbă un câmp al unui bloc), `LabelFactory` (o completează), `LabelTransport` (cu ce pleacă comanda; dă blocul transport), `QrSvg`, `LabelCorrections` (corecturile de mână), `LabelField` și `LabelLevel` (enum: ce se corectează și unde), `CorrectionForm` (validarea formularului), `ParcelList` (coletele zilei pe transport), `ParcelCode` (CMD-30337-03) |
| `Tms\ETransport` | `ETransport` (XML-ul ANAF + validarea pe schemă, în `schema/`), `TripDeclarations` (declarațiile unei curse), excepțiile pentru erori |
| `Tms\Inbound` | `InboundService` (pașii unei sosiri: poartă, rampă, recepție, plecare, anulare, diferențe lămurite; rampa ocupată nu primește alt camion; istoric; la recepție anunță `ReceiptObserver`-ii), `Arrival` (un aviz și drumul lui; fiecare pas doar din starea dinainte), `ArrivalLine` (un produs: anunțat, primit, deteriorat; diferențele), `ArrivalStatus` (enum), `InboundRules` (rampe, durata programării, toleranța, așteptarea la poartă), interfața `ArrivalRepository`, `InvalidArrivalStep`, `ArrivalNotFound` |
| `Tms\Warehouse` | `WarehouseService` (marfa bună dintr-o recepție intră în zona de recepție, o singură dată; depozitarea pe raft, cu locația sugerată; blocarea locațiilor; istoric), `PickingService` (comenzile fără listă; lista de culegere de pe rafturi: stocul cel mai vechi, fără rafturi blocate și fără ce e promis altor liste, restul lipsă; completarea lipsurilor când marfa intră; culegerea în zona de expediere; încărcarea, care scoate marfa din depozit; istoric), `Pick`, `PickLine` și `PickStatus` (lista și pașii ei), `Location` (raft, zona de recepție sau cea de expediere; blocată cu motiv), `StockItem`, `StockMove` și `MoveKind` (registrul de stoc), interfețele `WarehouseRepository` și `PickRepository`, `InvalidStockMove` |
| `Tms\Loading` | `LoadingService` (încărcăturile planului confirmat: mașinile, cu ultima oprire întâi, apoi transportatorii; încărcarea doar când tot e cules, prin `PickingService`; istoric), `Load` (o încărcătură și starea ei), `LoadOrder` (o comandă a ei, cu lista de culegere), `LoadStatus`, `Loaded` (încărcarea făcută), interfața `LoadRepository`, `InvalidLoad` |
| `Tms\Shipping` | `ShippingService` (expedierile: din planul confirmat ca `PlanObserver`, AWB scris sau generat, etichetă, stări de mână sau de la transportator, istoric), `Gateway\CarrierGateway` (integrarea unui transportator, Strategy) și `Gateway\Gateways` (registrul integrărilor), `Innoship\InnoshipGateway` (adaptorul Innoship) și `Innoship\InnoshipStatus` (codurile lor → stările noastre), `Shipment` (o expediere; se schimbă doar pe drumurile permise), `ShipmentStatus` (enum: mașina de stări, `next()`), `ShipmentEvent` (un pas), interfața `ShipmentRepository`, `InvalidTransition` |
| `Tms\Routing` | `DistanceMatrix` (distanțe reale sau estimate), `OsrmRoads` (serverul de rutare, cu cache), `EstimatedRoads` (fără server), `Geometry` |
| `Tms\Geo` | `Point`, `Locations`: zone, localități, județe |
| `Tms\Orders` | `Order` (și produsele de cules: liniile cu cod de produs), `Package`, interfața `OrderRepository` |
| `Tms\Fleet` | `Vehicle`, interfața `FleetRepository` |
| `Tms\Shared` | `Clock` (`SystemClock`, `FixedClock`), `UrlGenerator`, `Actor` și interfața `CurrentUser` (cine face acțiunea), `Quantity` (o cantitate, pentru oameni) |

## Interfețele și implementările lor

| Interfață (în `core/`) | În aplicație (`app/Infrastructure/`) | În teste (`tests/Support/InMemory/`) |
|---|---|---|
| `Orders\OrderRepository` | `DbOrderRepository` | `InMemoryOrders` |
| `Fleet\FleetRepository` | `DbFleetRepository` | `InMemoryFleet` |
| `Settings\SettingsRepository` (setările firmei, aspectul) | `DbSettingsRepository` | `InMemorySettings` |
| `Planning\PlanRepository` (mutări, planuri confirmate) | `DbPlanRepository` | `InMemoryPlans` |
| `Labels\LabelOverrideRepository` | `DbLabelOverrideRepository` | `InMemoryLabelOverrides` |
| `History\HistoryRepository` | `DbHistoryRepository` | `InMemoryHistory` |
| `Shipping\ShipmentRepository` | `DbShipmentRepository` | `InMemoryShipments` |
| `Inbound\ArrivalRepository` | `DbArrivalRepository` | `InMemoryArrivals` |
| `Warehouse\WarehouseRepository` | `DbWarehouseRepository` | `InMemoryWarehouse` |
| `Warehouse\PickRepository` | `DbPickRepository` | `InMemoryPicks` |
| `Loading\LoadRepository` | `DbLoadRepository` | `InMemoryLoads` |
| `Routing\RoadNetwork` | `OsrmRoads` din nucleu, cu `LaravelHttpClient` + `DbRoadCache` | `EstimatedRoads` |
| `Shared\UrlGenerator` | `LaravelUrlGenerator` | o clasă anonimă în `InMemoryTms` |
| `Shared\Clock` | `SystemClock` | `FixedClock` |
| `Shared\HttpTransport` (integrări: orice metodă, antete, JSON) | `LaravelHttpTransport` | `FakeHttp` (server simulat) |
| `Shared\Secrets` (chei API, criptate) | `DbSecrets` | — |
| `Shared\CurrentUser` | `LaravelCurrentUser` (din sesiune; în consolă, „Sistem”) | `FixedUser` |

Legăturile sunt în modulele care le folosesc: `register()` din
[`app/Modules/<Nume>/<Nume>Module.php`](../app/Modules/), încărcate de
[`ModulesServiceProvider`](../app/Providers/ModulesServiceProvider.php).

- **Interfețele** se rezolvă din nou la fiecare cerere a containerului (`bind`), deci
  planul se calculează pe datele firmei curente.
- **Controllerele** primesc ce le trebuie prin parametri: `PlanService`,
  `ParcelLabels`, `TripDeclarations` și altele.
- **Ceasul** e unul singur și se poate înlocui în teste:
  `$this->app->instance(Clock::class, new FixedClock(...))`.

## Convenții

- **În nucleu se lucrează cu obiecte.** Repository-urile primesc și dau obiecte:
  `Order`, `Vehicle`, `MoveTarget`, `PlannedOrder` (ziua confirmată),
  `OrderTransport`, `CorrectedFields`, iar momentele ca `DateTimeImmutable`.
  Transformarea în rânduri și înapoi o fac implementările. Ce nu se mai poate
  citi (o destinație sau un câmp care nu mai există) se lasă deoparte.
  `PlanService::plan()` dă un `DayPlan`. Foile de colet și e-Transport îl citesc
  prin metode (`$day->plan->trip('v1')`, `->order('CMD-30001')`,
  `->ordersWith(Method::Curier)`), nu prin chei de array.
- **Array-uri există doar la margini:** în `fromRow()` (rândul din bază) și în
  `toArray()` (JSON-ul din API; `DayPlan` e `JsonSerializable`, deci controllerul îl
  dă direct). Forma JSON-ului nu s-a schimbat.
- **Planul, odată făcut, doar se citește.** Tot ce ajunge din `DayPlan` la cine
  îl primește e `readonly` (`Plan`, `Trip`, `PlannedOrder`, `Order`, `Settings`…),
  iar `PlanIsReadOnlyTest` verifică asta.
- **Două obiecte se schimbă, și doar în `Planner`, cât se face planul:**
  `Assignment` (comanda în lucru) și `Route` (cursa în lucru). Se schimbă prin
  metode cu nume (`pickUpOnTheWay`, `leaveUnplanned`, `insert`), iar la sfârșit
  devin `PlannedOrder` și `Trip`. Ca în contabilitate: ciorna, apoi documentul
  semnat.
- **Foaia unui colet** e un obiect cu blocuri tipizate (`Recipient`, `Sender`,
  `TransportBlock`, `Content`), pe care view-ul de print le citește direct
  (`$l->recipient->name`, `$t->isFleet()`). O foaie corectată e o foaie nouă:
  `$label->with([...])` schimbă doar blocul câmpului (`Correctable`), iar
  `LabelField` spune ce câmpuri se pot corecta.
- Setările sunt un obiect (`$settings->cutoff`, `$settings->company->name`,
  `$settings->depot->point`). `Settings::DEFAULTS` rămâne singura sursă a
  valorilor implicite și a formei din API; cheile vechi din baza de date se ignoră
  la citire.
- Array-uri au rămas doar unde sunt date, nu concepte: datele de referință din
  `Locations`, liniile de marfă pentru e-Transport și JSON-ul de la margini
  (`toArray()`).
- „Acum” vine din `Clock`, niciodată din `date()` sau `new DateTimeImmutable()`.
  Așa planul unei zile se poate calcula și testa la orice oră.
- Erorile de domeniu sunt excepții (`DomainException` și subclasele din
  `Tms\ETransport`). Controllerul le transformă în coduri HTTP.
- **Adresele sunt în engleză** (căile și parametrii: `/orders?method=…&date=…`,
  `/labels/parcel/{nr}/{n}`, `/api/plan/moves`). Textele pentru utilizator sunt în
  română. Nu apar nume de clienți sau furnizori.
  Tot ce ține de firmă (nume, logo, depozit) vine din Setări.

## Testele

```
php artisan test
```

- Datele testelor sunt fixe (`tests/Support/fixtures/`, citite prin
  `Tests\Support\TestData`), iar ceasul e oprit la 18.11.2026, 17:00.
- `tests/Characterization/` compară comportamentul cu referințele din
  `tests/Support/golden/`, prin implementările Laravel, pe PostgreSQL.
- Dacă schimbi **intenționat** comportamentul, regenerezi referințele cu
  `UPDATE_GOLDEN=1 php artisan test` și verifici diferența în git înainte de commit.
- `tests/Unit/` testează nucleul în memorie, fără bază de date și fără framework,
  câte un test pe regulă. Când schimbi o regulă, testul ei spune pe nume ce s-a
  stricat:
  - planificarea: `PlannerTest`, `RouteTest`, `PlanningRulesTest`, `OrderTest`,
    `TransportLookupTest`, `PlanServiceTest`;
  - setările: `SettingsTest`;
  - e-Transport: `ETransportTest` (pragul, ce lipsește, XML-ul pe schema ANAF),
    `TripDeclarationsTest` (cursa, arhiva, mesajele de eroare);
  - foile: `LabelBlocksTest` (blocurile foii), `ParcelLabelTest` (corecturile),
    `ParcelLabelsTest` (foile din planul zilei, lista de colete);
  - istoricul: `HistoryTest` (cine, când, de unde → unde, câmpurile schimbate);
  - sosirile: `ArrivalTest` (pașii permiși, întârzierea, diferențele), `InboundServiceTest`
    (rampele, istoricul), iar prin HTTP `InboundTest`;
  - depozitul: `WarehouseServiceTest` (ce intră din recepție, sugestia, depozitarea,
    blocările), `PickingServiceTest` (rafturile alese, promisiunile, lipsurile și completarea lor, culegerea,
    încărcarea, pașii permiși), iar prin HTTP `WarehouseTest` și `PickingTest`;
  - încărcarea: `LoadingServiceTest` (încărcăturile și ordinea lor, stările, încărcarea
    doar când tot e cules, ce iese din depozit, istoricul), iar prin HTTP `LoadingTest`;
  - plus aceleași referințe ca prin bază și testele de arhitectură
    (`ArchitectureTest`, `PlanIsReadOnlyTest`);
  - modulele: `ModulesTest` (registrul: ce e pornit, dependențe, meniu, căutare),
    `NavigationTest` (secțiunile, taburile, scurtăturile), iar prin HTTP
    `CompanyModulesTest` (modul oprit pe firmă = 404, lipsește din navigare și din
    căutare).
- Testele de caracterizare (golden master) spun *că* s-a schimbat ceva, testele pe
  reguli spun *ce*. Exemplu: un prag pus greșit (`>=` în loc de `>`) nu schimbă
  nicio referință, pentru că în datele de test nu există o partidă de exact 500 kg,
  dar pică `testDeclarationIsRequiredOnlyAboveTheLimits`.
- `tests/Integration/` verifică repository-urile pe PostgreSQL: ce scriu în
  tabele, ce citesc înapoi și ce lasă deoparte.
- `tests/Feature/` face cereri HTTP pe o firmă de test: pagini, API, acces, aspect,
  izolarea firmelor.

Testele nu folosesc serverul de rutare (distanțele sunt estimate). Adresa
aplicației e fixă (`phpunit.xml`), ca să apară aceeași în codurile QR.

## Pe alt framework

1. Implementezi interfețele din tabelul de mai sus. Implementările în memorie sunt
   cel mai scurt model, iar schema tabelelor e în `database/migrations/tenant/` și
   în `app/Modules/*/migrations/`.
2. Construiești obiectele ca în `register()` al modulelor (`app/Modules/*`).
3. Păstrezi rutele și JSON-ul din `routes()` al modulelor, ca frontend-ul să meargă
   neschimbat.
4. Rulezi testele de caracterizare pe noile implementări: trebuie să dea aceleași
   referințe.

## Ce e încă provizoriu

- Nu știm încă ce produs e în fiecare colet. Pe foaie, câmpul „Conținut” rămâne gol
  și se scrie de mână sau se completează din aplicație, până vin datele din ERP.
  Declarațiile e-Transport folosesc liniile comenzii (coloana `lines`).
- Lista paginată din pagina Comenzi și `/api/orders` sunt interogări de afișare,
  în `app/Infrastructure/OrderSearch.php`, nu în nucleu.
