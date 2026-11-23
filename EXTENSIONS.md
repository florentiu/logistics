# Extensiile: o bază pentru toți clienții

Plan aprobat pe 22.11.2026.

Logistics e un produs. Toate firmele primesc aceeași bază. La fiecare client se adaugă doar ce
e diferit la el, fără să se modifice baza. Actualizările bazei nu trebuie să strice ce s-a adăugat.

Modelul e cel al produselor cu extensii: OpenCart, iar în .NET nopCommerce. Diferența e voită:
extensiile se agață de punctele lăsate de bază (evenimente, servicii înlocuibile). Nu modifică
fișierele bazei, cum face OCMOD, pentru că o astfel de modificare se strică la prima actualizare.

Când toate fazele sunt gata, regulile ajung în [README](README.md), iar documentul acesta se șterge.

## Cele trei niveluri

1. **Configurare.** Setările, modulele pornite sau oprite, transportatorii și regulile alese
   din listă. Nu cere cod. Aici trebuie să ajungă cele mai multe diferențe dintre clienți.
2. **Extensie.** Codul doar al unui client, în proiectul lui, agățat de punctele bazei.
3. **Modificarea bazei pentru un client.** Interzisă. Nu se fac copii ale proiectului pentru un
   client, nu se scrie `if (client == …)` și nu se face `ALTER TABLE` pe tabelele bazei.

**Întrebarea de la fiecare cerere:** „Ar vrea și alt client asta?”
- Da: intră în bază, ca setare sau ca modul, pentru toți.
- Nu: intră în extensia clientului.

**Nimic dinainte.** O fază începe doar la un semnal concret, adică o cerere reală, nu pentru că
„o să trebuiască”. Un punct de extensie ghicit dinainte e de obicei ales greșit, iar după ce
cineva îl folosește nu-l mai poți schimba ușor.

## Ce există azi (22.11.2026)

- **Nivelul 1:**
  - Setările (`CompanySettings`, `PlanningRules`);
  - modulele pornite sau oprite (`dotnet Logistics.Host.dll modules --enable/--disable`);
  - transportatorii configurabili.
- **Contractul unui modul:**
  [`Module`](src/Logistics.Platform/Modules/Module.cs) descrie legăturile din DI, meniul, căutarea,
  „De rezolvat” și permisiunile. Fiecare modul e un proiect în `src/Modules`, compilat cu gazda și
  trecut de mână în [`InstalledModules`](src/Logistics.Host/Modules/InstalledModules.cs).
- **Doi observatori:**
  - [`IPlanObserver`](src/Modules/Logistics.Planning/Domain/IPlanObserver.cs): Expedieri, la confirmarea
    planului (`ShipmentsOnConfirm`);
  - [`IReceiptObserver`](src/Modules/Logistics.Inbound/Domain/IReceiptObserver.cs): Depozit, la recepție
    (`StockOnReceipt`).
- **Integrările transportatorilor:** prin `ICarrierGateway`.
- **Logica separată de infrastructură și de web** (Kernel și `Domain/` din fiecare modul): folosește
  .NET și `Microsoft.Extensions.*`, dar vorbește cu baza și cu exteriorul doar prin interfețele ei
  ([src/Modules/README.md](src/Modules/README.md)).
- **Modulele sunt proiecte separate** (modular monolith): un modul folosește altul doar prin
  `Domain/`-ul lui, iar dependențele dintre ele sunt în `.csproj` și nu pot face cercuri.
- **Tipurile din logică:** 158 publice, 4 interne.

## Ordinea

| Faza | Ce | Când începe |
|---|---|---|
| 0 | Regulile în README | acum |
| 1 | Evenimentele bazei | odată cu integrarea ERP sau la primul client care vrea să reacționeze la un pas |
| 2 | Decizii înlocuibile | la cerere, câte una |
| 3 | Baza ca pachet, clientul în proiectul lui | la primul client cu cod care nu are ce căuta în bază |
| 4 | Contractul public | odată cu faza 3, înainte ca prima extensie să ajungă la un client |
| 5 | Datele clientului | la primul client cu date proprii |

## Faza 0: regulile în README

- README-ul primește o secțiune „Extensii” cu cele trei niveluri, întrebarea de decizie și ce
  există azi.
- Fiecare cerere de client trece prin regula asta înainte să se scrie cod.

## Faza 1: evenimentele bazei

`IPlanObserver` și `IReceiptObserver` sunt înlocuite complet, nu păstrate alături, de un singur
mecanism:

- evenimente tipizate (`record`), pe pașii importanți: `PlanConfirmed`, `ArrivalReceived`,
  `PickCompleted`, `VehicleLoaded`, `ShipmentCreated`;
- pentru fiecare, un `IEventHandler<T>` înregistrat în DI. Serviciul care face pasul nu știe cine
  ascultă.

Evenimentele sunt de două feluri:

- **În unitatea de lucru**, ca observatorii de azi. Ce scrie handlerul se salvează odată cu
  pasul sau deloc, iar dacă handlerul eșuează, pasul nu se salvează.
