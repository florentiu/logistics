# Nucleul TMS (`core/`, namespace `Tms\`)

Aici e logica de transport: planificarea, foile pentru colete, e-Transport și rutarea.
Nucleul e PHP simplu și **nu depinde de niciun framework**. CodeIgniter (în `app/`) e
doar stratul care leagă nucleul de HTTP, baza de date și fișiere.

**Regula:** în `core/` nu apar `CodeIgniter\`, `Config\`, `App\`, funcții CodeIgniter
(`site_url()`, `db_connect()`, `env()`, `service()`…) sau constantele lui (`WRITEPATH`,
`APPPATH`…). [`tests/unit/ArchitectureTest.php`](../tests/unit/ArchitectureTest.php) pică
dacă regula e încălcată. Bibliotecile independente de framework sunt în regulă (de ex.
`chillerlan/php-qrcode` pentru codurile QR).

## Straturile

```
 browser (src/, JS)
        │  JSON / HTML, aceleași rute
 app/   CodeIgniter ── Controllers: citesc cererea → apelează nucleul → răspuns HTTP
        │              Autentificare (Shield) și CSRF, filtrele DemoData și ApiAuth
        │              Views, migrări, seeder-e, LogoFiles
        │              Infrastructure/: implementările interfețelor (baza de date, HTTP, URL)
        │              Config/Services.php: singurul loc unde se leagă totul
        ▼
 core/  Tms\ ───────── logica; vorbește cu exteriorul doar prin interfețe
```

## Ce e în nucleu

| Namespace | Ce face |
|---|---|
| `Tms\Planning` | `Planner` (algoritmul pe trasee), `PlanService` (planul zilei, mutări, confirmare, setări), `Settings` (valori implicite + validare), `Depot` |
| `Tms\Labels` | `ParcelLabels`: foile din tiplă, corecturile de mână, lista coletelor pe transport |
| `Tms\ETransport` | `ETransport` (XML-ul ANAF + validarea pe schemă, în `schema/`), `TripDeclarations` (declarațiile unei curse), excepțiile pentru erori |
| `Tms\Routing` | `OsrmRoads` (serverul de rutare, cu cache), `EstimatedRoads` (fără server), `Geometry` |
| `Tms\Geo` | `Locations`: zone, localități, județe |
| `Tms\Orders`, `Tms\Fleet` | interfețele pentru comenzi și flotă, `OrderNumber` (CMD-30001) |
| `Tms\Demo` | `DemoData` (date demo deterministe pe zi), `OrderSimulator` |
| `Tms\Shared` | `Clock` (`SystemClock`, `FixedClock`), `UrlGenerator` |

## Interfețele și implementările lor

| Interfață (în `core/`) | În aplicație (`app/Infrastructure/`) | În teste (`tests/_support/InMemory/`) |
|---|---|---|
| `Orders\OrderRepository` | `DbOrderRepository` | `InMemoryOrders` |
| `Fleet\FleetRepository` | `DbFleetRepository` | `InMemoryFleet` |
| `Planning\SettingsRepository` | `DbSettingsRepository` | `InMemorySettings` |
| `Planning\PlanRepository` (mutări, planuri confirmate) | `DbPlanRepository` | `InMemoryPlans` |
| `Labels\LabelOverrideRepository` | `DbLabelOverrideRepository` | `InMemoryLabelOverrides` |
| `Routing\RoadNetwork` | `OsrmRoads` din nucleu, cu `CiHttpClient` + `DbRoadCache` | `EstimatedRoads` |
| `Shared\UrlGenerator` | `CiUrlGenerator` | o clasă anonimă în `InMemoryTms` |
| `Shared\Clock` | `SystemClock` | `FixedClock` |

Obiectele se construiesc în [`app/Config/Services.php`](../app/Config/Services.php):
`planService`, `parcelLabels`, `tripDeclarations`, `orderSimulator`, `roads`, `clock`,
`logoFiles`. Controllerele le cer cu `service('planService')` etc. `planService` și
`parcelLabels` dau un obiect nou la fiecare apel, deci planul se calculează din nou.
Ceasul e comun, iar în teste se poate înlocui:
`Services::injectMock('clock', new FixedClock(...))`.

## Convenții

- Datele circulă ca **array-uri**, în forma JSON-ului din API. Obiecte tipizate
  (`Order`, `Vehicle`, `Plan`) se pot introduce mai târziu, pas cu pas.
- „Acum” vine din `Clock`, niciodată din `date()` sau `new DateTimeImmutable()`.
  Astfel planul unei zile se poate calcula și testa la orice oră.
- Erorile de domeniu sunt excepții (`DomainException` și subclasele din
  `Tms\ETransport`). Controllerul le transformă în coduri HTTP.
- Textele pentru utilizator sunt în română. Nu apar nume de clienți sau furnizori.
  Tot ce ține de firmă (nume, logo, depozit) vine din Setări.

## Testele

```
vendor/bin/phpunit --no-coverage
```

- `tests/characterization/`: comportamentul aplicației pe date și oră fixe
  (18.11.2026, 17:00), comparat cu referințele din `tests/_support/golden/`.
  Dacă schimbi **intenționat** comportamentul, regenerezi referințele cu
  `UPDATE_GOLDEN=1 vendor/bin/phpunit --no-coverage` și verifici diferența în git
  înainte de commit.
- `tests/unit/`: nucleul în memorie, fără bază de date și fără framework
  (dă exact aceleași referințe ca prin baza de date), plus testul de arhitectură.
- `tests/feature/`: paginile și API-ul prin HTTP, cu routerul și controllerele reale.

Testele nu folosesc serverul de rutare (distanțele sunt estimate) și nici `.env`-ul
local (vezi `phpunit.dist.xml`).

## Pe alt framework

1. Implementezi interfețele din tabelul de mai sus. Implementările în memorie sunt
   cel mai scurt model, iar schema tabelelor e în `app/Database/Migrations/`.
2. Construiești obiectele ca în `app/Config/Services.php`.
3. Păstrezi rutele și JSON-ul din `app/Config/Routes.php`, ca frontend-ul să meargă
   neschimbat. Controllerele de acum arată ce face fiecare rută.
4. Pui datele demo la prima pornire (vezi `app/Filters/DemoData.php`).
5. Rulezi testele de caracterizare pe noile implementări: trebuie să dea aceleași
   referințe.

## Ce e încă provizoriu

- Conținutul coletelor (pe foi și în e-Transport) vine din catalogul demo,
  `DemoData::productFor`, după dimensiunea cutiei. Așa rămâne până vin liniile
  reale din comandă (ERP sau magazin).
- Lista paginată din pagina Comenzi și `/api/comenzi` folosesc direct `OrderModel`
  din CodeIgniter. Sunt interogări de afișare, nu logică.
- Migrațiile sunt în CodeIgniter.
