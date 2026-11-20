# Migrarea de la Laravel la .NET

Platforma trece de pe Laravel (PHP) pe ASP.NET Core (.NET 10, C# 14), pe ramura
`dotnet`. Motivul: clienții țintă sunt firme mari, care lucrează pe Dynamics AX și au
departamente IT obișnuite cu tehnologia Microsoft.

**Regula migrării:** .NET face exact ce face PHP. Cât durează migrarea nu apar funcții
noi. La final, Laravel se șterge complet și documentul acesta intră în README.

## Ordinea

1. ~~.NET 10 SDK, soluția, CI~~
2. **Nucleul** (`core/` → `src/Tms.Core`), strat cu strat, cu testele lui ← *aici*
3. Platforma (`src/Tms.Web`): firme cu baza lor (Finbuckle), autentificare (ASP.NET Identity), setări, aspect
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
| 2 | Orders, Routing, History | — |
| 3 | Settings, Inbound | — |
| 4 | Planning, Warehouse | — |
| 5 | Loading, ETransport, Shipping | — |
| 6 | Labels | — |

| Test PHP | În .NET |
|---|---|
| `tests/Unit/ArchitectureTest.php` | `ArchitectureTest`: nucleul fără framework și straturile (modulele vin cu Tms.Web) |
| `tests/Unit/TimeZoneTest.php` | `TimeZoneTest` |
| `tests/Unit/CarriersTest.php` | `CarriersTest`: cheile transportatorilor; restul vine cu Settings și Planning |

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
| `int\|float` pentru bani | `decimal` |
| `Clock`, `SystemClock` | `TimeProvider`; în aplicație `RomanianClock` (fusul Europe/Bucharest) |
| `FixedClock`, `MovableClock` (teste) | `TestClock.At(new DateTime(...))` → `FakeTimeProvider` |
| ora locală din bază | `RomanianClock.At(dateTime)` → `DateTimeOffset` cu decalajul zilei |
| `LogicException` | `ArgumentException` / `InvalidOperationException` |
| `number_format`, `sprintf` | aceleași rezultate, verificate cu valori luate din PHP (`FormatsTest`) |

În nucleu nu se citește direct `DateTime.Now`, `DateTimeOffset.UtcNow`,
`TimeProvider.System` sau `Environment.GetEnvironmentVariable`. Ora vine din
`TimeProvider`-ul primit, iar setările de la aplicație. `ArchitectureTest` pică altfel.

## Cum se verifică

- **Fișierele golden** (`tests/Support/golden/*.json`) și datele de test
  (`tests/Support/fixtures/*.json`) sunt aceleași pentru PHP și .NET. Ce dă .NET
  trebuie să fie identic cu ce a fotografiat PHP.
- **Testele PHP** se portează unu-la-unu, cu aceleași nume (fără prefixul `test`).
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