- **După salvare, prin outbox.** E pentru sistemele din afară (ERP, sistemul unui client),
  pentru că un apel extern nu stă într-o tranzacție. Evenimentul se scrie în outbox în unitatea
  pasului și se trimite după aceea. Outbox-ul era oricum planificat pentru integrarea ERP.

**Verificare:**
- `ShipmentsOnConfirm` și `StockOnReceipt` trec pe mecanismul nou;
- testele pentru expedierile de la confirmare și pentru stocul de la recepție trec;
- `UnitOfWorkTest` și `AllOrNothingTest` acoperă și handlerele.

## Faza 2: decizii înlocuibile

- Punctele unde clienții diferă de obicei devin interfețe cu o implementare implicită:
  - ordinea de culegere (FIFO);
  - locația sugerată la depozitare;
  - aspectul foii pentru colete;
  - costurile planificării.
- Se fac doar la cerere, câte una. O extensie își înregistrează propria implementare în DI, fie
  în locul celei implicite, fie peste ea.
- Când un al doilea client cere o variantă, aceasta intră în bază, iar o setare alege
  implementarea. De exemplu: „strategia de culegere: FIFO / FEFO”. Varianta coboară astfel la
  nivelul 1.

## Faza 3: baza ca pachet, clientul în proiectul lui

**Scopul:** dezvoltatorul clientului nu are sursa bazei în proiectul lui. Ca să actualizeze, schimbă doar numărul versiunii.

**Proiectele:**
- Gazda, `Logistics.Host`, devine bibliotecă (Razor Class Library), cu `AddLogistics()` și
  `UseLogistics()`. Modulele (`src/Modules`) sunt deja biblioteci separate.
- `Program.cs` se mută într-un proiect subțire. Acesta e produsul standard, fără extensii.
- Un client primește:
  - `ClientA.Host`: un `Program.cs` de câteva rânduri;
  - `ClientA.Extensions`: modulele lui.
- Modulele clientului se adaugă lângă cele din `InstalledModules`:
  `AddLogistics(o => o.AddModule<ClientAModule>())`.

**Livrarea:**
- Pachetele `Logistics.*` vin dintr-un feed NuGet privat. GitHub Packages e la îndemână, pentru
  că repo-ul e deja acolo.
- Extensiile se leagă **la compilare**, nu ca DLL-uri puse într-un folder (cum face nopCommerce).
  Dacă o actualizare strică o extensie, eroarea apare la compilare, nu la client în producție. Un
  folder de pluginuri are sens doar pentru un marketplace din care instalează oameni care nu
  programează.
- Imaginea Docker a clientului se construiește din proiectul lui.

**Migrațiile:**
- Fiecare extensie are scripturile ei SQL și jurnalul ei DbUp, adică un alt tabel decât cel al
  bazei. Scripturile extensiei rulează după cele ale bazei.
- [`Migrator`](src/Logistics.Host/Infrastructure/Migrator.cs) rămâne strict pentru bază: refuză
  în continuare scripturile pe care nu le cunoaște.

**De rezolvat în fază:**
- Fișierele construite cu Vite se servesc altfel dintr-o bibliotecă (`_content/...`).
- Paginile extensiilor au nevoie fie de un build Vite propriu, fie de JS fără build.

**Verificare:** o extensie de test, în `tests/`, construită în CI. Folosește un eveniment, o
decizie înlocuită, o pagină și un script SQL.

## Faza 4: contractul public

Se face odată cu faza 3, înainte ca prima extensie să ajungă la un client.

- **Modulele devin `internal` din oficiu.** `InternalsVisibleTo` rămâne pentru teste. Rămâne
  `public` doar ce folosesc celelalte module (din `Domain/`) și ce e punct de extensie.
- **`Microsoft.CodeAnalysis.PublicApiAnalyzers`:** API-ul public e listat în
  `PublicAPI.Shipped.txt`, deci orice schimbare a lui apare în diff.
- **Package validation din SDK** (`EnablePackageValidation`, comparat cu versiunea anterioară):
  build-ul pică dacă o versiune minoră strică ceva public.
- **SemVer:**
  - o schimbare care strică un punct de extensie înseamnă versiune majoră;
  - ce urmează să dispară primește `[Obsolete]` cu o versiune înainte;
  - `CHANGELOG.md` are pașii de migrare pentru extensii.
- **Costul:** refactorizarea rămâne liberă în tot ce e intern. Ce e public se schimbă doar cu
  versiune majoră.

## Faza 5: datele clientului

- O extensie își face tabelele ei, legate de cele ale bazei prin id. Nu modifică tabelele bazei,
  pentru că asta ar fi nivelul 3.
- Câmpurile cerute de mai mulți clienți (atribute de lot, câmpuri pe comandă) devin câmpuri
  configurabile din Setări, adică nivelul 1.

## De hotărât

1. **Cine scrie extensiile?** Doar echipa noastră, sau și partenerii ori dezvoltatorii
   clientului? Dacă le scriem doar noi, contractul din faza 4 poate fi mai lejer.
2. **Primește clientul sursa bazei** (licență cu cod sursă) sau doar pachetele compilate?
3. **Paginile extensiilor:** build Vite propriu sau JS fără build?
