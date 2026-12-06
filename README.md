# Logistics

Platformă pentru depozitul și transportul unei firme: sosirile de marfă, stocul pe locații,
culegerea, comenzile zilei, planificarea pe trasee (flota proprie, platformă de curierat,
curier), cursele pe hartă, încărcarea dubelor în 3D, foile pentru colete și expedierile prin
transportatori.

- **O instalare e a unei singure firme**, cu o singură bază de date (PostgreSQL; codul bazei e EF
  Core standard, fără SQL, deci nu depinde de server).
- **Backend-ul: trei proiecte, pe straturi** (ASP.NET Core, .NET 10; vezi [Arhitectura](#arhitectura)):
  - `src/Logistics.Domain`: logica de business, pe funcții (Comenzi, Planificare, Depozit ...);
  - `src/Logistics.Infrastructure`: baza de date (EF Core: tabelele, interogările LINQ și
    migrările; serverul e ales doar în `Data/DatabaseServer.cs`), integrările (Innoship, serverul
    de rutare OSRM) și cheile;
  - `src/Logistics.Web`: API-ul JSON (doar API: fără pagini) și intrarea prin contul firmei
    (OpenID Connect).
- **Frontend-ul: aplicația React** (`web/`), separată, pe adresa ei; vorbește cu backend-ul doar
  prin API (vezi [Interfața](#interfața)).

## Pornire locală

Înregistrează aplicația de dezvoltare în [Microsoft Entra ID](#entra-id-microsoft-365) și
salvează setările cu .NET User Secrets. ASP.NET Core le încarcă automat în `Development`.
Folosește ID-urile înregistrării de dezvoltare și câmpul **Value** al secretului ei.

```zsh
dotnet user-secrets set --project src/Logistics.Web 'Logistics:Sso:Authority' 'https://login.microsoftonline.com/TENANT_ID/v2.0'
dotnet user-secrets set --project src/Logistics.Web 'Logistics:Sso:ClientId' 'APPLICATION_CLIENT_ID'
read -rs 'logistics_entra_secret?Valoarea secretului Entra: '
dotnet user-secrets set --project src/Logistics.Web 'Logistics:Sso:ClientSecret' "$logistics_entra_secret"
unset logistics_entra_secret
```

```sh
npm start
```

Comanda așteaptă ca PostgreSQL să accepte conexiuni pe `127.0.0.1:5434`, creează baza `logistics`
dacă lipsește și aplică migrările. API-ul pornește în `Development` la `http://localhost:5000`, cu
șirul de conexiune și adresa aplicației (`Logistics:Frontend`) din `appsettings.Development.json`.
Aplicația React (`web/`) pornește pe **`http://localhost:5174`**, cu reîncărcare la fiecare schimbare
din `web/src`; acolo se deschide. Ctrl+C le oprește pe amândouă.

- Se intră prin contul firmei din Microsoft Entra ID. Înregistrează în Entra ID adresele locale ale
  API-ului, `http://localhost:5000/signin-oidc` și `/signout-callback-oidc`, pentru instanța de
  dezvoltare. Profilul din Logistics se creează la prima intrare, cu rolul atribuit în Entra ID.
- Instalarea pornește fără comenzi și fără flotă: ele vin din ERP. Nu există date demo.
- Distanțele reale vin de la serverul de rutare: `npm run routing:setup`, apoi
  `docker compose up -d osrm`. Fără el, distanțele sunt estimate.
- Numele, CUI-ul și adresa firmei se completează în Setări: apar pe foile coletelor.
- Pentru codul C#, după pregătirea bazei: `ASPNETCORE_ENVIRONMENT=Development dotnet watch --project
  src/Logistics.Web`, iar aplicația separat, cu `npm --prefix web run dev`.
- În Development, cheile Data Protection pot sta necriptate în bază (fără certificat); oriunde
  altundeva aplicația nu pornește fără certificat (vezi Instalare). Comanda `migrate` merge
  fără certificat și fără configurarea furnizorului de identitate.

## Configurare

| Setare (variabilă) | Ce e |
|---|---|
| `ConnectionStrings__Logistics` | baza PostgreSQL (obligatoriu) |
| `Logistics__DataProtection__CertificatePath`, `Logistics__DataProtection__CertificatePassword` | certificatul instalării (`.pfx` cu cheie RSA; obligatoriu în afara Development). Criptează cheile Data Protection din bază, cu care se protejează cookie-urile și cheile API; cu alt certificat toată lumea iese din cont, iar cheile API se pun din nou în Setări |
| `Logistics__Sso__Authority`, `Logistics__Sso__ClientId`, `Logistics__Sso__ClientSecret` | adresa HTTPS a tenantului Microsoft Entra ID, ID-ul aplicației înregistrate și secretul ei. Toate trei sunt obligatorii pentru aplicația web. Vezi „Intrarea prin contul firmei” |
| `Logistics__Sso__RoleClaim` | claim-ul cu rolurile din ID token (implicit `roles`) |
| `Logistics__Frontend` | adresa aplicației React, fără cale (de exemplu `https://app.firma.ro`; obligatoriu pentru API). Pe același site cu API-ul (de exemplu `https://api.firma.ro`): doar ea citește API-ul cu cookie-ul sesiunii (CORS), doar de pe ea vin schimbările (`Origin`), iar intrarea și ieșirea se întorc la ea |
| `ASPNETCORE_ENVIRONMENT` | `Development` local: excepțiile întregi în răspuns; altfel (implicit `Production`) un 500 fără detalii |
| `Logistics__Routing__OsrmUrl` | serverul de rutare (implicit `http://localhost:5050`) |
| `Logistics__Url` | adresa API-ului, pentru adrese făcute fără o cerere (din consolă) |
| `Logistics__Shipping__TrackEveryMinutes` | la câte minute se întreabă transportatorii de stări (implicit 15; 0 oprește, de pildă pe a doua instanță) |
| `Logistics__Containers__TrackEveryMinutes` | la câte minute se întreabă sursele de containere (implicit 60; 0 oprește) |
| `Logistics__Containers__TraqoUrl` | adresa API-ului Traqo (implicit `https://traqocontainer.com/api/v1/`) |
| `Logistics__Innoship__ApiUrl`, `Logistics__Innoship__QueryUrl` | adresele Innoship (implicit cele de producție) |
| `Logistics__Version` | versiunea din bara de status |

Adresa implicită a bazei locale și a aplicației sunt în `src/Logistics.Web/appsettings.Development.json`.

Aplicația React citește adresa API-ului din `/config.json`. Buildul copiază
`web/public/config.json` în `web/dist`. În dezvoltare, Vite răspunde cu propria adresă
și trimite cererile API și formularele de autentificare către `LOGISTICS_API_URL` sau,
implicit, către `http://localhost:5000`.

## Interfața

Interfața e aplicația React din `web/` (Vite, TanStack Router și React Query, clientul API-ului făcut
de orval din `src/Logistics.Web/openapi.json`): login, Sosiri, Rampe, Recepția, Neconformități, Stoc, Produse,
Depozitare, Culegere, Inventar, Încărcare (lista și încărcarea 3D a unei mașini), Locații (harta, cu etichetele de
tipărit, și 3D-ul), Mișcări, Configurație, Comenzi, Expedieri, Istoric, Setări, Containere, Planificare, Curse, Foi
colete (cu foile de tipărit), Simulări încărcare (cu scena 3D) și panoul principal.

## Ora

Aplicația merge pe ora României (`Europe/Bucharest`, `RomanianClock`): comenzile din ERP, ora
limită, termenul planificării, programările la rampe și orele din istoric sunt ora locală. În
bază, orele sunt momente: data și ora în UTC (pe PostgreSQL, `timestamptz`), citite înapoi în ora
României (convertorul din `LogisticsDbContext`); zilele (ziua unui plan, a unei încărcări) sunt
`DateOnly` (`date`). Ce vine din afară fără
fus, de pildă comenzile din ERP, e ora României; ce vine cu fus (stările de la transportatori,
în UTC) se trece în ora aceasta la primire. Spre browser, orele pleacă cu decalajul zilei
(+02:00 iarna, +03:00 vara). Testul: `TimeZoneTest`.

## Istoric

Pagina **Istoric** (`/history`, în aplicația React: `web/src/history/`, cu datele din
`GET /api/history`) arată, pe zile, cine a făcut ce și la ce oră:

- **mutare:** comanda, de unde → unde („Propunerea automată → Mașina B 02 LOG”);
- **mutări anulate:** câte mutări erau;
- **plan confirmat:** câte comenzi și câte curse;
- **foaie corectată / corecturi șterse:** coletul și fiecare câmp schimbat, înainte → după,
  cu „(toată comanda)” pentru câmpurile care se aplică tuturor coletelor;
- pașii sosirilor, ai depozitului, ai încărcării și ai expedierilor.

Se poate căuta după referință (`?q=`) și filtra după tipul acțiunii (`?action=`). Jurnalul
afișează 50 de acțiuni pe pagină, începând cu cele mai recente. Fiecare rând păstrează numele
utilizatorului și valorile de atunci, deci istoricul rămâne la fel și după ce un cont sau o mașină
se schimbă. Ce se face din consolă apare pe numele „Sistem”.

## Comenzi

Pagina **Comenzi** (`/orders`, în aplicația React: `web/src/orders/`, cu datele din
`GET /api/orders/day`) arată comenzile unei zile, cele mai noi întâi, câte 20, 50 sau 100 pe pagină.
Se caută după număr, client sau localitate (`?q=`) și se filtrează după zonă (`?zone=`) și
transport (`?method=`). Transportul fiecărei comenzi vine din planul de azi sau din planurile
confirmate: flota, transportatorul, „Mâine” (cu motivul) sau „—”, când nu se știe.
Sumarul are totalurile tuturor comenzilor filtrate: comenzi, colete și m³.

Pentru integrări, `GET /api/orders?from=…&to=…` dă toate comenzile primite într-un interval, fără
paginare (forma lor e în `Orders/OrderJson.cs`).

## Funcțiile

| Funcția | Ce face |
|---|---|
| Sosiri | avizele furnizorilor, poarta, rampele pe ore, recepția, neconformitățile (căutate după aviz, furnizor, număr auto) |
| Containere | containerele maritime pe drum: linia, porturile, nava, ETA și harta, prin platforme de urmărire (Traqo …) |
| Simulări încărcare | cât încape într-un container maritim sau într-o semiremorcă, înainte de comandă: marfa (paleți, cutii, produse din fișe) așezată automat și mutată de mână în 3D, cu greutatea și centrul de greutate |
| Depozit | stocul pe locații, depozitarea mărfii recepționate, culegerea pentru comenzi, rafturile (cu blocare), registrul mișcărilor (căutat după cod de produs sau locație) |
| Comenzi | comenzile zilei (căutate după număr, client, localitate) |
| Planificare | Planificare, Curse (mașinile, căutate după număr auto, șofer), panoul principal, rutarea, bara de status |
| Foi colete | foile, corecturile, printarea |
| Expedieri | AWB-urile și stările lor, din planul confirmat (căutate după AWB) |
| Încărcare | fiecare mașină și fiecare transportator din planul confirmat, cu comenzile în ordinea încărcării și ce e cules; fiecare mașină și în 3D; se încarcă dintr-un clic |
| Istoric | cine a făcut ce și când |
| Setări | programul, depozitul, pragurile, transportatorii, firma |

Fiecare funcție are câte un folder cu același nume în fiecare proiect (de exemplu `Orders/` în
`Logistics.Domain`, `Logistics.Infrastructure` și `Logistics.Web`), iar paginile ei sunt în
aplicația React (`web/src/<nume>/`, cu ruta în `web/src/routes/_app/`).

- **O funcție nouă:** logica în `Logistics.Domain/<Nume>/` (serviciile, în `AddDomain`), baza în
  `Logistics.Infrastructure/<Nume>/` (repository-urile, în `AddInfrastructure`), controllerele în
  `Logistics.Web/<Nume>/`, căutarea și ce e de rezolvat în `AddWeb`; paginile în aplicația React,
  cu ruta în `web/src/routes/_app/` și locul în meniu în `web/src/shell/menu.ts`. Tabelele: câte o clasă `...Row` în folderul funcției din
  infrastructură, într-un fișier al ei, cu maparea în ea (`Table`) și cu trecerea din obiectul din
  domeniu și înapoi (`From`, `To...`); clasele din domeniu nu se mapează direct. Apoi un `DbSet` în
  `LogisticsDbContext` și o
  migrare: `dotnet tool restore`, apoi `dotnet ef migrations add <Nume> --project
  src/Logistics.Infrastructure --output-dir Data/Migrations`.
- **Un caz de utilizare care scrie se salvează tot sau deloc,** chiar și peste funcții: la
  recepția unei sosiri, sosirea, istoricul și marfa intrată în stoc sunt o singură tranzacție.
  Serviciile din logică pun granița (`IUnitOfWork`), iar repository-urile intră singure în ea
  (vezi [Arhitectura](#arhitectura)).

## Utilizatori

- Se intră prin contul firmei. IT-ul administrează accesul și rolurile la furnizorul de
  identitate, iar Logistics creează automat profilul la prima autentificare.
- **dispecer:** sosiri, depozit (cu încărcarea), planificare, curse, foi pentru colete,
  expedieri, istoric. Setările și configurația depozitului le vede, dar nu le poate schimba.
- **admin:** tot ce face dispecerul, plus Setările și configurația depozitului (permisiunea
  `setari.schimba`, `Permissions.ChangeSettings`).
- API-ul cere autentificare și răspunde cu 401/403, fără redirecționare: la 401, aplicația React
  duce la login, cu pagina de acum, iar după intrare API-ul trimite înapoi acolo.
- Erorile API-ului sunt ProblemDetails (`application/problem+json`, RFC 9457): mesajul pentru om
  în `detail`, erorile pe câmpuri în `errors`. `web/src/api/http.ts` le face `ApiError`.
- **Cererile care schimbă ceva** (POST, PUT, DELETE) cu sesiunea cuiva trebuie să vină de pe
  adresa aplicației: antetul `Origin`, pus de browser, egal cu `Logistics__Frontend`
  (`FrontendOrigin`); altfel 403, fără să se facă nimic. Cookie-ul sesiunii e și `SameSite=Strict`:
  de pe alt site nici nu pleacă. Fără token antiforgery: browserul nu lasă o pagină să schimbe
  `Origin`.

## Intrarea prin contul firmei

În Logistics se intră prin Microsoft Entra ID, prin OpenID Connect. Configurarea indică un singur
tenant al firmei prin `Logistics__Sso__Authority`, `Logistics__Sso__ClientId` și
`Logistics__Sso__ClientSecret`. Intrarea e a API-ului; pagina de login e a aplicației React
(`/login`, cu `GET /api/login`: firma, eroarea intrării de dinainte și dacă omul e deja în cont) și
are un singur buton, „Intră cu contul firmei”, spre `/login/sso` al API-ului. După furnizor, API-ul
trimite înapoi în aplicație, la pagina cerută înainte (`ReturnUrl`, doar o cale din aplicație), sau
la login, cu eroarea.

- **Cine intră și cu ce rol** hotărăște furnizorul: rolul vine în ID token, în claim-ul
  `Logistics__Sso__RoleClaim` (implicit `roles`), cu valoarea `admin` sau `dispecer`. Cu ambele,
  contează `admin`. Fără niciunul, omul nu intră și contul nu se face („Contul tău de la firmă
  nu are acces la Logistics”).
- **Contul din Logistics** se face singur la prima intrare. La fiecare intrare se aduc la zi
  numele (`name`), emailul (`email` sau, dacă lipsește, `preferred_username`, adică UPN-ul celor
  fără căsuță de mail) și rolul. Logistics regăsește contul exclusiv după emitent (`iss`) și
  subiect (`sub`), păstrați în `user_logins` (`SsoSignIn`).
- **Emailul de profil este unic.** Dacă adresa aparține deja unui alt cont Logistics,
  autentificarea se oprește cu eroarea „taken”. Istoricul rămâne asociat contului inițial.
- **Providerul de date pentru conturi** se configurează în `Program.cs` la înregistrarea
  `AccountsDbContext`. Schema trebuie să aplice unicitatea emailului normalizat și să compare
  exact emitentul și subiectul, inclusiv literele mari și mici.
- **Sesiunea** se închide odată cu browserul, după 2 ore fără cereri și oricum după 12 ore de la
  intrare (`SessionCookie.MaxAge`). Atunci omul trece din nou pe la furnizor, deci cine a fost
  scos de acolo, sau și-a pierdut rolul, iese cel târziu după o tură. Un cookie de sesiune pus
  altfel decât la intrarea prin furnizor nu e primit.
- **Ieșirea** (un formular al aplicației spre `/logout` al API-ului) închide și sesiunea de la
  furnizor, apoi duce la login-ul aplicației. Pe un calculator folosit de
  mai mulți oameni, următorul nu intră pe contul celui dinainte (cât timp furnizorul nu ține
  minte contul, de pildă „Stay signed in” din Entra ID).
- **Când furnizorul nu merge,** nu intră nimeni: aplicația nu are parole proprii. Accesul de
  urgență se ține la furnizor (în Entra ID, conturile „emergency access”, excluse din regulile
  care pot bloca intrarea), cu rolul `admin` în Logistics.

### Entra ID (Microsoft 365)

1. **App registrations → New registration:** „Accounts in this organizational directory only”
   (un singur tenant). Redirect URI (Web): `https://api-logistics.florentiu.me/signin-oidc`.
2. **Authentication → Web → Redirect URIs:** se adaugă și
   `https://api-logistics.florentiu.me/signout-callback-oidc` (întoarcerea după ieșire).
3. **Certificates & secrets → New client secret:** valoarea e `Logistics__Sso__ClientSecret`. Expiră
   (cel mult 24 de luni): pune un memento să-l schimbi la timp.
4. **App roles:** două roluri pentru „Users/Groups”, cu valorile `admin` și `dispecer`.
5. **Enterprise applications → aplicația → Properties:** „Assignment required?” = Yes. La
   **Users and groups**, asignezi grupurile firmei, fiecare cu rolul lui. Cine nu e asignat nu
   primește token pentru Logistics.
6. **Token configuration** (opțional): claim-ul `email` în ID token. Fără el, emailul din Logistics e
   UPN-ul.
7. `Logistics__Sso__Authority=https://login.microsoftonline.com/<Directory (tenant) ID>/v2.0`,
   `Logistics__Sso__ClientId=<Application (client) ID>`.

În spatele unui proxy (HTTPS la proxy, HTTP la aplicație), aplicația trebuie să știe adresa
publică, altfel trimite furnizorului adrese `http://`. Imaginea Docker are deja
`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`; fără Docker, pune aceeași variabilă.

## Design

React compilează fișierele SCSS copiate din `main` în `web/src/styles/`. `theme.scss` se
încarcă pe toate paginile, alături de `main.scss` în aplicație sau `login.scss` la autentificare.
Componentele folosesc clasele
și pictogramele Tabler din șabloanele originale.

Componentele refolosibile (butoane, câmpuri, ferestre …) trec pe shadcn: Tailwind v4 și Radix, în
`web/src/components/ui/` (configurate în `web/components.json`), și înlocuiesc pe rând echivalentul lor
din Bootstrap în toată aplicația. Tema lor e cea a aplicației: `web/src/styles/tailwind.css` leagă numele
shadcn (`--primary`, `--border`, `--radius` …) de variabilele `--app-*`, cu o singură rază. Cât timp
Bootstrap e încă în aplicație, Tailwind nu are reset propriu (preflight), clasele au prefixul `tw`
(`tw:flex`), iar `tailwind.css` se încarcă înaintea foii paginii (`web/src/routes/__root.tsx`): stilurile
paginilor (`main.scss`, `login.scss`) ajustează componentele, cum ajustau și componentele Bootstrap.

- **Butonul** e `Button` (`web/src/components/ui/button.tsx`), cu `variant` (`default`, `outline`,
  `destructive`, `success`, `secondary`, `ghost`, `link`) și `size` (`default`, `sm`); cu `asChild`, un
  `<Link>` arată ca un buton. Clasele lui sunt în `button-variants.ts`, folosite și de butoanele făcute direct
  în DOM (popup-ul hărții). Ales (`aria-pressed`), cu meniul deschis (`aria-expanded`) sau linkul paginii de
  acum (`aria-current`) are culoarea de accent (`pressed:` în `tailwind.css`). Butoanele lipite într-un
  comutator stau în `ButtonGroup` (`button-group.tsx`). Stilurile paginilor prind butonul prin
  `[data-slot="button"]` (și `data-variant`, `data-size`).
- **Câmpurile** sunt `Input`, `Textarea` și `NativeSelect` (lista browserului), cu `size` (`default`, `sm`);
  clasele lor sunt în `input-variants.ts`, folosite și de butoanele care arată ca un câmp (dată, oră). O eroare
  o arată `aria-invalid` (pus de `controlProps`): marginea și semnul de eroare, în roșul temei. Stilurile
  paginilor le prind prin `[data-slot="input"]`, `[data-slot="textarea"]` și `[data-slot="select"]`.

Tema aplicației folosește gri grafit pentru bara de navigare, albastru închis pentru acțiuni și
selecții și gri neutru pentru suprafețe. Panoul principal grupează indicatorii zilei, iar
listele au filtrele și acțiunile deasupra tabelului. Interfața folosește IBM Plex Sans,
încărcat local, iar codurile folosesc IBM Plex Mono.

- Culorile, colțurile și fonturile se editează în `web/src/styles/_tokens.scss`.
  Din aceleași valori se compilează Bootstrap și stylesheet-ul `theme.scss`, încărcat de
  aplicație și de pagina de print. Bootstrap și harta folosesc variabilele `--app-*` prin
  `web/src/styles/_skin.scss`, iar JavaScript și scena 3D le citesc cu `token()`.
- Fereastra unui pas e `ActionDialog` (`web/src/ui/action-dialog.tsx`): titlul, câmpurile (React Hook Form, cu
  schema zod a ferestrei), butonul care lucrează cât pleacă pasul și eroarea serverului. Ferestrele
  (`ModalFrame`, `web/src/ui/modal.tsx`) stau direct în `body`, oriunde le deschide pagina, iar
  stilurile unei ferestre se leagă de clasa ei (`className`: `pick-dialog`, `location-dialog` …).
- Stoc, Produse, Containere, Depozitare,
  Simulări încărcare folosesc panoul din `web/src/styles/_list.scss`. Filtrele sunt
  deasupra tabelului, iar sumarul și paginarea (`web/src/ui/pager.tsx`) stau în subsolul listei
  (`list-footer`).
- **Paginarea** (`Shell/Pager.cs`): listele au câte 50 de rânduri pe pagină
  (`Pager.DefaultPerPage`). Pagina e în adresă (`?page=`), iar
  legăturile spre celelalte pagini păstrează filtrele; un filtru nou începe de la prima pagină.
  Pe o listă cu mai multe pagini, sumarul începe cu rândurile paginii („51–100 · …”). Comenzile,
  expedierile și istoricul se citesc din bază câte o pagină; celelalte liste se citesc întregi
  (pentru totaluri și căutarea fără diacritice), iar controllerul păstrează rândurile paginii.
  Culegerea și Încărcarea nu au pagini, pentru că arată ce e de lucru acum; Inventarul arată
  numărătorile în lucru și ultimele 10 închise.
- În Recepție, Depozitare și Culegere, câmpurile de cantitate stau lângă produs. Bara de
  confirmare rămâne vizibilă la derulare și când tastatura virtuală micșorează zona de lucru.
- Culoarea vine din date (metode de transport, curse), din paletele de grafice ale aceluiași
  design system.
- Densitatea e de aplicație de lucru: text de 13 px, câmpuri și butoane de ~30 px, rânduri de
  tabel de 32 px și etichete mici (`@include label` din `web/src/styles/_config.scss`). Pagina
  folosește toată lățimea ferestrei. Navigarea pe secțiuni și taburile stau deasupra titlului
  paginii (vezi „Navigare”).
- Bara de sus și pagina de login afișează numele firmei din Setări.
- **Câmpul de dată** e `DateField` (`web/src/ui/date-field.tsx`). Arată ziua pe românește („Azi,
  18.11.2026”, „Mi, 19.11.2026”) și deschide calendarul (cally: tastatura și cititoarele de ecran merg,
  lunile și zilele vin în română din `Intl`, culorile din tokenuri). Săgețile de lângă el trec la ziua
  de dinainte sau de după. Ziua aleasă (`yyyy-MM-dd`, în câmpul cu numele dat) trimite formularul.
- **Câmpul de oră** (Setări: ora limită, sfârșitul planificării) e `TimeField`
  (`web/src/ui/time-field.tsx`): un buton cu ora și lista orelor din 15 în 15 minute (`step`), din
  tastatură (săgeți, PageUp / PageDown câte o oră, cifrele tastate sar la oră), cu valoarea `HH:mm`.
- Fereastra câmpurilor de dată și de oră stă lângă câmp, în ecranul vizibil
  (`web/src/ui/anchored-popover.ts`).
- Pictogramele Tabler Outline sunt în `web/public/icons/tabler.svg`; paginile le folosesc prin
  `<Icon name="…" />` (`web/src/ui/icon.tsx`).

## Expedieri

La confirmarea planului, fiecare comandă trimisă printr-un transportator devine o expediere
„De expediat”. Pagina **Expedieri** (`/shipments`, în aplicația React: `web/src/shipping/`, cu lista din
`GET /api/shipments`) are în stânga meniul de stări, cu numărul de expedieri pentru fiecare: De expediat,
AWB generat, Predate, În tranzit, În livrare, Probleme, Livrate, Returnate, Anulate. Lista se caută după
comandă, client sau AWB și se filtrează după transportator. Pentru fiecare expediere, serverul spune ce
se poate face acum (AWB-ul, eticheta, lămurirea unei cereri, stările în care poate trece), iar pașii trec
prin `/api/shipments/{id}/…`.

- **AWB:** la transportatorii fără integrare se scrie de mână (butonul „AWB”); la cei cu
  integrare îl generează transportatorul („Generează AWB”), cu eticheta PDF
  (`/api/shipments/{id}/label`) și linkul de urmărire.
- **Stările** trec doar pe drumurile permise (`Logistics.Domain.Shipping.ShipmentStatus.Next`): fără AWB nu
  pleacă nimic, iar după predare AWB-ul nu se mai anulează. O trecere nepermisă e refuzată cu
  un mesaj clar.
- **Reconfirmarea** planului nu dublează expedierile: una fără AWB urmează planul (alt
  transportator sau anulată, dacă a trecut pe flotă).
- Fiecare pas rămâne în **pașii expedierii** (din plan, de mână, de la transportator) și în
  **Istoric** (cine și când).

## Integrarea Innoship

Un transportator din **Setări → Transportatori** poate avea integrarea **Innoship (API)**.
Pentru el completezi cheia API, locația (depozitul înregistrat în contul Innoship) și, opțional,
curierul și serviciul; fără curier, Innoship alege singur.

- **Cheia API** se păstrează criptată (cu cheia aplicației), separat de setări, și nu se mai
  trimite niciodată în pagină: acolo apare doar că e „salvată”.
- **AWB, etichetă, anulare:** „Generează AWB” trimite comanda la Innoship (`POST /api/Order`),
  eticheta e PDF A6, iar „Anulează AWB-ul” o anulează și la ei. Curierul cere telefonul
  destinatarului: vine din ERP odată cu comanda (`orders.phone`).
- **Nici dublu, nici pierdut:** generarea și anularea se notează întâi pe expediere, ca cerere
  către transportator. Un al doilea clic o găsește și e refuzat, deci nu mai apare al doilea
  AWB. Innoship se întreabă în afara tranzacției, iar apelul merge până la capăt și dacă
  pagina se închide. Un refuz clar (4xx) șterge cererea, cu motivul în pașii expedierii. Fără
  un răspuns clar (nu răspunde, a expirat timpul, eroare 5xx) nu se știe dacă AWB-ul s-a
  generat sau s-a anulat: cererea rămâne, iar expedierea arată „fără răspuns, de lămurit”
  (și apare la „De rezolvat”). Dispecerul verifică în contul Innoship și apasă „Lămurește”:
  s-a făcut (la generare, cu AWB-ul găsit) sau nu. La fel dacă baza cade după ce Innoship a
  dat AWB-ul: mesajul spune AWB-ul, iar după 2 minute (timpul în care mai poate veni un
  răspuns) se lămurește cu el.
- **Stările** vin pe două căi: prin webhook (adresa, cu tokenul ei, e în Setări, doar pentru
  administrator; o pui în contul Innoship) și prin urmărirea periodică, din aplicație, la 15
  minute (`Logistics__Shipping__TrackEveryMinutes`; o dată, de mână: `dotnet Logistics.Web.dll
  shipments track`). Codurile Innoship (1 … 110) se traduc în stările noastre într-un singur loc
  (`Logistics.Infrastructure.Innoship.InnoshipStatus`); o stare veche, venită târziu, se ignoră.
- Testele folosesc un Innoship simulat (`FakeHttp`).
- **Altă integrare** (un curier cu API propriu): o clasă în `Logistics.Infrastructure` care
  implementează `Logistics.Domain.Shipping.Gateway.ICarrierGateway` și o intrare în `Gateways`,
  în `AddInfrastructure`.

## Transportatori

Pe unde pleacă ce nu duce flota se alege în **Setări → Transportatori**: oricâți, fiecare cu
nume, preț pe colet (pentru costul estimat), integrare (manual, AWB scris de mână, sau
Innoship) și culoare. Tot acolo, pentru fiecare zonă, prin ce transportator pleacă comenzile
mici.

- Fiecare transportator are coloana lui în Planificare, în filtrul din Comenzi, pe hartă, pe
  foi și pe Panou.
- Cheia lui (de exemplu `curier-rapid`, din nume) e cea din plan și din datele salvate, deci se
  păstrează când îi schimbi numele. Implicit, firma are `platforma` (Platformă curierat) și
  `curier` (Curier).
- Un transportator șters nu strică nimic: comenzile mutate la el ajung în Neplanificate, cu
  motivul spus, iar planurile vechi îl arată după cheie.

## Ziua în Curse și Planificare

Sus, în Curse și Planificare, câmpul de zi alege ce plan se vede:

- **azi:** planul în lucru, cu mutări și confirmare, ca până acum;
- **altă zi** (`?date=`, de pildă „Ieri” dimineața): planul confirmat al zilei, doar de citit,
  fără mutări și fără confirmare. Acesta e planul pe care pleacă mașinile. O zi neconfirmată
  spune doar că nu are plan confirmat.

Planul altei zile vine din `GET /api/plan?date=` (`PlanService.ConfirmedAsync`). Se reface din
ce s-a păstrat la confirmare: coloana, mașina, ordinea opririlor și motivul fiecărei comenzi. Km,
durata, volumul și costurile se calculează din nou, cu distanțele și prețurile de acum. În aplicație
(`web/src/planning/plan-query.ts`) e altă interogare decât planul de azi, deci panoul și bara de
status rămân pe azi. „Foi colete” apare doar pentru azi, pentru că foile se fac din planul de azi.

În Planificare, planul de azi se citește din nou la 30 de secunde, ca pe panou; după o mutare,
planul primit de la server se vede pe loc. Harta curselor (`web/src/planning/routes-map.ts`, pe
harta de bază) e aceeași în Planificare și în Curse, unde cursa mașinii alese (`?v=`) se vede, iar
celelalte se estompează.

## Foi colete

Pagina **Foi colete** (`/labels`, în aplicația React: `web/src/labels/`, cu datele din `/api/parcels`)
are în stânga coletele din planul de azi, pe transport: cursele dubelor, apoi fiecare transportator și
neplanificatele. Se caută după comandă, client, localitate sau codul coletului. Un colet cu corecturi
salvate are un semn. În dreapta e foaia coletului ales:

- **corecturile:** destinatarul și transportul se aplică întregii comenzi, conținutul și observațiile
  doar coletului. Un câmp diferit de datele automate e marcat, iar „↺” îl readuce la ele. Câmpurile se
  verifică pe loc, cu regulile serverului (`LabelField`). „Revino la datele automate” șterge corecturile
  coletului și ale comenzii;
- **previzualizarea:** foaia cu ce e scris acum, nesalvat (`POST /api/parcels/{nr}/{n}/preview`, după o
  pauză în tastare). „Printează A6” tipărește foaia din previzualizare. „Toate foile comenzii” și
  „Deschide foaia” deschid foile salvate.

Coletul ales și ziua livrării de pe foi (implicit mâine) stau în adresă (`?parcel=CMD-1-01&date=…`).
Din Curse, „Foi colete” deschide pagina la primul colet al cursei (`?trip=`). Săgețile duc la coletul
vecin. Plecarea cu corecturi nesalvate, spre alt colet sau altă zi, cere confirmare.

**Foile de tipărit** sunt pagini ale aplicației: `/labels/order/{nr}` (comanda), `/labels/trip/{duba}`
(cursa, în ordinea opririlor) și `/labels/parcel/{nr}/{n}` (un colet; aici duce codul QR de pe foaie).
Primesc `?date=` și `?format=a4` (patru foi A6 pe o pagină A4; implicit A6, una pe pagină). Foaia
(`parcel-sheet.tsx`) se desenează din `ParcelSheet`. La tipărire, `PrintOnly` (`web/src/ui/print.tsx`, ca și
pentru etichetele locațiilor) pune foile într-un nod direct în `body`, iar stilul de print (`_sheets.scss`)
ascunde restul ferestrei. Mărimea paginii vine din paginile CSS cu nume (`@page a6`, `@page a4`, în
`_parcel-sheets.scss`).

## Bara de status

Jos, pe toată lățimea ferestrei, mereu vizibilă (ca în editoare):

- **etapa zilei:** „Se primesc comenzi · 2 h 10 min până la 16:00”, apoi Planificare, cu roșu
  în ultima jumătate de oră;
- **planul de azi:** confirmat la ce oră sau câte comenzi mai sunt neplanificate (duce la
  Planificare);
- **rutarea**, doar când e o problemă: „Distanțe aproximative · rutarea nu răspunde”
  (kilometrii și costurile din plan sunt atunci estimate);
- **legătura cu serverul:** ora ultimei actualizări a planului sau „Fără legătură”;
- în dreapta, firma și versiunea (`Logistics__Version`).

Bara e `web/src/shell/status-bar.tsx`; datele vin din `GET /api/status`, citit din nou la 30 de
secunde. Un element nou e încă un obiect în lista ei. Pe telefon rămâne doar etapa zilei.

## Navigare

Fără bară laterală: pagina are toată lățimea, iar navigarea stă în două rânduri sus.

- **Bara de sus** (`web/src/shell/shell.tsx`): butonul cu toate paginile, numele firmei (duce
  la panoul principal), **secțiunile**, căutarea și contul. Secțiunile sunt domeniile
  produsului, în ordinea drumului mărfii (Sosiri, Depozit și Transport).
  Administrarea (Setări) stă în meniul contului.
- **Taburile** sunt paginile secțiunii curente, în ordinea din meniu. Pe subpagini se marchează
  tabul cu cea mai specifică adresă.
- **Paginile din meniu** sunt în `web/src/shell/menu.ts`, în ordinea din `main`, fiecare cu
  adresa, numele, iconița și litera scurtăturii. Meniul include și destinațiile care urmează să fie portate.
- **Căutarea** (Ctrl K / ⌘ K sau `/`, `web/src/shell/palette.tsx`): caută în pagini și, de la două
  caractere, pe server (`GET /api/search`), în toate sursele (clase `ISearchSource`, înregistrate în
  `AddWeb`). Un cod întreg (comandă, AWB, număr auto, cu sau fără spații) vine
  primul, iar Enter dat imediat, de pildă de un scaner, îl deschide de îndată ce vine
  răspunsul.
- **Scurtături:** G apoi litera: A Panou principal, O Sosiri, M Rampe, N Neconformități, K
  Stoc, D Depozitare, G Culegere, B Încărcare, L Locații, H Configurație, U Mișcări, C Comenzi, P Planificare,
  R Curse, E Expedieri, F Foi colete, I Istoric, S Setări, T Containere, J Simulări încărcare.
- **Pe telefon** secțiunile sunt în panoul cu toate paginile, iar taburile se derulează orizontal
  până la tabul activ.

## Sosiri

Marfa care vine de la furnizori (logica în `Logistics.Domain.Inbound`). O sosire e un aviz
al furnizorului (din ERP): ce produse vin, cât, când și pe ce rampă e programat camionul.

- **Drumul unei sosiri:** Programată → La poartă (numărul auto) → În descărcare (la o rampă) →
  Recepționată (cât a venit din fiecare produs și cât e deteriorat) → Plecată. Un aviz se poate
  anula cât camionul n-a ajuns. Fiecare pas intră în istoric.
- **Sosiri** (`/inbound`, în aplicația React: `web/src/inbound/`, cu lista din `GET /api/arrivals`):
  lista zilei, cu stările și pasul următor al fiecărui camion, pe care îl spune serverul.
  Întârzierea (peste 15 minute) și așteptarea prea lungă la poartă (30 de minute) se văd în
  coloana Stare. Pașii trec prin `/api/arrivals/{id}/…`.
- **Rampe** (`/inbound/docks`, în aplicația React, din `GET /api/arrivals/docks`) afișează programările
  pe ore, cu intervalele suprapuse pe rânduri separate; așezarea lor o face serverul. Pe telefon,
  programările sunt listate pe rampă. Pentru ziua curentă se văd rampele libere, avizele aflate în
  descărcare și linia „acum”, citite din nou la un minut. O rampă primește un singur camion odată.
- **Rampele** sunt cele din ultima versiune publicată a configurației depozitului (`IDocks`,
  `LayoutDocks`); fără nicio versiune, cele ale configurației de pornire (1–4). Ce e doar în
  ciornă intră la publicare. O sosire programată pe o rampă care nu mai e în configurație apare
  la „Fără rampă”, iar camionul ei se trimite la o rampă a depozitului.
- **Recepția** (`/inbound/receive/{id}`, în aplicația React, cu sosirea din `GET /api/arrivals/{id}`):
  cantitățile pe produs, cu diferența calculată pe loc, și, dacă marfa le are, **lotul și data
  expirării** (vezi **Loturi și expirare** la Depozit). Cât sunt diferențe neconfirmate, plecarea de pe
  pagină întreabă întâi. După recepție, pagina arată ce a venit din fiecare produs.
- **Neconformități** (`/inbound/issues`, în aplicația React, din `GET /api/arrivals/issues`) afișează
  avizele cu lipsuri, surplusuri sau marfă deteriorată. Căutarea găsește avizele după număr, furnizor
  sau produs. Dialogul arată diferențele în timp ce scrii nota, iar nota salvată se vede în recepție.
- **Reguli:** programări de 60 de minute, toleranță 15 minute, așteptare la poartă 30 de minute
  (`Logistics.Domain.Inbound.InboundRules`). Deocamdată sunt valorile implicite; urmează să se
  aleagă în Setări.
- **De rezolvat:** camioanele întârziate (critic), cele care așteaptă la poartă și recepțiile cu
  diferențe nelămurite.

## Containere

Containerele maritime care vin spre firmă (logica în `Logistics.Domain.Containers`): se scrie codul
containerului, iar aplicația aduce linia, portul de încărcare și cel de destinație, nava, ETA-ul și
toate evenimentele, apoi le întreabă din nou singură până când containerul iese din terminalul de
destinație.

- **Codul** se verifică după ISO 6346 (4 litere, 7 cifre, cifra de control) înainte de orice întrebare;
  spațiile și liniuțele nu contează (`mrsu 685942-7` = `MRSU6859427`).
- **Sursele** sunt platforme de urmărire, fiecare cu contul și cota ei. Fiecare are un adaptor în
  `Logistics.Infrastructure/Containers/<Platforma>/` (`IContainerSource`) care traduce răspunsul ei
  în forma aplicației (`ContainerTrack`: linia, porturile UN/LOCODE, ETA, evenimentele pe vocabularul
  DCSA: intrat în terminal, încărcat, plecat, sosit, descărcat, ieșit). Drumul (`ContainerJourney`:
  starea, nava de acum, porturile pe rând, ETA trecut) se calculează doar din forma asta, deci arată
  la fel oricare a fost sursa. O sursă nouă: un adaptor, o înregistrare în `AddContainerSources` și
  testele lui pe răspunsuri înregistrate.
- **Alegerea sursei** (`ContainerSources`): un container rămâne la sursa care l-a găsit, fiindcă
  reîntrebarea e gratuită. Unul nou încearcă sursele în ordinea din **Containere → Surse**, sărind
  sursele care au luat deja în luna curentă cât le e limita, pe cele fără cheie și pe cele care nu-l
  găsesc sau nu mai au cotă. Dacă o sursă nu răspunde acum, containerul așteaptă rândul următor, nu
  trece la altă sursă (ar consuma încă o cotă). Dacă sursa unui container nu mai primește cheia, îl
  preia următoarea.
- **Urmărirea** (`ContainerTracking`) rulează la fiecare oră și întreabă doar containerele urmărite,
  neajunse, pentru care sursa nu a cerut să aștepte (de pildă Traqo nu are date noi mai des de
  12 ore). „Întreabă acum”, din pagina containerului, nu așteaptă.
- **Paginile:** Containere (`/containers`: lista, pe pagini, și adăugarea unui cod, verificat pe loc: forma
  și cifra de control), pagina unui container
  (`/containers/{cod}`: unde e, drumul pe porturi, evenimentele efective și cele estimate) și Surse
  (`/containers/sources`: sursele folosite, ordinea, limita lunară, cheile). Sursele și cheile le
  schimbă doar administratorul; cheile stau în secretele firmei și nu se trimit înapoi.
- **Harta** (`/containers/map`, butonul „Harta” din listă): containerele urmărite care n-au ieșit din
  port, fiecare unde e acum (culoarea stării), cu drumul parcurs (linie plină) și cel rămas până la
  destinație (întreruptă), plus porturile (destinațiile mai mari). Clic pe un container: unde e,
  nava, drumul, ETA-ul și pagina lui.
  - **Unde e** (`ContainerTrace`, din forma aplicației): în port, portul ultimului eveniment
    efectiv; pe mare, un loc estimat pe drumul dintre portul din care a plecat și următorul, după
    cât s-a scurs din timpul dintre plecare și sosirea așteptată acolo (sau ETA-ul destinației).
  - **Porturile** se pun pe hartă cu locul dat de sursă (Traqo îl dă pentru fiecare port); unul fără
    loc nu se desenează. Listele publice (UN/LOCODE) au coordonate lipsă sau greșite la porturi mari,
    deci nu le folosim.
  - **Drumul pe mare** (`ISeaRoutes`, `Containers/SeaRoutes/MarnetRoutes`): cel mai scurt drum pe
    rețeaua maritimă Eurostat SeaRoute (MARNET, licență EUPL-1.2, `MARNET-LICENSE.txt`), prin
    strâmtori și canale (Bosfor, Suez, Malacca), nu peste uscat. Rețeaua (~56.000 de puncte,
    1,6 MB comprimată) e o resursă a infrastructurii, pusă de `scripts/sea-routes.sh` din pachetul
    npm `@ssroute/data-eurostat`; se citește o dată, la prima hartă (~0,2 s), un drum nou durează
    câteva milisecunde, iar drumurile calculate se păstrează cât merge aplicația. E un drum pentru
    desen, nu pentru navigație.
  - Leaflet se încarcă doar pe pagina hărții. Harta de bază (OpenStreetMap) e în `web/src/ui/base-map.ts`,
    singurul modul din aplicație care importă Leaflet; desenul containerelor e în
    `web/src/containers/containers-map.ts`, iar cel al curselor în `web/src/planning/routes-map.ts`.
- **API:** `GET /api/containers?page=` (pe pagini, cu câte sunt urmărite), `GET /api/containers/{cod}` (cu
  drumul pe porturi), `POST /api/containers` (`{ number }`), `POST /api/containers/{cod}/refresh`,
  `DELETE /api/containers/{cod}`, `GET /api/containers/map` (drumurile, containerele și porturile, cu
  punctele `{ lat, lng }`), `GET` și `PUT /api/containers/sources` (cu `canEdit`).
- **Traqo** (`Containers/Traqo/`, API v1): `GET container/{cod}` cu cheia ca `Authorization: Bearer`;
  Traqo găsește singur linia. Un cod nou ia un loc din cota contului, iar reîntrebarea unuia deja în
  cont e gratuită. Cheia se face din contul Traqo, pagina Developer, cu „Developer mode” pornit.
- Adăugarea, oprirea urmăririi și schimbarea surselor intră în istoric.

## Simulări încărcare

Cât încape într-un container maritim sau într-o semiremorcă, înainte de comandă (logica în
`Logistics.Domain.LoadPlans`, paginile în aplicația React: `/load-plans`, lista cu una nouă, și
`/load-plans/{id}`, editorul, în `web/src/load-plans/`). O simulare are un nume, un spațiu și marfa de
încărcat; se salvează singură, după o pauză de la ultima schimbare (o schimbare a mărfii sau a spațiului
o așază întâi din nou), și la plecarea de pe pagină. Pașii editorului (marfa, așezarea, mutările, ce se
salvează) sunt în `load-plan-editor.ts`, fără ecran, cu testele lor.

- **Spațiile** (`CargoSpaces`): containerele uscate 20' DV, 40' DV, 40' HC și 45' HC, reefer-ele
  20' și 40' HC, semiremorcile cu prelată (13,6 m și mega) și cea frigorifică. Valorile de pornire,
  cu sursa lor în cod: la containere, interiorul și ușa minime din ISO (IMO MSC.1/Circ.1498, materialul
  Codului CTU) și sarcina utilă la 30.480 kg brut minus tara de planificare; la camioane, fișele
  producătorilor și 40 t pe drum (Directiva 96/53/CE) minus tractorul și remorca. Unde sursele nu dau
  tara (reefer-ele, semiremorca frigorifică), sarcina utilă rămâne goală și se scrie de pe plăcuța
  lui. Măsurile, ușa și sarcina utilă se schimbă în simulare, după containerul sau camionul primit;
  felul, caroseria și numele vin din catalog.
- **Marfa:** paleți (EUR, industrial, Asia, America după ISO 6780, sau alt format), cutii fără palet
  și **produse din fișe** (Depozit → Produse): paletul plin din fișă, cu măsurile, greutatea și
  stivuirea lui, căutat după cod sau denumire (doar produsele cu paletul complet în fișă). Fiecare
  marfă are bucățile ei: laturile (mm), greutatea (kg), dacă se stivuiește și câte sunt.
- **Așezarea** (`web/src/load-plans/packing.ts`): marfa stă cu fața în sus și se rotește doar pe podea; peste
  alta stă pe cel puțin 70% din bază, iar amândouă trebuie să se stivuiască; prin ușă trece doar ce
  e mai îngust și mai jos decât ea; ce ar trece de sarcina utilă rămâne afară. Automat: întâi marfa
  cea mai grea, de la capăt spre uși, de două ori (fiecare marfă întâi cum e dată, apoi rotită) și
  rămâne cea cu mai mult volum pus (așa ies culoarele pe lat și pe lung: 11 paleți EUR într-un 20',
  34 pe o prelată); o încărcătură parțială se mută apoi spre uși, până are centrul de greutate la
  mijloc. De mână: o bucată se trage pe podea (se lipește de pereți și de vecini), R o rotește, Ctrl Z
  anulează; o poziție care încalcă o regulă se vede roșie și nu se păstrează, iar o bucată cu marfă
  peste ea nu se mută. Serverul verifică aceleași reguli, cu aceleași mesaje (`LoadPlanRules`).
- **Echilibrul** (`web/src/load-plans/balance.ts`, Codul CTU, anexa 7): centrul de greutate al mărfii, pe
  lungime, lățime și înălțime. La container: în banda din mijloc lată de 5% din lungime e bine,
  până la 10% doar cu spreadere care compensează (benzile se văd pe podea); la camion, limitele sunt
  în diagrama vehiculului. Pe înălțime, sub jumătatea spațiului.
- **3D** (`web/src/three/load-plan-view.ts`, `web/src/three/cargo/`, deținută de `plan-scene.tsx`): containerul din tablă ondulată (profilul tipic
  al pereților), cu cadrul, colțarele, ușile deschise și barele lor, reefer-ul cu agregatul de frig,
  semiremorca cu tractorul; marfa ca stocul din depozit (cutii kraft pe paleți EUR), în nuanța
  mărfii ei; materialele, lumina și umbra de contact ale depozitului. Peretele dinspre cameră și
  acoperișul se ascund („Închis” le arată).
- **API:** `GET /api/load-plans?page=` (cele salvate mai recent întâi, cu câte bucăți sunt puse, volumul
  și greutatea lor), `GET /api/load-plans/{id}`, `GET /api/load-plans/spaces` (spațiile standard, cu
  valorile de pornire), `POST /api/load-plans` (`{ name, space }`), `PUT /api/load-plans/{id}`
  (`{ plan }`, cu versiunea văzută: 409 dacă s-a salvat între timp; 422 cu toate problemele în
  `problems`), `DELETE /api/load-plans/{id}`, `GET /api/load-plans/products?q=`.

## Depozit

Stocul pe locații (logica în `Logistics.Domain.Warehouse`; marfa intră din Sosiri și se culege
pentru Comenzi).

- **Drumul mărfii:** recepție (`RECEPTIE`) → raft (→ alt raft) → zona de expediere (`EXPEDIERE`)
  → încărcată (iese din depozit). Fiecare pas e o mișcare în registru.
- **Întâi marfa cea mai veche (FIFO):** marfa își păstrează ora recepției oricât s-ar muta
  (stocul e ținut pe loturi de intrare). Dintr-o locație pleacă întâi marfa cea mai veche, iar
  o listă de culegere ia întâi de pe raftul cu marfa cea mai veche, și după ce din el s-a
  cules doar o parte. Lângă un produs se vede ora recepției celei mai vechi mărfi din locație.
- **De unde vine marfa:** la recepția unei sosiri, marfa bună (primită, fără cea deteriorată)
  intră în **zona de recepție** (`RECEPTIE`). Depozitul se înscrie la Sosiri ca observator al
  recepției (`IReceiptObserver`), deci Sosirile nu știu de el. Un produs al unui aviz intră o singură dată.
- **Depozitare** (`/warehouse/putaway`, în aplicația React, din `GET /api/stock/putaway`; pasul e
  `POST /api/stock/putaway`): ce așteaptă în recepție, cu raftul sugerat: unde e deja
  produsul (neblocat) sau, altfel, cel mai potrivit raft liber, după configurația publicată
  (`LayoutPlan`): întâi rândurile clasei de marfă a produsului, apoi cele fără clasă, apoi cele
  doar preferate de altă clasă; la fel de potrivite, cel mai aproape de recepție (zona de recepție
  sau prima rampă, pe drumul prin culoar), apoi cel mai jos. Un rând exclusiv al unei clase
  („doar ea”) nu primește altă marfă: depozitarea acolo e refuzată. Fără configurație publicată,
  primul raft liber, în ordinea codurilor. Se poate depozita și doar o parte. Cu fișele
  produselor (mai jos, **Capacitatea locațiilor**), sugestia caută un raft unde încape toată
  cantitatea; dacă nu e niciunul, pe cel unde încape cel mai mult („încap 80 BUC”), iar restul
  primește apoi alt raft. Ce nu încape e refuzat, cu cât mai încape.
- **Culegere** (`/warehouse/picking`, în aplicația React, din `GET /api/picks`; pașii prin
  `/api/picks/…`): comenzile cu produse din ultimele 2 zile primesc o
  **listă de culegere** (butonul „Fă listele de culegere”). Se culeg doar liniile comenzii cu
  cod de produs (SKU) din ERP. Lista ia fiecare produs de pe rafturi în ordinea **regulii lui de
  rotație** (mai jos; implicit FEFO: întâi marfa care expiră mai repede, apoi cea mai veche), doar
  marfă neexpirată, fără rafturile blocate și fără ce e promis deja altor liste. Ce nu ajunge rămâne
  **lipsă stoc**. Când marfa care lipsea intră între timp, lista se completează din stoc, după
  aceleași reguli: „Caută în stoc” pe listă sau „Completează lipsurile” pentru toate (cele mai
  vechi întâi). „Culeasă” (cu cantitatea luată de pe fiecare raft, implicit tot) mută marfa în
  zona de expediere. „Încărcată” o scoate din depozit, comandă cu comandă; de obicei se încarcă
  pe curse, din Încărcare (mai jos). Stările listei: De cules → La expediere →
  Încărcată (`Logistics.Domain.Warehouse.PickStatus`); culegerea și încărcarea intră în istoric.
  Rândurile unei liste vin în **ordinea drumului de culegere** (`LayoutPlan.RouteIndex`): culoar
  după culoar, de la nord la sud, fiecare parcurs în sensul invers celui dinainte (drumul în S),
  iar într-un loc de jos în sus; lipsurile la urmă. Fiecare rând își păstrează poziția din listă,
  după care se trimite cât s-a cules. „Traseu” deschide simularea listei în Locații 3D (mai jos);
  traseul scurt de acolo se poate pune pe listă (`POST api/picks/{id}/route`, `Pick.Reorder`):
  rândurile rămân apoi în ordinea lui („în ordinea traseului”), până la cules sau la o completare
  din stoc. Schimbarea intră în istoric.
- **Stoc** (`/warehouse`, în aplicația React: `web/src/warehouse/`, din `GET /api/stock`): pe produs,
  totalul, cât e în recepție, cât e în zona de expediere, pe ce rafturi și prima dată de expirare
  („expirat”, „în 5 zile”), după ceasul serverului.
- **Loturi și expirare** (`StockLot`, `Lots`): la recepție, marfa bună a fiecărui produs poate
  primi lotul (numărul de la furnizor) și data expirării, amândouă opționale; „+ Alt lot” o
  împarte pe mai multe loturi, cu cantitatea fiecăruia (adunate, cât marfa bună).
  - Lotul rămâne pe marfă la depozitare, mutare, culegere și încărcare. Dintr-o locație pleacă
    loturile în ordinea regulii de rotație a produsului (implicit **FEFO**: întâi ce expiră mai
    repede, apoi cea mai veche marfă; marfa fără dată, la urmă).
  - Marfa expirată nu se culege: lista de culegere o ocolește, iar culegerea de pe un raft cu
    marfă expirată ia doar ce e bun. Se poate muta (deoparte, în carantină) sau scoate la inventar.
  - În registru rămâne câte un rând pe lot (căutarea din Mișcări găsește și lotul): se vede unde a
    plecat fiecare lot. Fereastra raftului (hartă și 3D) arată loturile fiecărui produs, cu cele
    expirate în roșu și cele care expiră în 30 de zile în galben.
  - Marfa de dinainte rămâne fără lot.
- **Rotația stocului** (`Logistics.Domain.Warehouse.Rotation`, în nucleu): din ce lot și de pe ce
  raft pleacă întâi marfa unui produs. Fiecare produs are regula lui (pe fișă, în Produse sau în
  CSV); fără ea, cea implicită din **Setări** (Program și depozit; de la început FEFO).
  - Regulile: **FEFO** (întâi ce expiră), **FIFO** (întâi ce a intrat primul), **LIFO** (întâi ce
    a intrat ultimul), **Cât mai puține opriri** (o locație care are toată cantitatea, altfel cele
    mai pline), **Golește rafturile** (întâi locațiile cu cea mai puțină marfă) și **La îndemână**
    (nivelurile de jos, apoi ordinea drumului de culegere). Ultimele trei iau loturile dintr-o
    locație după FEFO.
  - O regulă face două lucruri (`RotationRule`): ordinea loturilor dintr-o locație (o mișcare
    fără lot — culegere, depozitare, mutare, încărcare — ia din ele așa, și în bază) și ordinea
    locațiilor de unde ia lista de culegere. Marfa expirată nu se culege, oricare ar fi regula.
  - Cine alege regula unui produs: `RotationPolicy` (fișa, altfel Setările). O regulă nouă se
    face din `RotationRule` și se adaugă în `StockRotation.All`; cheia ei merge apoi în fișă, CSV
    și Setări.
- **Capacitatea locațiilor** (`Logistics.Domain.Warehouse.Capacity`): cât încape pe o locație
  iese din spațiul ei, din configurația publicată (`LocationSpace`: lățimea coloanei, adâncimea,
  înălțimea liberă până la nivelul de deasupra, felul raftului și sarcina pe locație, în kg),
  și din **fișele produselor**.
  - Trei măsuri, fiecare cu cât ia locația: **paleții** (la paletizare, câți încap pe lățimea
    coloanei, câte 0,9 m; la sol, câți pe adâncimea locului, câte 1,2 m; un palet început e un
    palet), **volumul** (85% din cutia locației) și **greutatea** (doar unde e dată sarcina).
    Ocuparea e cea mai plină dintre ele.
  - Ce nu se știe nu oprește nimic: un produs fără fișă (sau fără o măsură) încape oriunde, ca
    înainte.
  - Depozitarea și mutarea refuză ce nu încape („Nu încape pe A-01-1: ar fi 3 paleți din 2. Mai
    încap 20 BUC.”). Raftul e ținut pe loc de pas, deci două depozitări deodată nu-l umplu peste
    ce ia.
  - Harta din Locații arată ocuparea pe fiecare locație (procentul și o bară; „Plină”, „Peste
    capacitate”), iar fereastra raftului, măsurile. În 3D, o locație plină pe jumătate are
    jumătate din paleți sau colete (un palet din doi pe o coloană de 1,8 m) ori cutia mai joasă.
- **Produse** (`/warehouse/products`, „Produse” pe pagina Stoc; în aplicația React, din
  `GET /api/products`; logica în `Logistics.Domain.Warehouse.Products`): fișa fiecărui produs (paletul plin: laturile în mm și
  greutatea în kg, cu tot cu paletul; câte bucăți sunt pe el; dacă se stivuiește) și regula de
  rotație a stocului (coloana „Rotație”; „(implicit)” când e cea din Setări), pentru cele din stoc și
  cele importate. La capacitatea locațiilor, o bucată ocupă paletul împărțit la bucățile de pe el;
  în simulările de încărcare, produsul e paletul din fișă.
  - O completează oricine lucrează în depozit, din „Fișa” (o celulă goală: nu se știe) sau din
    **CSV**: „Exportă CSV” (`GET /api/products.csv`) dă toate produsele (cu „;” și virgula zecimală, pentru Excel), iar
    „Importă CSV” le ia înapoi, toate sau niciunul. Antetul:
    `cod;denumire;um;lungime_palet_mm;latime_palet_mm;inaltime_palet_mm;greutate_palet_kg;buc_pe_palet;stivuibil;rotatie`
    (coloanele în orice ordine; trebuie doar „cod”); o celulă goală lasă ce era. La „stivuibil”:
    `da` sau `nu`; la „rotatie”: cheia regulii (`fefo`, `fifo`, `lifo`, `fewest-stops`,
    `empty-first`, `at-hand`) sau `implicit`. Așa vin și din ERP. Un fișier cu coloanele de
    dinainte, ale unei bucăți (`lungime_mm` …), e refuzat: citit ca paletul, ar da altă capacitate.
  - „Doar fără măsuri” arată ce mai e de completat. Fiecare salvare și fiecare import intră în
    istoric.
- **Mutarea între rafturi** („Mută” la fiecare produs, în fereastra raftului din Locații și în
  panoul din 3D; `POST /api/stock/relocate`): o cantitate dintr-un produs de pe un raft pe altul,
  cu raftul sugerat după aceleași reguli ca la depozitare (`GET /api/stock/suggest`, fără raftul
  de plecare). Marfa își păstrează ora recepției. Se poate goli și un raft blocat, dar nu se pune
  pe unul blocat sau pe un rând exclusiv al altei clase, iar ce e promis listelor de culegere
  rămâne pe raft. Mutarea e o mișcare în registru („Mutare între rafturi”) și intră în istoric.
- **Locații** (`/warehouse/locations`, în aplicația React: `web/src/warehouse/locations-page.tsx`): harta
  rafturilor pe rânduri și niveluri. Se desenează doar rândurile din dreptul ecranului (TanStack Virtual), fiecare
  măsurat după desenare: un depozit are mii de locații (în producție, 3588 în 61 de rânduri), iar toate odată țineau
  pagina blocată secunde întregi. Căutarea după codul raftului, codul produsului sau denumire afișează
  locațiile găsite. Un raft se deschide într-o fereastră (`location-dialogs.tsx`): ce e în el, cu loturile,
  motivul blocării, blocarea sau deblocarea și „Mută” la fiecare produs. Harta vine din
  `GET /api/warehouse/locations?q=`: fiecare rând cu felul lui din configurația publicată, nivelurile
  de sus în jos și, pe fiecare, locația din fiecare coloană, cu starea și culoarea ei (liberă,
  ocupată, plină, peste capacitate, blocată), ocuparea, produsele cu loturile lor și marfa expirată;
  la căutare, și locațiile găsite (căutarea e `LocationSearch`, aceeași pentru etichete).
  - **3D** (`?view=3d`, butonul „3D” de lângă căutare): depozitul desenat după configurația
    publicată (fără ea, cea de pornire), cu stocul pe locații (dunga în culoarea clasei mărfii) și
    locațiile blocate în roșu. Datele vin din `GET /api/warehouse/scene?q=`: configurația (documentul
    `WarehouseLayout`) și versiunea ei, fiecare raft cu ce arată harta despre el și clasa după care se
    colorează (a mărfii, altfel a rândului), rafturile care nu sunt pe configurație, câte produse sunt
    în recepție și la expediere, ce găsește căutarea și culegerile din ultimele 30 de zile. Listele de
    cules pentru simulare vin din `GET /api/picks`. Căutarea lasă pline doar locațiile găsite și pune deasupra fiecărei
    coloane de raft cu ce s-a găsit o **săgeată roșie** care, când apare, urcă și coboară o dată,
    încet, cu umbra ei pe raft, apoi stă (de departe e mai mare, dar nu trece de acoperiș; mișcarea
    o face placa video, `stock/pointers.ts`); cu o
    singură locație găsită, camera merge la ea. Unghiuri (ansamblu, plan, rafturi, rampe) și straturi (hala, etichetele, ocuparea
    pe rânduri, activitatea: culegerile din ultimele 30 de zile pe rânduri, cu cele mai folosite
    rânduri în panou). Privită de afară, hala e deschisă ca un container în simularea de încărcare
    (`hall/shell.ts`): fără acoperiș (cu fermele și lămpile lui) și fără pereții dintre cameră și
    hală, cu stâlpii de lângă ei; pereții din spate și din lateral rămân, iar de sus se văd toți, ca
    margini. Sub mouse, o locație goală își arată conturul (unde ar sta marfa), iar una
    cu marfă își colorează marfa (cutiile cu paleții lor) în albastru deschis; locația aleasă are
    marfa într-un albastru care pulsează de două ori, apoi stă, fără linii în jur (goală, doar conturul ei;
    `stock/highlight.ts`). Un clic pe o locație o alege doar pe ea: alături, unde e, clasa rândului, ce e
    în ea și blocarea sau deblocarea, din aceeași fereastră ca harta. Un clic pe plăcuța de sus a
    unui rând alege tot rândul: e adus în față, cu celelalte rafturi și marfa lor aproape
    transparente (`stock/ghosts.ts`; în plimbare, nu), iar alături sunt felul raftului, coloanele și
    nivelurile, clasa și ocuparea lui. O locație goală din fața plăcuței nu-i fură clicul: doar
    marfa ei, dacă o acoperă. Fără nimic ales, depozitul pe scurt (ocuparea, clasele de marfă, ce
    s-a găsit). După o blocare sau o mutare datele se citesc din nou, iar camera, straturile, locația sau
    rândul ales și plimbarea rămân. Pagina e `web/src/warehouse/locations-3d-page.tsx`; desenul îl deține
    `warehouse-scene.tsx` (scena: `web/src/three/warehouse/view.ts`), iar stocul de desenat, cifrele, clasele
    și activitatea le calculează `locations-3d.ts`. Desenul (three.js și scena) se încarcă doar în vederea 3D,
    nu și pentru hartă.
  - **Cât se desenează** (`web/src/three/warehouse/stock/stock.ts`): marfa e desenată cu câte o piesă
    pe fel de piesă (cutia, banda, eticheta, dunga, scândura, calupul, paletul ca bloc) pentru tot
    depozitul, deci câteva apeluri de desenare oricâte locații ar fi. E împărțită pe celule de 32 m, ca
    rafturile; celulele din afara cadrului nu se desenează. Detaliul e după cât s-ar vedea pe ecran, de
    la colțul celulei cel mai apropiat de cameră: cât golul pentru furci al paletului are măcar 2
    pixeli, paletul e în piese (scânduri, calupuri) și cutiile au bandă (piesele astea se calculează
    doar pentru celulele apropiate); mai departe, paletul e un singur bloc, iar banda lipsește; de unde
    eticheta ar avea sub un pixel, rămân cutia și paletul ca bloc. Pragurile țin de pixelii desenului
    și de unghiul camerei (mărit în plimbare, detaliul vine de mai departe), deci sunt aceleași pe
    telefon și pe un monitor 4K. Căutarea și rândul ales doar împart marfa între piesele pline și cele
    estompate. Umbra mărfii e a cutiei și a paletului ca un bloc, nu a scândurilor și calupurilor:
    din 2 piese pe palet în loc de 21. Cu cutia deasupra, prin palet nu trece lumină; doar la gura
    golurilor pentru furci ar intra câțiva centimetri, iar acolo umbra e plină. Umbra o fac piese care
    doar fac umbră (stratul `SHADOW_ONLY` din `core/kit.ts`, pe care îl vede doar camera umbrei
    soarelui), nedecupate după camera scenei: umbra unei cutii din afara cadrului poate cădea în el.
    Plăcuțele rândurilor (`racks/signs.ts`) sunt și ele o singură piesă pentru toate, iar codurile lor
    un lot de texte (`createTextBatch` din `core/text.ts`, cu BatchedText din troika: un apel de
    desenare): textul e doar pe plăcuțele ale căror litere au pe ecran măcar 2 pixeli, cel mult 1.024
    deodată, cele mai apropiate, și se refolosește pe măsură ce camera se mută; literele se pregătesc
    în fundal, în worker-ul bibliotecii. Rândul ales își are plăcuța separat, cu textul ei; celelalte
    rămân în spate, fără text.
  - **Se desenează doar ce se schimbă** (`web/src/three/viewport.ts`, cu `onDemand`): cât nu se
    mișcă nimic, scena nu se desenează deloc, iar pe ecran rămâne ultimul cadru (placa video stă:
    mai puțină baterie și căldură, iar restul paginii răspunde mai repede). Un cadru se desenează
    când s-a mișcat camera sau s-a schimbat mărimea desenului (`three/camera-watch.ts`), când scena
    a făcut o schimbare (o locație aleasă, mouse-ul pe altă locație, căutarea, un strat, stocul,
    configurația) și când o piesă s-a schimbat singură și și-a anunțat scena (`three/redraw.ts`):
    o textură încărcată, literele unei plăcuțe gata, săgețile și pulsul cât se mișcă, simularea
    culegerii cât merge, echipamentele (camionul, banda, stivuitorul) mișcate de pagină. O piesă
    nouă care se schimbă singură trebuie să-și anunțe scena la fel (`redraw(piesă)`). Harta umbrelor
    se refă doar după o schimbare a scenei (`frameWork` din `viewport.ts`): lumina și ce face umbră țin
    de scenă, deci camera mutată n-o schimbă.
  - **Cât de repede se desenează** (`?perf=1` în adresa paginii, și pe pagina de probă a scenei; textul contorului e
    în `web/src/three/warehouse/frame-text.ts`): în colțul desenului, o dată pe secundă, cadrele pe secundă, cât
    durează un cadru și cât din el lucrează procesorul, triunghiurile și apelurile de desenare ale
    unui cadru (cu umbrele și contururile) și câți pixeli se desenează, la ce calitate. Cu procesorul
    puțin ocupat și totuși cadre puține, placa video nu ține pasul. În repaus scrie că nu se
    desenează nimic; cadrele pe secundă se măsoară cât se desenează încontinuu (camera rotită câteva
    secunde). Măsurarea o face bucla de desen (`web/src/three/viewport.ts`, cu `measure`; ferestrele
    de câte o secundă: `three/frame-stats.ts`). Pe pagina de probă, `?still=1` oprește banda, ca
    scena să intre în repaus.
  - **Zborul peste depozit, din tastatură** (`web/src/three/warehouse/navigation/fly.ts`, doar în Locații 3D;
    în editor săgețile mută rafturile): W/S sau săgețile sus/jos merg înainte și înapoi (încotro
    privește camera), A/D sau săgețile stânga/dreapta în lături, Q/E rotesc, R/F (sau + și −)
    apropie și depărtează, Shift grăbește. Camera rămâne la aceeași înălțime și același unghi,
    merge mai repede când e sus (cam o hală în 2 s din ansamblu), pornește și se oprește lin și nu
    iese de deasupra halei. Mutatul cu mouse-ul (clic dreapta sau Ctrl/Shift + trage) e pe podea:
    punctul privit nu mai urcă sau coboară când camera e aproape.
  - Bara de deasupra desenului: în stânga unghiurile (ansamblu, plan, rafturi, rampe), la mijloc ce
    se vede (hala, etichetele, ocuparea, activitatea), în dreapta iconițele: info (cum se folosește desenul și plimbarea, într-un
    panou care se închide la un clic în afară sau la Esc), plimbarea (omul care merge) și ecranul
    complet.
  - **Plimbare** (iconița cu omul care merge; `web/src/three/warehouse/navigation/walk.ts`): prin depozit, la
    ochii unui om de 1,7 m. W/S sau săgețile sus/jos merg, A/D pășesc în lături, săgețile
    stânga/dreapta (sau Q/E) întorc, Shift aleargă, trasul cu mouse-ul (sau cu degetul) privește în
    jur, Esc iese (tastele sunt și în panoul de info). Rotița, ca în Street View: înainte mărește
    (până la ~×4), înapoi micșorează la loc, iar de acolo încă puțin înapoi ridică lin camera
    deasupra locului unde e omul, în vederea obișnuită (nu unde era camera înainte de plimbare). Nu se trece prin rafturi, stâlpi, echipamente sau pereți. Cu o locație aleasă,
    plimbarea pornește în culoar, în fața ei; clicul alege locația sau rândul și în plimbare. Pe
    tabletă, mersul are butoane pe ecran. După o blocare, plimbarea continuă de unde era. Cu stratul
    „Hala” pornit, în plimbare hala e închisă (`hall/shell.ts`): pereți din panouri pe soclu de
    beton, cu golurile ușilor de la rampe, acoperișul peste ferme și lămpi atârnate cam la 6 m una
    de alta (nu deasupra rafturilor prea înalte), cu lumina lor, albă, de sus. Cu
    etichetele pornite, în plimbare ele sunt la nivelul omului: codul fiecărei locații din jur (cam
    9 m) pe grinda ei, fix pe fața raftului, ca etichetele adevărate (nu se întorc după om;
    `walk-labels.ts`: căutate pe celule de 9 m, doar în jurul omului, și desenate împreună: ramele
    cu instanțe, codurile într-un lot de texte), iar plăcuțele rândurilor coborâte la ochi.
  - **Ecran complet** (iconița din dreapta barei, unde browserul îl permite): desenul și panoul pe tot ecranul,
    fără barele aplicației (mesajele și ferestrele rămân). Esc iese.
  - **Simularea culegerii** (`?pick=` id-ul listei; „Traseu” în Culegere sau „Simulează
    culegerea” în panoul depozitului): pe unde merge stivuitorul pentru o listă de cules, cât și
    cât durează. Pleacă din zona de expediere (altfel de pregătire, altfel de la prima rampă),
    trece pe la fiecare locație o dată și se întoarce. Drumurile ocolesc rafturile, stâlpii și
    echipamentele: hala e o grilă de cel puțin 25 cm, cu obstacolele lățite cu jumătate din
    stivuitor, iar distanțele vin din Dijkstra din fiecare oprire (`web/src/warehouse/pick-route.ts`).
    „Traseul scurt” (cel mai apropiat următor, îmbunătățit cu 2-opt, pornind și din ordinea
    listei, deci niciodată mai lung) se compară cu „Ordinea listei”: metri și timp economisiți.
    Timpul estimat: 1,6 m/s mersul, 0,35 m/s furcile, 15 s pe produs luat, 4 s întorsul la
    fiecare raft (`FORKLIFT`). În desen (`three/warehouse/pick-sim.ts`): banda traseului cu săgeți, opririle
    numerotate și stivuitorul care merge, se întoarce spre raft, ridică furcile la nivelul
    locației și ia marfa. Se pornește, se oprește, se grăbește (×1, ×5, ×20), se sare la o
    oprire; camera poate urmări stivuitorul de sus. Ce n-are stoc, nu e pe plan sau unde
    stivuitorul nu ajunge apare separat. Listele vin din `GET /api/picks` (cele deschise), iar „Pune traseul
    scurt pe listă” trimite ordinea rândurilor (`POST /api/picks/{id}/route`). Panoul e
    `web/src/warehouse/pick-simulation.tsx`; simularea merge mai departe și cât panoul arată o locație.
- **Etichete de locație** (`/warehouse/locations/labels`, în aplicația React: `web/src/warehouse/location-labels-page.tsx`;
  „Etichete” lângă căutarea din Locații, la fiecare rând, la locația aleasă în 3D și la rândul ales în
  Configurație, într-un tab nou; „Printează” tipărește doar paginile): codul mare, rândul, coloana și
  nivelul, clasa de marfă (dunga în culoarea ei și numele, citit și alb-negru) și codul QR. În QR e
  doar codul locației („A-01-2”): un scaner îl scrie unde e cursorul, în câmpul „Raftul” de la
  depozitare sau mutare ori în căutarea aplicației. Toate locațiile (rafturile, apoi recepția și
  expedierea), `?rows=A,B`, `?codes=A-01-1,A-01-2` sau `?q=` (ca în Locații). Formatele: `a4` (24 pe
  o foaie A4, 70 × 37 mm, pentru grinzi; implicit), `roll` (100 × 50 mm, câte una, pentru imprimanta
  de etichete) și `rows` (plăcuțele rândurilor, A4 culcat, pentru capătul raftului). Logica:
  `Logistics.Domain.Warehouse.LocationLabels`; etichetele vin din `GET /api/warehouse/labels` (cu
  aceleași `codes`, `rows`, `q`; o căutare fără rezultat e 404), plăcuțele din
  `GET /api/warehouse/labels/rows?rows=`, iar formatul îl alege pagina.
- **Inventar** (`/warehouse/locations/counts` și foaia unuia, `/warehouse/locations/counts/{id}`, în aplicația
  React, din `GET /api/counts` și `GET /api/counts/{id}`; „Inventar” lângă căutarea din Locații; logica în
  `Logistics.Domain.Warehouse.Counts`): numărarea rafturilor.
  - **Pornirea** („Inventar nou”): rândurile alese sau tot depozitul, eventual cu numărătoare
    oarbă (cine numără nu vede cât ar trebui să fie; nici în sursa paginii). Rafturile se
    blochează cu motivul „Inventar INV-0001”: nu se depozitează, nu se culege și nu se mută marfă
    pe ele sau de pe ele, iar blocarea nu se ridică de mână. Ce era pe fiecare raft se păstrează
    ca la pornire. Nu intră un raft cu marfă promisă unei liste de culegere (se culege întâi);
    rafturile deja la alt inventar rămân la el.
  - **Numărarea** (foaia inventarului, rafturile în ordinea drumului de culegere): pe fiecare
    raft, cât s-a găsit din fiecare produs, plus produsele găsite în plus (codul; numele și
    unitatea vin din stoc, dacă produsul e știut). „Gol” înseamnă zero din toate. Un raft se
    poate număra din nou cât e deschis inventarul. Câmpul de sus primește codul scanat de pe
    eticheta raftului și duce la el; „Doar ce e de numărat” ascunde rafturile gata.
  - **Închiderea** arată întâi diferențele și cere toate rafturile numărate. Fiecare diferență
    față de stocul de acum devine o mișcare „Ajustare inventar” (cu numărul inventarului:
    „A-01-1 → lipsă la inventar” sau „găsit în plus → A-01-2”), apoi rafturile se deblochează
    (cele blocate dinainte rămân blocate, cu motivul lor). **Anularea** deblochează rafturile și
    lasă stocul cum era. Pornirea, închiderea și anularea intră în istoric.
  - Publicarea configurației nu scoate un raft aflat la inventar.
- **Mișcări** (`/warehouse/moves`, în aplicația React: `web/src/warehouse/`, cu datele din
  `GET /api/warehouse/moves`) afișează intrările din recepție, depozitările, mutările între
  rafturi, culegerile, încărcările și ajustările de inventar, cu traseul, documentul și operatorul. Ziua și
  tipul se pot selecta, iar căutarea găsește produsul, locația, avizul, comanda sau lotul. Stocul se
  schimbă odată cu înregistrarea mișcării în registru.
- **De rezolvat:** listele cu lipsuri care se pot completa acum din stoc, comenzile fără stoc
  destul, listele neculese de peste 3 ore, marfa care stă în recepție de peste 2 ore, comenzile
  fără listă de culegere, marfa de pe un rând exclusiv al altei clase (pusă înainte ca rândul să
  fie al clasei; duce la ea în Locații 3D), locațiile cu mai mult decât încape (după o fișă sau o
  sarcină schimbată), loturile expirate (nu se mai culeg) și cele care expiră în 30 de zile, și
  locațiile blocate.
- **Configurația depozitului** (`/warehouse/layout`, „Configurație”; logica în
  `Logistics.Domain.Warehouse.Layout`): hala (dimensiunile, stâlpii), rafturile (felul, rândul, coloanele cu lățimile lor,
  nivelurile cu înălțimile lor, adâncimea, rotația, celulele fără locație, sarcina pe locație,
  pe rând sau pe nivel), zonele de pe podea,
  rampele (din ele, rampele de la Sosiri), echipamentele și **clasele de marfă** (nume, culoare,
  produsele după începutul codului sau după cod; un rând le preferă sau le primește doar pe ele).
  Măsurile sunt în mm; documentul are aceeași formă în server (`WarehouseLayout`) și în aplicația React
  (`web/src/warehouse/layout.ts`, întreg, cu valorile implicite puse: `normalizeLayout`). Din el ies **locațiile de raft**: rândul A cu 3 coloane și
  2 niveluri dă A-01-1 … A-03-2.
  - **Felurile de raft** (`web/src/warehouse/rack-types.ts`, `Rack.Types` în server), cu
    aceleași coduri de locații la toate:
    - **paletizare**: grinzi; nivelurile sunt grinzile;
    - **polițe**: pentru colete și marfă mică (cel mult 1,5 m adâncime, coloane de cel mult 3 m);
      nivelurile sunt polițele;
    - **stivuire la sol**: fără raft, locurile marcate pe podea; nivelurile sunt paleții unul
      peste altul, primul pe podea, cel mult 8;
    - **consolă**: pentru marfă lungă (țevi, profile, plăci), cu brațe de cel mult 2,5 m și stâlpi
      la cel mult 3 m; pe ambele părți e o pereche spate în spate.

    Felul se alege în editor (raftul primește măsurile lui, cu același număr de coloane și
    niveluri) și în generatorul de rânduri. Se vede pe plan, în 3D (desenul și ce e pe locații:
    paleți, colete, pachete lungi), pe harta din Locații („Polițe · 9 coloane · 6 niveluri”) și
    pe etichete („locul 01” la stivuirea la sol).
  - **Ciorna și publicarea:** ciorna se salvează oricând are structura bună (coduri, mărimi,
    rânduri unice, clase existente); are o revizie, iar o salvare peste una veche e refuzată cu
    409. Publicarea cere și așezarea (rafturile în hală, nu unul peste altul, nu peste stâlpi sau
    peste zonele care rămân libere, cu culoarul liber în față: `minAisle`, implicit 2,5 m; rampele
    pe pereți, nu una peste alta). Ea face locațiile noi și le scoate pe cele care nu mai sunt în
    configurație, doar goale: o locație scoasă cu marfă oprește publicarea, cu lista mărfii.
    Locațiile care rămân își păstrează blocarea. Fiecare publicare e o versiune (păstrate toate,
    oricare se poate pune înapoi în ciornă) și intră în istoric.
  - **Pornirea:** fără nicio configurație, ciorna e făcută din locațiile de acum (un raft pe rând,
    perechi spate în spate, rampele 1–4): publicată așa, nu schimbă nicio locație.
  - Configurația o citește oricine și o schimbă doar administratorul.
  - **Editorul** (`web/src/warehouse/layout-page.tsx`, din `GET /api/warehouse/layout`): planul văzut de sus
    (`layout-plan.ts`, SVG în mm) sau 3D (`layout-scene.tsx`, încărcat doar la cerere), și alături proprietățile
    elementului ales (`layout-inspector.tsx`), în metri; un câmp schimbă documentul la ieșire sau la Enter
    (`layout-fields.ts`). Starea (documentul cu anularea și refacerea, alegerea, ce s-a copiat) e în
    `layout-editor.ts`, iar schimbările documentului, ca funcții pure, în `layout-edit.ts`.
    - Pe plan: clic alege (Shift: încă unul), tragerea mută ce e ales, cu fixare la 10 cm și la
      marginile apropiate (cel mult 30 cm, doar pe axa mutată; Alt: fără), rotița face zoom,
      tragerea pe fundal mută planul. Fața fiecărui raft (spre culoar) e linia portocalie; la
      raftul ales se vede și culoarul cerut.
    - Tastatura: Ctrl+C / Ctrl+V (copiază și lipește la cursor), Ctrl+Z / Ctrl+Y (sau Ctrl+Shift+Z), Delete,
      R (Shift+R: invers), săgețile cu 10 cm (Shift: 1 m), Escape.
    - Raftul: rândul, clasa de marfă, poziția, fața (nord, vest, sud, est), unde e coloana 01,
      adâncimea, înălțimea, coloanele și nivelurile (toate odată sau una câte una, cu clasa
      nivelului), celulele fără locație (o grilă de apăsat); rotit (păstrează mijlocul), duplicat,
      perechea spate în spate.
    - **Generatorul de rânduri**: N rânduri × M coloane, de la un colț, de-a lungul halei sau
      de-a latul ei, perechi spate în spate sau câte unul, cu culoarul în față și, dacă vrei,
      culoarele marcate pe podea (`layout-dialogs.tsx`; câmpurile, cu limitele regulilor: `rowsSchema`).
    - Regulile se verifică pe loc (`web/src/warehouse/layout-rules.ts`, aceleași mesaje ca în
      server): ce le încalcă e roșu pe plan, iar lista „De rezolvat înainte de publicare” duce la
      element. Ciorna se salvează singură, după o pauză în schimbări (`layout-save.ts`), dacă structura e
      bună; peste una salvată între timp de altcineva, salvarea se oprește și pagina spune să fie încărcată
      din nou. Cu schimbări nesalvate, plecarea de pe pagină cere confirmare. Ciorna salvată are valorile
      implicite scrise (de exemplu distanța dintre stâlpi).
    - „Publică” arată întâi ce se schimbă la locații (noi, scoase, care au marfă); „Versiuni” pune
      o versiune veche înapoi în ciornă; „Export” și „Import” sunt documentul JSON.
    - `?row=C` alege rândul C; `?view=3d` deschide vederea 3D.
- **Mai mulți oameni deodată:** fiecare pas ține pe loc stocul produselor lui până salvează,
  deci două liste făcute deodată nu primesc aceeași marfă, iar aceeași marfă nu se depozitează
  de două ori. Stocul nu iese niciodată negativ (aplicația refuză, iar baza are regula
  `CK_stock_quantity_positive`). O listă de culegere are o versiune: o culegere sau o completare
  peste o listă schimbată între timp (dublu clic, două tablete, o pagină veche) e refuzată cu
  409 și pagina se încarcă din nou. Culegerea trimite versiunea pe care a văzut-o pagina,
  pentru că pozițiile cantităților sunt ale ei. Depozitarea ține pe loc și raftul pe care pune
  marfa, iar publicarea configurației locațiile pe care le scoate: o locație nu dispare cu marfă
  pusă pe ea între timp.
- **Scena 3D a depozitului** (`web/src/three/warehouse/`): desenul configurației, în stil CAD —
  hala, zonele, rafturile, rampele, echipamentele și stocul. Paginile folosesc doar `view.ts`
  (scena) și `pick-sim.ts` (simularea culegerii); piesele sunt pe grupuri: `core/` (geometriile și
  materialele refolosite, culorile, suprafețele reale cu texturile lor), `hall/` (hala, podeaua cu zonele,
  rampele), `racks/` (câte un modul pe fel de raft: `pallet.ts`, `shelf.ts`, `floor.ts`,
  `cantilever.ts`, și `racks.ts`, care le desenează pe toate în loturi), `equipment/` (registrul din `registry.ts`: banda cu scanner, stația de
  încărcare, AGV-ul; camionul de la rampă îl pune pagina, cu `showTruck`), `stock/` (stocul și
  scoaterea lui în evidență) și `navigation/` (camera, zborul, plimbarea). Configurația pe care o
  desenează e în `web/src/warehouse/layout.ts`, fără three.js, ca regulile (`layout-rules.ts`), schimbările din
  editor (`layout-edit.ts`) și traseul de culegere (`pick-route.ts`); le folosesc și testele. Stocul pe
  locații (pe fiecare locație ocupată, ce încape după felul raftului, cu dunga în culoarea clasei de marfă; cele blocate,
  roșii). Pe paletizare și la sol, marfa stă pe paleți EUR (`PALLET` din `layout.ts`: 0,8 × 1,2 m,
  cu scândurile, traversele, calupurile și tălpile), câte unul la 0,9 m din lățimea coloanei, ca
  la capacitatea locației. Rafturile sunt desenate în loturi (`racks/racks.ts`, BatchedMesh): câte o piesă pe
  material pentru tot depozitul, cu câte o instanță pe raft, iar fiecare formă de raft (felul, coloanele, nivelurile,
  adâncimea, înălțimea) se construiește o singură dată; rafturile cer câteva apeluri de desenare, oricâte rânduri ar
  fi. Ce se vede se hotărăște o dată pe cadru, chiar înaintea desenului (`onDraw` din `viewport.ts`), pe celule de
  32 m: celulele din afara cadrului nu se desenează, iar de departe lipsesc piesele mai subțiri de 6 cm
  (contravântuirile, tijele), de unde ar avea sub un pixel. Rândul ales se desenează separat, întreg, peste restul
  estompat. Celelalte piese statice sunt unite, iar stocul e desenat cu instanțe, tot cu câteva apeluri de desenare
  pentru tot depozitul (mai jos, „Cât se desenează”). Un clic alege locația sau, pe plăcuța de sus a unui rând, rândul
  (`onSelect`; `select` o scoate în evidență, `selectRack` aduce rândul în față). După scenă vin efectele pe
  tot ecranul (`render/effects.ts`): ocluzia ambientală, din adâncimea scenei deja desenate, și
  contururile CAD (`render/edges.ts`), calculate pe placa video din normalele și adâncimea a ce e
  opac (cât de tare e conturul o spune materialul, `userData.edges`: hala are linii mai șterse), apoi
  tone mapping-ul, pe toată imaginea; fundalul are în `palette.ts` culoarea care iese pe ecran exact
  `#f1f5f9` (o verifică testele). Fără ceață: depozitul se vede întreg de oricât de departe. Ce
  e pe jos (terenul, placa, zonele, urmele de roți, marcajele, plăcuțele) se desenează în straturi,
  de jos în sus (`FLOOR` din `core/kit.ts`), nu după milimetrii dintre ele: de departe, placa video
  nu-i mai deosebește, iar două marcaje suprapuse s-ar „bate” pixel cu pixel. Tot pe placa video:
  caroiajul terenului (`hall/floor.ts`, doar în editor, unde se așază lucrurile; din coordonatele
  lumii, estompat în depărtare și spre margine) și plutirea săgeților căutării; harta de căldură e un
  singur obiect, cu culoarea fiecărui raft. Textul (plăcuțele rândurilor, ale rampelor și zonelor,
  etichetele de pe grinzi, opririle simulării) e desenat din forma literelor (`core/text.ts`, cu
  troika-three-text), clar de aproape și din unghi, cu fonturile IBM Plex ale aplicației
  (`three/warehouse/fonts/`, licența OFL): nimic de pe alte servere. Pe tablete și telefoane
  (ecranul tactil e dispozitivul principal) desenul e la calitate redusă (`render/quality.ts`): un
  pixel pe pixel CSS, fără ocluzia ambientală și cu umbre mai mici; contururile rămân. Stratul
  „Texturi” (`setLayers({ textures: true })`) face desenul realist: fiecare piesă e din suprafața ei
  (`core/surfaces.ts`: beton sigilat, vopsea în câmp electrostatic, panouri sandwich, tablă cutată,
  beton prefabricat, aluminiu, carton ondulat, etichete de expediere tipărite, lemn de palet și
  așchii presate, tablă striată, cauciuc, plastic), din fotografii CC0 de pe
  ambientCG și Poly Haven (`web/src/three/warehouse/textures/`, sursa fiecăreia e în catalog), calibrate la
  albedo-ul și rugozitatea materialului real; se descarcă la prima pornire a stratului (1,4 MB).
  Hărțile se refac din surse cu `python3 scripts/textures/build.py` (numpy și Pillow, din
  `scripts/textures/requirements.txt`; `--check` le reface în altă parte și le compară cu cele din
  repo).
  Textura se așază în metri, pe placa video (`core/surface-material.ts`), și pe piesele unite și pe
  instanțe; fiecare cutie și fiecare palet ia altă porțiune a ei. Cu stratul pornit, contururile CAD
  se opresc, iar reflexiile și lumina difuză vin dintr-un mediu generat de three.js
  (`render/environment.ts`), fără fișiere descărcate. Pagina de probă (`web/dev/depozit-3d.html`, cu depozitul demo
  din `web/src/dev/demo-layout.ts`): în `web/`, `npm run dev`, apoi `http://localhost:5174/dev/depozit-3d.html` (nu
  intră în build; din adresă:
  `?view=dock`, `&heat=1`, `&textures=1`, `&grid=1` (caroiajul editorului), `&q=C-`, `&click=x,y`; `?types=1`: un depozit mic cu toate felurile de raft;
  `?walk=C-03-2`: plimbarea, în fața locației; `&seed=7`: același stoc la fiecare încărcare, pentru
  capturi de comparat; `&quality=low`: calitatea tabletelor). Pentru măsurat desenul la scară:
  `?racks=3000&boxes=3000&perf=1&spin=1`, un depozit generat (`scaleLayout`: rânduri de 6 coloane × 4
  niveluri, spate în spate, cu culoarele marcate) cu atâtea locații cu marfă, camera rotindu-se
  încontinuu și contorul cu timpul de construcție și memoria; pe alt calculator din rețea (de exemplu
  unul cu placă video integrată), `npm run dev -- --host` și adresa din rețea pe care o scrie Vite.

## Încărcare

Legătura dintre Depozit și Transport (logica în `Logistics.Domain.Loading`). Planul confirmat seara pleacă a doua zi dimineață.

- **Încărcare** (`/warehouse/loading`, în aplicația React, din `GET /api/loads`; implicit ultimul plan confirmat, `?date=` pentru altă
  zi): câte o încărcătură pentru fiecare mașină din flotă și pentru fiecare transportator din
  plan, cu comenzile, coletele și starea culegerii fiecărei comenzi.
- **Ordinea încărcării:** la mașini, ultima oprire intră prima, ca prima livrare să fie la ușă
  (Ordine indică poziția la încărcare, iar Oprirea indică locul pe traseu).
- **Stările:** fiecare încărcătură arată câte comenzi mai sunt de cules, dacă este gata de
  încărcare sau cine a confirmat-o și când. Lipsurile apar în rezumatul încărcăturii și lângă
  comanda afectată. „Confirmă încărcarea” devine disponibil după culegerea comenzilor cu
  produse din depozit. Marfa culeasă iese atunci din stoc, iar încărcarea intră în istoric.
  Totul sau nimic: dacă un pas nu se poate face, nicio comandă a mașinii nu iese din stoc.
- **Încărcarea 3D** (`/warehouse/loading/{mașina}`, în aplicația React: `web/src/warehouse/load-3d-page.tsx`, cu
  aceeași `?date=`; butonul „Încărcare 3D” de pe fiecare mașină): în stânga mașinile planului, cu
  starea și volumul (pe ecran îngust, alese din listă); în mijloc duba (`web/src/three/van.ts`,
  `load-view.ts`), cu coletele așezate în browser (`web/src/load-plans/packing.ts`, ca la Simulări
  încărcare) în ordinea încărcării, iar din fiecare comandă întâi cele mari, în culoarea opririi lor;
  în dreapta opririle, în ordinea încărcării sau a livrării, cu starea culegerii, și „Confirmă
  încărcarea”. O oprire aleasă își scoate coletele în evidență. Pagina se citește din
  `GET /api/loads/vehicles/{mașina}?date=`: numărul mașinii, încărcăturile planului (ca în
  `/api/loads`, cu volumul ocupat) și duba de desenat (spațiul de încărcare, firma, coletele
  comenzilor în ordinea încărcării), dintr-o singură citire. Fără încărcătură în plan sau fără
  mașina în flotă (deci fără dimensiunile ei), duba lipsește; o mașină care nu e nici în flotă, nici
  în plan e 404. Planul e confirmat, deci coletele care nu încap în așezarea
  calculată doar se arată sub dubă: se lămuresc la rampă, nu se mai mută din Planificare.
- Din Curse și Planificare, „Încărcare 3D” apare după confirmarea planului. Căutarea unui număr
  auto duce în Curse (`/trips?v=`), cu mașina aleasă.

## Panoul principal

Pagina de pornire (`/`), din Planificare. Sus, pe un rând, indicatorii zilei: etapa
zilei, comenzile din planul de azi, comenzile fără transport și starea planului. Dedesubt stau
widgeturile: De rezolvat, Pe metode de transport, Flota proprie și Pe zone.

- **Aranjarea** e aceeași pentru toată firma și o schimbă administratorul, pe ecrane late:
  „Aranjează panoul”, apoi trage un widget de titlu ca să-l muți și de colțul din dreapta jos ca
  să-i schimbi mărimea. Acțiunile stau într-o bară care plutește sus, pe mijloc, sub bara de
  navigare. Un widget se poate ascunde și adăuga înapoi („Adaugă widget”). „Aranjarea
  implicită” le pune pe toate la locul de la început. Nimic nu se schimbă până la „Salvează”.
- Grila are 12 coloane și rânduri de 40 px. Aplicația citește aranjarea din API și așază widgeturile cu CSS grid
  (`grid-area`), iar GridStack (`gridstack`) se încarcă doar la aranjare. Pe tabletă și
  telefon, widgeturile stau unul sub altul, de sus în jos și de la stânga la dreapta.
- Aranjarea se păstrează în tabela `settings`, în rândul `dashboard`. Toți utilizatorii o citesc
  prin `GET /api/dashboard`, iar administratorul o salvează prin `PUT /api/dashboard`. Fără rând,
  sau cu o aranjare care nu mai e validă, panoul are aranjarea
  implicită (`DashboardLayout.Default`).
- Un widget nou are nevoie de o intrare în `DashboardLayout.Kinds` și în `Default`, de conținutul
  lui în `web/src/planning/dashboard/dashboard-widgets.tsx` și de datele lui în `web/src/planning/dashboard/dashboard-data.ts`.

## De rezolvat

Ce trebuie făcut acum, din datele reale ale tuturor funcțiilor: triunghiul din bara de sus (cu
numărul celor critice și al celor de azi) și lista „De rezolvat” de pe panoul principal.
Fiecare rând duce la pagina unde se rezolvă.

| Gravitate | Ce înseamnă | De unde, azi |
|---|---|---|
| Critic | blochează ziua sau un client așteaptă | camioane întârziate, comenzi neplanificate și termenul de confirmare (în ultima oră înainte de termen și după), curse supraîncărcate, expedieri cu probleme |
| Atenție | de rezolvat azi | camioane care așteaptă la poartă, recepții cu diferențe nelămurite, liste de culegere care se pot completa din stoc, comenzi fără stoc destul, liste de culegere neculese de peste 3 ore, marfă în recepție de peste 2 ore, comenzi neplanificate (înainte de ultima oră), expedieri fără AWB din zilele trecute, expedieri fără veste de 3 zile |
| De urmărit | de știut | comenzi fără listă de culegere, expedieri întoarse în ultimele 3 zile, locații blocate |

- `GET /api/attention` dă lista și numărătorile; în aplicație o citește `web/src/shell/attention.tsx`
  (la un minut, cu fereastra vizibilă, la revenirea în fereastră și la deschiderea listei).
- Ce e de rezolvat vine din clase `IAttentionSource` (înregistrate în `AddWeb`), care întorc
  `AttentionItem` (cheie, gravitate, ce e, ce urmează, pagina). Sursele de azi:
  `ArrivalAttention`, `StockAttention`, `PlanAttention`, `ShipmentAttention`.

## Instalare

```sh
npm --prefix web ci && npm --prefix web run build  # aplicația React, în web/dist
dotnet publish src/Logistics.Web -c Release -o out
dotnet out/Logistics.Web.dll migrate             # după fiecare actualizare
dotnet out/Logistics.Web.dll                     # cu conexiunea la bază, certificatul, SSO și Logistics__Frontend
```

- Certificatul instalării, o dată, apoi păstrat (cu el se citesc cheile din bază):

  ```sh
  openssl req -x509 -newkey rsa:3072 -sha256 -days 3650 -nodes -subj "/CN=Logistics Data Protection" \
    -keyout dataprotection.key -out dataprotection.crt
  openssl pkcs12 -export -inkey dataprotection.key -in dataprotection.crt -out dataprotection.pfx
  ```

  `Logistics__DataProtection__CertificatePath` e calea la `dataprotection.pfx`, iar
  `Logistics__DataProtection__CertificatePassword` parola dată la export.
- Aplicația ascultă HTTP (Kestrel); HTTPS-ul îl face un proxy în față.
- Aplicația se înregistrează întâi în Microsoft Entra ID,
  apoi primește `Logistics__Sso__*` (vezi „Intrarea prin contul firmei”). Primul administrator e
  primul om căruia IT-ul îi dă rolul `admin`.
- `migrate` aplică migrările EF Core din `src/Logistics.Infrastructure/Data/Migrations` care nu
  s-au aplicat încă; o bază care lipsește o creează (dacă utilizatorul bazei are voie). O bază
  făcută de vechile scripturi SQL (DbUp, cu tabela `schemaversions`) e refuzată, neatinsă: pune
  aplicația pe o bază nouă, goală, și rulează `migrate` acolo.
- `/health/live` răspunde cât rulează aplicația; `/health/ready` și când baza de date răspunde.
- Urmărirea periodică a expedierilor rulează în aplicație. Cu mai multe instanțe, o lași pornită
  doar pe una (`Logistics__Shipping__TrackEveryMinutes=0` pe celelalte).

## Producție

Aplicația React e la **https://logistics.florentiu.me**, iar API-ul ASP.NET la **https://api-logistics.florentiu.me**,
amândouă în Dokploy, pe serverul firmei, ca două aplicații din același repo: `logistics` (API-ul, `Dockerfile`) și
`logistics-web` (aplicația React, `web/Dockerfile`). Buildul din `web/dist` conține aplicația și configurația cu
adresa API-ului (`web/public/config.json`).

Ce intră în `main` ajunge singur în producție:

1. push pe `main` (de obicei un merge de pull request) → CI-ul: compilarea, testele, aplicația React;
2. dacă au trecut toate, jobul `deploy` din CI cheamă webhook-ul din Dokploy al API-ului, apoi pe al aplicației
   React (secretele `DOKPLOY_DEPLOY_URL` și `DOKPLOY_WEB_DEPLOY_URL` din GitHub), dacă între timp n-a venit alt
   `main` (atunci o face verificarea lui). Dokploy face imaginile din ultimul `main`:
   - API-ul: containerul nou rulează `migrate` și pornește. Versiunea veche se oprește doar după ce cea nouă
     răspunde la `/health/live`; dacă nu pornește (migrate pică, aplicația crapă, lipsește o setare, certificatul
     sau furnizorul de identitate), rămâne cea veche;
   - aplicația React: `npm ci` (cu lockfile-ul) și build-ul, ca în CI, apoi nginx cu fișierele din `web/dist`
     (`web/nginx.conf`). Rutele le face aplicația, deci o adresă fără fișier primește `index.html`; fișierele din
     `/assets/` au hash-ul în nume și se țin în cache oricât, iar restul se reverifică la fiecare încărcare.
     Versiunea veche se oprește doar după ce nginx-ul nou răspunde.

Un `main` roșu nu ajunge în producție. Aplicațiile din Dokploy nu pornesc singure la push (declanșatorul e pe
„tag”), ca să nu ocolească testele; „Deploy” din Dokploy merge oricând, de mână, pe ultimul `main`.

- Imaginea API-ului: `Dockerfile` (`dotnet publish`, `aspnet:10.0`, portul 8080). Fără argumente
  pornește aplicația, cu argumente rulează doar comanda: `docker run -it --rm <imagine> migrate`.
- Imaginea aplicației React: `web/Dockerfile` (Node 22 pentru build, nginx fără root, portul 8080), cu contextul
  în rădăcina repo-ului, fiindcă clientul API-ului se face din `src/Logistics.Web/openapi.json`: în Dokploy,
  „Docker Context Path” e `.`. Local: `docker build -f web/Dockerfile -t logistics-web .`
- Baza: PostgreSQL 17 din Dokploy. Versiunea cu EF Core cere o bază nouă: pe cea făcută de
  scripturile SQL, `migrate` pică, iar versiunea veche rămâne pornită până când
  `ConnectionStrings__Logistics` arată spre o bază goală.
- Setările (`ConnectionStrings__Logistics`, `Logistics__DataProtection__CertificatePath`,
  `Logistics__DataProtection__CertificatePassword`, `Logistics__Sso__Authority`, `Logistics__Sso__ClientId`,
  `Logistics__Sso__ClientSecret`, `Logistics__Frontend`, `Logistics__Url`, `Logistics__Routing__OsrmUrl`) sunt în
  Environment-ul API-ului din Dokploy. `Logistics__Frontend=https://logistics.florentiu.me` stabilește
  originea permisă pentru cererile cu sesiune și destinația după autentificare; fără ea API-ul nu pornește.
  `Logistics__Url=https://api-logistics.florentiu.me` este adresa API-ului. Fișierul `.pfx` e montat în
  container. Serverul de rutare e compose-ul `osrm` din Dokploy, cu adresa în `Logistics__Routing__OsrmUrl`.
- Intrarea prin contul firmei se întoarce la API: în Entra ID, Redirect URI-urile
  `https://api-logistics.florentiu.me/signin-oidc` și `…/signout-callback-oidc` (vezi „Intrarea prin contul
  firmei”).

## Arhitectura

Trei proiecte, fiecare cu câte un folder pe funcție (`Orders/`, `Planning/`, `Warehouse/` ...):

```
 Logistics.Web ──────────────── pornirea (Program.cs), controllerele API, căutarea, „De rezolvat”,
    │          │                intrarea în cont și comenzile din terminal
    │          ▼
    │   Logistics.Infrastructure ─ EF Core (tabelele, repository-urile, interogările, migrările),
    │          │                   integrările (Innoship, OSRM), cheile, tabelele conturilor
    ▼          ▼
 Logistics.Domain ───────────── logica: regulile, serviciile și interfețele prin care vorbește cu
                                baza și cu exteriorul
```

- **Logica nu știe de web și nici de bază.** `Logistics.Domain` nu le are ca referințe, deci nu
  le poate folosi; folosește .NET și `Microsoft.Extensions.*`. Cu baza și cu exteriorul vorbește
  prin interfețele ei: repository-urile (`IOrderRepository` ...), interogările paginilor
  (`IOrderSearch`, `IShipmentSearch`, `IShipmentAlerts`, `IHistorySearch`, `IArrivalSearch`), integrările
  (`ICarrierGateway`, `IRoadNetwork`), unitatea de lucru (`IUnitOfWork`), secretele (`ISecrets`).
  Le implementează `Logistics.Infrastructure`.
- **Web-ul nu atinge baza.** Infrastructura e `internal`: web-ul o vede doar prin
  `AddInfrastructure()`, migrările (`Migrator`) și conturile (`UserAccounts`: contul din sesiune
  și contul unei identități de la furnizor). Ce citește o pagină din bază vine printr-o interfață
  din logică.
- **Legăturile din DI**, chemate din `Program.cs`: `AddDomain()` (serviciile logicii),
  `AddInfrastructure()` (implementările), `AddWeb()` (căutarea, „De rezolvat”, adresele).
- **Cine află de un pas** fără ca logica să știe cine ascultă: `IReceiptObserver` (la recepția
  unei sosiri, marfa intră în stoc) și `IPlanObserver` (la confirmarea planului, expedierile).
- „Acum” vine din `TimeProvider`, iar setările din configurare, nu din `Environment`
  (`ArchitectureTest`).

### Convenții

- **În logică se lucrează cu obiecte.** Repository-urile primesc și dau obiecte (`Order`,
  `Vehicle`, `PlannedOrder`, `OrderTransport` ...), iar momentele ca `DateTimeOffset` cu ora
  României. Transformarea în rânduri și înapoi o face infrastructura.
- **Baza prin EF Core, fără SQL.** Interogările sunt LINQ, tabelele sunt clase mapate, iar schema
  o fac migrările EF Core; serverul e numit doar în `DatabaseServer` (acum PostgreSQL). Pentru alt
  server: furnizorul lui acolo și migrările lui, generate din nou cu `dotnet ef`. Căutarea în text
  (fără să conteze literele mari) trece prin `TextSearch`: `ToUpper()` și `Contains()` sunt
  singurele forme traduse pe orice server.
- **JSON există doar la margini.** Documentele tipizate (`SettingsDocument`, `Package`, `OrderLine`,
  răspunsurile Innoship și OSRM) folosesc System.Text.Json. Forma din API a vehiculului și a
  planului zilnic este definită în web, în `Planning/VehicleResponse` și `Planning/DayPlanResponse`,
  iar cea a încărcării 3D în `Loading/LoadSceneResponse`.
- **Planul, odată făcut, doar se citește.** Tot ce ajunge din `DayPlan` e imuabil (`record` cu
  `init`, liste copiate), iar `PlanIsReadOnlyTest` verifică asta. Doar `Assignment` și `Route`
  se schimbă, în `Planner`, cât se face planul, apoi devin `PlannedOrder` și `Trip`.
- **Foaia unui colet** e un obiect cu blocuri tipizate. O foaie corectată e o foaie nouă
  (`label.With(...)`), iar `LabelField` spune ce câmpuri se pot corecta. API-ul dă foile ca date
  (`ParcelSheet`, cu codul QR ca SVG), iar aplicația le desenează și le tipărește. Codul QR duce la pagina
  coletului din aplicație (`AppPages`, din `Logistics__Frontend`); adresele API-ului, ca webhook-ul
  Innoship, le face `ApiUrls`.
- „Acum” vine din `TimeProvider`, niciodată din `DateTime.Now`. Așa planul unei zile se poate
  calcula și testa la orice oră.
- **Un caz de utilizare care scrie se salvează tot sau deloc,** chiar și peste funcții. Serviciul
  își pune pașii în `IUnitOfWork.RunAsync` (o culegere: mișcările de stoc, lista și istoricul).
  Granița o pune serviciul, nu controllerul și nici repository-ul: el știe ce înseamnă cazul de
  utilizare. Repository-urile nu știu de unitate, iar observatorii (`IReceiptObserver`) rulează
  în unitatea celui care îi anunță. Un pas pe mai multe obiecte deodată („toate listele”) e câte
  o unitate pe obiect, ca unul care nu se poate face să nu le oprească pe celelalte. Altfel e
  când obiectele țin unul de altul: încărcarea unei mașini e o singură unitate, pentru că marfa
  nu pleacă doar pentru o parte din comenzi.
  Fiecare cerere are un context EF Core (`LogisticsDbContext`, scoped), pe care lucrează toate
  repository-urile ei; unitatea e tranzacția lui, iar una dintr-o unitate e un savepoint. Operațiile
  pe bază dintr-o cerere merg una după alta, nu în paralel (un context nu le poate face deodată).
  `UnitOfWorkTest` și
  `AllOrNothingTest` (în `Logistics.Web.Tests`) o verifică pe baza de test.
- **Mai mulți oameni deodată.** Un pas care mută sau alocă stoc ține întâi pe loc produsele lui
  (`IWarehouseRepository.LockAsync`, o dată, la începutul unității: câte o blocare cu nume pe
  produs, un rând din tabela `locks` ținut de bază până la sfârșitul tranzacției; cât stă o
  cerere la rând se vede în activitatea „Hold” a sursei `Logistics.Database`), apoi verifică:
  ce a citit
  rămâne adevărat până salvează. Un obiect pe care îl pot schimba doi oameni deodată are o
  versiune (`Pick.Version`, `Shipment.Version`): salvarea peste o versiune veche aruncă
  `ConcurrentChangeException`, aplicația răspunde 409 (`ConcurrentChangeFilter`), iar pasul se
  reia pe ce e acum. Nu e o `DomainException`: pasul e corect, doar că pe date vechi.
  `StockConcurrencyTest` pornește pași deodată pe baza de test, în ordinea hotărâtă de test.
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

### Aplicația React

- Routerul React alege pagina afișată, inclusiv „Nu am găsit pagina”. Vite servește aplicația în
  dezvoltare și scrie fișierele statice de producție în `web/dist`.
- **Contractul:** ASP.NET descrie API-ul în `src/Logistics.Web/openapi.json` (verificat de
  `OpenApiTest`). Din el, orval face `web/src/api/generated.ts`: tipurile, câte o funcție pe adresă și,
  pentru React Query, cheile, opțiunile și hook-urile. Fișierele de descărcat (eticheta unei expedieri,
  CSV-ul produselor) nu sunt în contract, ci simple linkuri. O schemă poartă numele tipului din C#, deci
  fiecare tip public din `Logistics.Web` are un nume al lui (`ShipmentResolveRequest`,
  `ArrivalResolveRequest`; tot `OpenApiTest` verifică).
- **Cererile** trec prin `web/src/api/http.ts` și includ cookie-ul sesiunii. API-ul verifică originea
  la schimbările făcute cu sesiunea. O eroare devine `ApiError` cu mesajul serverului. La 401,
  browserul merge la login.
- **Datele de pe server** stau în React Query. Ruta unei pagini le încarcă înainte de a o arăta
  (`ensureQueryData` în `loader`), iar pagina le citește cu hook-ul ei. „De rezolvat” și bara de status
  se citesc din nou singure (`refetchInterval`), cât fereastra e vizibilă.
  O cerere la care serverul a răspuns cu o eroare nu se repetă; una fără răspuns se mai încearcă de trei ori.
- **Pașii** (un AWB, o stare nouă …) pleacă dintr-o fereastră (`web/src/ui/action-dialog.tsx`), care arată
  refuzul serverului în ea; câmpurile ei (React Hook Form, cu schema zod a pasului) se verifică întâi, iar
  pasul primește valorile verificate. Sau pleacă direct dintr-un buton (`web/src/ui/step-button.tsx`: „A plecat”,
  „Încărcată” …); rezultatul apare ca mesaj scurt, jos (`web/src/ui/toast.ts`). După orice pas, datele de
  pe ecran se citesc din nou.
- **Tabelele listelor** (Istoric, Mișcări, Comenzi, Expedieri, Sosiri, Neconformități, Stoc, Produse,
  Depozitare, Culegere, Inventar, Încărcare): pagina își definește coloanele (TanStack Table), iar
  `web/src/ui/data-table.tsx` face din ele tabelul. Paginile și filtrele rămân pe server.
- **Filtrele din adresă** (ziua, căutarea, pagina …) le citește ruta, cu o schemă zod în `validateSearch`,
  din câmpurile din `web/src/ui/search.ts`. O valoare greșită (o zi care nu există, prima pagină) e ca
  lipsă, nu o eroare, iar după login se merge doar la o cale din aplicație.
- **Formularele** (Setări, Recepția, numărarea din Inventar, ferestrele pașilor) folosesc React Hook Form, cu o schemă zod. Schema verifică pe loc
  regulile fiecărui câmp, cu mesajele serverului (obligatoriu, număr pozitiv, cel mult 3 zecimale, ora,
  lungimea). Regulile care leagă câmpuri între ele sau cer date de pe server le verifică doar serverul, la
  salvare. Erorile lui pe câmpuri (422, `errors` din ProblemDetails) ajung pe câmpuri cu `setError`, iar
  `carriers[0].name` devine `carriers.0.name`. Un refuz fără câmp apare ca mesaj scurt sau, într-o fereastră, în ea.
  Salvarea trece printr-o mutație React Query: la 401 duce la login, iar după ea datele se citesc din nou.
  Serverul rămâne cel care decide.

### Ce e încă provizoriu

- Nu știm încă ce produs e în fiecare colet. Pe foaie, câmpul „Conținut” rămâne gol și se scrie
  de mână sau se completează din aplicație, până vin datele din ERP.
- Listele paginate (Comenzi, Expedieri, Istoric) și căutarea aplicației sunt interogări de
  afișare: în logică e doar interfața lor (`IOrderSearch` ...), interogarea LINQ e în
  infrastructură. Nu au variantă în memorie: le verifică testele prin HTTP, pe baza de test.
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

## Structura

```
Logistics.slnx                   soluția
global.json                      SDK-ul .NET (10.0.4xx) și motorul de teste
Directory.Build.props            setările comune: net10.0, nullable, avertismente = erori
Directory.Packages.props         versiunile pachetelor NuGet, într-un singur loc
.config/dotnet-tools.json        dotnet ef (migrările), cu dotnet tool restore
src/Logistics.Domain/            logica, pe funcții (Orders/, Planning/, Warehouse/ ...), plus
                                 Shared/ (ceasul, unitatea de lucru, formatele) și Geo/
src/Logistics.Infrastructure/    Data/ (baza: contextul EF Core, unitatea de lucru, serverul,
                                 Migrations/), un folder pe funcție (tabelele, repository-urile,
                                 interogările), Innoship/, Routing/ (OSRM),
                                 Http/, Keys/ (cheile și secretele), Accounts/ (tabelele conturilor)
src/Logistics.Web/               Program.cs, controllerele API pe funcții, Accounts/ (intrarea și
                                 sesiunea), Search/, Attention/, Http/, Commands/ (terminal)
web/                             aplicația React: Vite, TanStack Router, React Query, orval
                                 (clientul API-ului din openapi.json), build în web/dist
tests/Logistics.Testing/         ce folosesc toate testele: instantaneele, datele fixe, ceasul,
                                 logica în memorie
tests/Logistics.Domain.Tests/    testele logicii și ale integrărilor, în memorie
tests/Logistics.Web.Tests/       testele aplicației, pe baza de test (PostgreSQL)
tests/Support/                   datele fixe (fixtures/) și instantaneele (snapshots/)
```

## Teste

```sh
dotnet build          # cu analizoarele: avertismentele sunt erori
dotnet test           # logica în memorie și aplicația pe PostgreSQL (baza logistics_dotnet_test
                      # din docker-compose, sau alta în LOGISTICS_TEST_DATABASE)
npm test              # sursele pentru portare (tests/js, node --test)
npm --prefix web run lint && npm --prefix web run build   # aplicația React: lint, tipuri, build
```

- **CI** (`.github/workflows/ci.yml`) compilează API-ul și aplicația React și rulează testele .NET pe
  PostgreSQL 17 și testele JS doar la push pe `main`, apoi publică API-ul și aplicația React prin Dokploy.
  Pe celelalte ramuri și în pull request-uri, verificările se rulează local.
- `tests/js`: ce face interfața fără browser (Node, `node --test`): locațiile din configurație,
  regulile ei (aceleași mesaje ca în server, pe aceleași cazuri ca testele C#, plus depozitul demo
  din `tests/Support/fixtures/warehouse-layout.json`) și schimbările din editor; așezarea mărfii, editorul
  simulărilor și scena lor 3D; Locațiile în 3D și traseul de culegere; schemele formularelor și filtrele din adresă ale aplicației React. Modulele din
  `web/` se importă direct (`.ts`), cu three.js din `web/node_modules`, ca să fie același cu al lor.
- Testele .NET folosesc date fixe: 3 dube și comenzile din 12–18.11.2026, în
  `tests/Support/fixtures/`, cu ceasul oprit la 18.11.2026, 17:00. Sunt doar pentru teste,
  aplicația nu le încarcă niciodată.
- `tests/Logistics.Domain.Tests`: logica și integrările (Innoship, OSRM, cu server simulat), în
  memorie (`Unit`, cu `ArchitectureTest`), și testele cu instantanee (`Snapshots`), care compară rezultatul întreg, ca JSON, cu
  `tests/Support/snapshots/{nume}.json`. La o diferență, testul spune primul rând diferit și
  scrie rezultatul în `{nume}.received.json` (ignorat de git). După o schimbare voită:
  `LOGISTICS_UPDATE_SNAPSHOTS=1 dotnet test`, apoi diferența se citește în git.
- `tests/Logistics.Web.Tests`: aplicația pe baza de test, făcută din nou cu migrările la pornire.
  Testele pregătesc și citesc rândurile prin EF Core (`TestDatabase`), fără SQL, și nu presupun
  id-urile (după golirea tabelelor nu mai pornesc de la 1). `Integration` verifică repository-urile și
  unitatea de lucru (o cădere a bazei la ultimul pas nu lasă nimic pe jumătate), `Feature` face
  cereri HTTP pe aplicația pornită în memorie, inclusiv pentru instantaneele API-ului planului zilnic.
  `Snapshots` are instantaneele citite din tabele (rutarea are același instantaneu ca în testele logicii).
- `tests/Logistics.Testing`: ce folosesc amândouă (datele fixe, ceasul, logica în memorie,
  instantaneele).
