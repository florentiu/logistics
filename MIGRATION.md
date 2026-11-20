# Migrarea de la Laravel la .NET

Platforma trece de pe Laravel (PHP) pe ASP.NET Core (.NET 10, C# 14), pe ramura
`dotnet`. Motivul: clienții țintă sunt firme mari, care lucrează pe Dynamics AX și au
departamente IT obișnuite cu tehnologia Microsoft.

**Regula migrării:** .NET face exact ce face PHP. Cât durează migrarea nu apar funcții
noi. La final, Laravel se șterge complet și documentul acesta intră în README.

**Fără multi-tenant (hotărât pe 20.11.2026).** Platforma e un produs: o instalare e a unei
singure firme și are o singură bază de date. Partea multi-firmă din Laravel nu se portează:
stancl/tenancy, baza centrală (`tenants`, `domains`) și alegerea firmei după subdomeniu.
Schema bazei .NET e cea a bazei unei firme din Laravel. Nucleul nu știa oricum de firme.

## Ordinea

1. ~~.NET 10 SDK, soluția, CI~~
2. ~~Nucleul (`core/` → `src/Tms.Core`), strat cu strat, cu testele lui~~
3. **Platforma** (`src/Tms.Web`): o singură bază de date, autentificare (ASP.NET Identity), setări, aspect ← *aici*
4. Modulele, pe rând: Comenzi, Planificare, Depozit, Încărcare, Sosiri, Expedieri, e-Transport, Flotă, Etichete, Istoric
5. Paginile: Blade → Razor. JS-ul și SCSS-ul rămân, cu Vite.
6. Laravel se șterge; testul e2e (`tests/e2e/navigare.mjs`) trece pe .NET

## Nucleul: ce e portat

Straturile sunt cele din `core/README.md`, cu o singură diferență: `Shared` stă singur
dedesubt, pentru că în .NET are și citirea rândurilor (`Row`) și a JSON-ului
(`JsonFields`), pe care le folosesc toate celelalte.

| Strat | Namespace | Stare |
|---|---|---|
| 0 | Shared | portat |
| 1 | Geo, Transport, Fleet | portat |
| 2 | Orders, Routing, History | portat |
| 3 | Settings, Inbound | portat |
| 4 | Planning, Warehouse | portat |
| 5 | Loading, ETransport, Shipping | portat |
| 6 | Labels | portat |

| Test PHP | În .NET |
|---|---|
| `tests/Unit/ArchitectureTest.php` | `ArchitectureTest`: nucleul fără framework și straturile (modulele vin cu Tms.Web) |
| `tests/Unit/TimeZoneTest.php` | `TimeZoneTest` |
| `tests/Unit/CarriersTest.php` | `CarriersTest` |
| `tests/Unit/SettingsTest.php` | `SettingsTest` |
| `tests/Unit/PlanningRulesTest.php` | `PlanningRulesTest` |
| `tests/Unit/ArrivalTest.php` | `ArrivalTest`; CUI-urile datelor sintetice vin cu Tms.Web |
| `tests/Unit/InboundServiceTest.php` | `InboundServiceTest` |
| `tests/Characterization/PlanningCharacterizationTest.php` | `PlanningCharacterizationTest`: `plan-cu-mutari.json`, `plan-fara-mutari.json`, `tinte-mutari.json`, `localitati.json`, `setari.json`, în memorie; `zi-confirmata.json` citește tabelele, deci vine cu Tms.Web |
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
| `tests/Unit/ETransportTest.php` | `ETransportTest` |
| `tests/Unit/TripDeclarationsTest.php` | `TripDeclarationsTest` |
| `tests/Unit/ShippingTest.php` | `ShippingTest` |
| `tests/Unit/ShippingIntegrationTest.php` | `ShippingIntegrationTest` |
| `tests/Unit/InnoshipTest.php` | `InnoshipTest` |
| `tests/Unit/LabelBlocksTest.php` | `LabelBlocksTest` |
| `tests/Unit/ParcelLabelTest.php` | `ParcelLabelTest` |
| `tests/Unit/ParcelLabelsTest.php` | `ParcelLabelsTest`; „aceleași foi ca prin bază” e `LabelsAndETransportCharacterizationTest.LabelsForTrip` |
| `tests/Characterization/LabelsAndETransportCharacterizationTest.php` | `LabelsAndETransportCharacterizationTest`: `foi-comenzi.json`, `foi-cursa-v1.json`, `corecturi-foi.json` (cu amprenta fiecărui cod QR) și `etransport-v1.json` (XML-ul identic, octet cu octet) |
| `tests/Characterization/OrdersAndRoutingCharacterizationTest.php` | `RoutingCharacterizationTest` (`rutare.json`, cu cache-ul în memorie); căutarea comenzilor și cache-ul din bază vin cu Tms.Web |

Testele noi, fără pereche în PHP, verifică ce în PHP făcea limbajul sau Laravel: `Row`,
`JsonFields`, formatele (`FormatsTest`), clientul HTTP, rutarea cu server (`RoutingTest`)
și comparația cu fișierele golden (`GoldenTest`).

**Rămân pentru Tms.Web**, pentru că țin de aplicație sau de baza de date:
- `zi-confirmata.json` și `cautare-comenzi.json`;
- `tests/Integration` (repository-urile din bază, migrarea aspectului);
- toate testele din `tests/Feature`;
- `AppearanceTest`, `ModulesTest` și `NavigationTest`;
- regula „modulele nu se folosesc între ele” din `ArchitectureTest`;
- CUI-urile datelor sintetice din `ArrivalTest`.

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
| `ETransport\ETransport` | `Declarations` (clasa nu poate purta numele namespace-ului) |
| `DOMDocument` cu `formatOutput` | `LibxmlText.Write`: același text ca libxml (`<x/>`, 2 spații, escaparea atributelor); `XmlWriter` scrie `<x />` |
| `schemaValidate` (libxml) | `XDocument.Validate` pe schema ANAF (resursă în Tms.Core); „atribut obligatoriu lipsă” e scris ca la libxml, restul mesajelor sunt cele din .NET, cu elementul în față |
| array-ul `summary()` | `Consignment` (record) + `ToJson()` |
| corpul unui răspuns HTTP (string în PHP, adică octeți) | `HttpResponse.Content` (octeți: eticheta PDF rămâne întreagă); `Body` e textul, pentru JSON |
| `Gateways`: cheie → `fn (Carrier) => adaptor` | cheie → `(Carrier, CancellationToken) => ValueTask<ICarrierGateway>`: adaptorul își citește cheia API din `ISecrets`, asincron |
| `ShipmentEvent::MANUAL`, `PLAN`, `CARRIER` | `ShipmentEventSource` (enum, cu `Value` ca în bază) |
| coletele cererii ca array-uri `l, w, h, kg` | `Package` |
| `InnoshipConfig` cu adrese text | `Uri`; fără adresă, cele de producție |
| trait-ul `Correctable` (`withValue` după numele proprietății) | `ParcelLabel.Set`: câte un `with` pentru fiecare `LabelField`, verificat de compilator |
| câmpuri `int\|float\|string` pe foaie (greutatea, oprirea) | `LabelValue`: număr din comandă, text scris de mână, la fel în JSON |
| `QrSvg` (chillerlan/php-qrcode) | `QrSvg.Render` cu QRCoder: tot textul într-un segment de octeți (`forceUtf8`), deci aceeași matrice și același SVG, octet cu octet |

**De știut în C# 14:** în proprietățile din blocurile `extension(...)`, parametrul nu se
poate numi `field`. Acolo `field` e cuvântul pentru câmpul din spatele proprietății, iar
compilatorul refuză blocul.

**O diferență voită:** data de pe foaie (`LabelField.Date`) trebuie să fie o zi care există.
PHP accepta „2026-02-30” și o muta în 2 martie; .NET o refuză („Alege o dată.”). Pagina
trimite oricum o dată din calendar.

**Nume schimbate.** O clasă nu poate purta numele namespace-ului ei. Din alt namespace,
`History` ar însemna namespace-ul, nu clasa. Așa că `History\History` devine
`HistoryLog`, `Settings\Settings` devine `CompanySettings`, iar la fel va fi
`ETransport\ETransport`.
`History\Action` devine `HistoryAction`, pentru că `Action` e delegatul din `System`.

**Pentru Tms.Web.** Cache-ul de rutare din bază citește distanțele cu
`ORDER BY from_key, to_key`. În PHP ordinea venea de la PostgreSQL, iar `rutare.json`
o are pe aceasta.

În nucleu nu se citește direct `DateTime.Now`, `DateTimeOffset.UtcNow`,
`TimeProvider.System` sau `Environment.GetEnvironmentVariable`. Ora vine din
`TimeProvider`-ul primit, iar setările de la aplicație. `ArchitectureTest` pică altfel.

## Cum se verifică

- **Fișierele golden** (`tests/Support/golden/*.json`) și datele de test
  (`tests/Support/fixtures/*.json`) sunt aceleași pentru PHP și .NET. Ce dă .NET
  trebuie să fie identic cu ce a fotografiat PHP: aceleași chei, în aceeași ordine,
  aceleași texte și numere. `Golden.AssertMatches` compară valorile, nu textul, deci
  `207.0` din PHP e egal cu `207` din .NET. Iar `[]`, cum scrie PHP un obiect gol, e
  egal cu `{}`. Fișierele nu se regenerează din .NET cât durează migrarea.
- **Testele PHP** se portează unu-la-unu, cu aceleași nume (fără prefixul `test`).
- **Comparațiile se verifică și ele:** după ce un test golden trece, se strică temporar
  codul, ca să se vadă că testul pică. Planurile pică la volumul util al dubei și la
  2-opt. Culegerea pică (6 teste) dacă ia și de pe rafturile blocate. Costul de pornire
  a unei mașini (50 km) nu se poate verifica (vezi mai jos).

## De hotărât după migrare

Aici sunt lucruri găsite la portare care par greșite sau inutile în PHP. Nu se schimbă
acum, pentru că .NET face exact ce face PHP. Se hotărăsc după ce Laravel e șters.

- **Costul de pornire a unei mașini (`FleetRoutes.StartKm`, 50 km) nu schimbă nicio
  decizie.** O comandă mare intră pe o cursă pornită cu un ocol de cel mult depozit → comandă
  → depozit, adică exact cât ar face o mașină nouă. Asta pentru că cel mai scurt drum între
  două opriri nu e mai lung decât ocolul prin depozit. Deci cursa pornită e mereu cel puțin
  la fel de ieftină, oricât ar costa pornirea (≥ 0). Iar dacă ocolul trece de
  `MaxDetourBigKm`, cursa e exclusă oricum. Probabil intenția era alta (de exemplu: „pornește
  o mașină nouă dacă ocolul e mare”).
- **Avertismentele sunt erori.** Analizoarele .NET (`latest-recommended`) țin locul PHPStan.

```sh
dotnet build          # compilează tot, cu analizoarele
dotnet test           # testele .NET (Microsoft.Testing.Platform, xUnit v3)
php artisan test      # testele PHP, până la final
```

## Structura

```
Tms.slnx                  soluția
global.json               SDK-ul .NET (10.0.4xx) și motorul de teste
Directory.Build.props     setările comune: net10.0, nullable, avertismente = erori
Directory.Packages.props  versiunile pachetelor NuGet, într-un singur loc
src/Tms.Core/             nucleul (din core/)
tests/Tms.Core.Tests/     testele nucleului (din tests/Unit și tests/Characterization)
```

Interfața (`src/*.js`, `src/styles`) stă în `src/` lângă proiectele .NET până la pasul 5,
când se mută în `src/Tms.Web`.
