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
        │              Views (Blade), migrări, seeder-e, comenzile tms:*
        │              Infrastructure/: implementările interfețelor (baza firmei, HTTP, URL, fișiere)
        │              Providers/AppServiceProvider.php: singurul loc unde se leagă totul
        ▼
 core/  Tms\ ───────── logica; vorbește cu exteriorul doar prin interfețe
```

Nucleul nu știe de firme. Laravel alege baza firmei după domeniu și o face
conexiunea implicită, iar implementările din `app/Infrastructure` lucrează pe
conexiunea curentă.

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

| Interfață (în `core/`) | În aplicație (`app/Infrastructure/`) | În teste (`tests/Support/InMemory/`) |
|---|---|---|
| `Orders\OrderRepository` | `DbOrderRepository` | `InMemoryOrders` |
| `Fleet\FleetRepository` | `DbFleetRepository` | `InMemoryFleet` |
| `Planning\SettingsRepository` | `DbSettingsRepository` | `InMemorySettings` |
| `Planning\PlanRepository` (mutări, planuri confirmate) | `DbPlanRepository` | `InMemoryPlans` |
| `Labels\LabelOverrideRepository` | `DbLabelOverrideRepository` | `InMemoryLabelOverrides` |
| `Routing\RoadNetwork` | `OsrmRoads` din nucleu, cu `LaravelHttpClient` + `DbRoadCache` | `EstimatedRoads` |
| `Shared\UrlGenerator` | `LaravelUrlGenerator` | o clasă anonimă în `InMemoryTms` |
| `Shared\Clock` | `SystemClock` | `FixedClock` |

Legăturile sunt în
[`app/Providers/AppServiceProvider.php`](../app/Providers/AppServiceProvider.php).

- **Interfețele** se rezolvă din nou la fiecare cerere a containerului (`bind`), deci
  planul se calculează pe datele firmei curente.
- **Controllerele** primesc ce le trebuie prin parametri: `PlanService`,
  `ParcelLabels`, `TripDeclarations` și altele.
- **Ceasul** e unul singur și se poate înlocui în teste:
  `$this->app->instance(Clock::class, new FixedClock(...))`.

## Convenții

- Datele circulă ca **array-uri**, în forma JSON-ului din API. Obiecte tipizate
  (`Order`, `Vehicle`, `Plan`) se pot introduce mai târziu, pas cu pas.
- „Acum” vine din `Clock`, niciodată din `date()` sau `new DateTimeImmutable()`.
  Așa planul unei zile se poate calcula și testa la orice oră.
- Erorile de domeniu sunt excepții (`DomainException` și subclasele din
  `Tms\ETransport`). Controllerul le transformă în coduri HTTP.
- Textele pentru utilizator sunt în română. Nu apar nume de clienți sau furnizori.
  Tot ce ține de firmă (nume, logo, depozit) vine din Setări.

## Testele

```
php artisan test
```

- `tests/Characterization/` compară comportamentul pe date și oră fixe
  (18.11.2026, 17:00) cu referințele din `tests/Support/golden/`, prin
  implementările Laravel, pe PostgreSQL.
- Dacă schimbi **intenționat** comportamentul, regenerezi referințele cu
  `UPDATE_GOLDEN=1 php artisan test` și verifici diferența în git înainte de commit.
- `tests/Unit/` testează nucleul în memorie, fără bază de date și fără framework
  (dă exact aceleași referințe), plus testul de arhitectură.
- `tests/Feature/` face cereri HTTP pe o firmă de test: pagini, API, acces, aspect,
  izolarea firmelor.

Testele nu folosesc serverul de rutare (distanțele sunt estimate). Adresa
aplicației e fixă (`phpunit.xml`), ca să apară aceeași în codurile QR.

## Pe alt framework

1. Implementezi interfețele din tabelul de mai sus. Implementările în memorie sunt
   cel mai scurt model, iar schema tabelelor e în `database/migrations/tenant/`.
2. Construiești obiectele ca în `AppServiceProvider`.
3. Păstrezi rutele și JSON-ul din `routes/tenant.php`, ca frontend-ul să meargă
   neschimbat.
4. Rulezi testele de caracterizare pe noile implementări: trebuie să dea aceleași
   referințe.

## Ce e încă provizoriu

- Conținutul coletelor (pe foi și în e-Transport) vine din catalogul demo
  (`DemoData::productFor`, după dimensiunea cutiei). Așa rămâne până vin
  produsele și liniile reale din ERP.
- Lista paginată din pagina Comenzi și `/api/comenzi` sunt interogări de afișare,
  în `app/Infrastructure/OrderSearch.php`, nu în nucleu.
