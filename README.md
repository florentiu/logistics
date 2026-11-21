# Logistics

Platformă pentru depozitul și transportul unei firme: sosirile de marfă, stocul pe locații,
culegerea, comenzile zilei, planificarea pe trasee (flota proprie, platformă de curierat,
curier), cursele pe hartă, încărcarea dubelor în 3D, foile pentru colete și expedierile prin
transportatori.

- **O instalare e a unei singure firme**, cu o singură bază de date PostgreSQL.
- **Nucleul** e în [`src/Logistics.Core`](src/Logistics.Core/README.md) (namespace `Logistics.`): C# simplu,
  fără framework.
- **Aplicația** e ASP.NET Core (.NET 10) în `src/Logistics.Web`: pagini Razor, API JSON, conturi cu
  ASP.NET Identity (cu parolă sau prin contul firmei, OpenID Connect), baza prin Dapper și Npgsql.
- **Interfața** e în `src/Logistics.Web/Assets` (Vite, Bootstrap, Leaflet, three.js).

## Pornire locală

```sh
docker compose up -d postgres                     # PostgreSQL 17 pe 127.0.0.1:5434, cu baza logistics (parola: logistics-local)
npm install && npm run build                      # interfața
export ASPNETCORE_ENVIRONMENT=Development         # setările din appsettings.Development.json
dotnet run --project src/Logistics.Web -- migrate
dotnet run --project src/Logistics.Web -- users create email@firma.ro --name "Nume Prenume" --role admin   # cere parola
dotnet run --project src/Logistics.Web            # http://localhost:5000
```

- Instalarea pornește fără comenzi și fără flotă: ele vin din ERP. Nu există date demo.
- Distanțele reale vin de la serverul de rutare: `npm run routing:setup`, apoi
  `docker compose up -d osrm`. Fără el, distanțele sunt estimate.
- Numele, CUI-ul și adresa firmei se completează în Setări: apar pe foile coletelor.
- Paginile iau interfața din `npm run build`. Cât lucrezi la ea, cu reîncărcare la fiecare
  schimbare din `Assets/`: `npm run dev` (serverul Vite, pe portul 5173) și aplicația pornită cu
  `Vite__DevServer=http://localhost:5173 dotnet run --project src/Logistics.Web`. Pentru view-urile
  Razor și codul C#: `dotnet watch --project src/Logistics.Web`.
- În Development, cheile Data Protection pot sta necriptate în bază (fără certificat); oriunde
  altundeva aplicația nu pornește fără certificat (vezi Instalare). Comenzile care nu folosesc
  cheile (`migrate`, `users create`) merg și fără el.
- Intrarea prin contul firmei, local, cu Keycloak (realm-ul `logistics` din `docker/keycloak`):

  ```sh
  docker compose up -d keycloak                     # http://localhost:8180, consola: admin / logistics-local
  Logistics__Sso__Authority=http://localhost:8180/realms/logistics Logistics__Sso__ClientId=logistics \
    Logistics__Sso__ClientSecret=logistics-local-secret dotnet run --project src/Logistics.Web
  ```

  Conturile de încercare (parola `logistics-local`): `admin@example.com` (admin),
  `dispecer@example.com` (dispecer) și `fara-rol@example.com` (fără rol: nu intră). Keycloak
  trimite înapoi doar la `http://localhost:5000`; pentru alt port, adaugă-l în clientul `logistics`.

## Configurare

| Setare (variabilă) | Ce e |
|---|---|
| `ConnectionStrings__Logistics` | baza PostgreSQL (obligatoriu) |
| `Logistics__DataProtection__CertificatePath`, `Logistics__DataProtection__CertificatePassword` | certificatul instalării (`.pfx` cu cheie RSA; obligatoriu în afara Development). Criptează cheile Data Protection din bază, cu care se protejează cookie-urile și cheile API; cu alt certificat toată lumea iese din cont, iar cheile API se pun din nou în Setări |
| `Logistics__Sso__Authority`, `Logistics__Sso__ClientId`, `Logistics__Sso__ClientSecret` | intrarea prin contul firmei (vezi „Intrarea prin contul firmei”): emitentul OpenID Connect (`https`; `http` doar în Development), aplicația înregistrată la furnizor și secretul ei. Toate trei sau niciuna: pe jumătate, aplicația nu pornește |
| `Logistics__Sso__RoleClaim` | claim-ul cu rolurile din ID token (implicit `roles`, ca la Entra ID) |
| `Logistics__Sso__PasswordLogin` | `true` doar în caz de urgență: lângă contul firmei, și intrarea cu emailul și parola |
| `ASPNETCORE_ENVIRONMENT` | `Development` local: excepțiile întregi în pagină și interfața de la serverul Vite; altfel (implicit `Production`) pagina „Ceva n-a mers” |
| `Vite__DevServer` | adresa serverului Vite (`npm run dev`), doar cât lucrezi la interfață; fără ea: interfața din `npm run build` |
| `Logistics__Routing__OsrmUrl` | serverul de rutare (implicit `http://localhost:5050`) |
| `Logistics__Url` | adresa aplicației, pentru linkuri făcute fără o cerere (din consolă) |
| `Logistics__StoragePath` | unde stau fișierele aplicației (logo-ul); implicit `storage/` lângă aplicație |
| `Logistics__Shipping__TrackEveryMinutes` | la câte minute se întreabă transportatorii de stări (implicit 15; 0 oprește, de pildă pe a doua instanță) |
| `Logistics__Innoship__ApiUrl`, `Logistics__Innoship__QueryUrl` | adresele Innoship (implicit cele de producție) |
| `Logistics__Version` | versiunea din bara de status |

Local, valorile sunt în `src/Logistics.Web/appsettings.Development.json`.

## Ora

Aplicația merge pe ora României (`Europe/Bucharest`, `RomanianClock`): comenzile din ERP, ora
limită, termenul planificării, programările la rampe și orele din istoric sunt ora locală. În
bază, orele sunt momente (`timestamptz`, păstrate în UTC) și se citesc înapoi în ora României
(`DbMapping`); zilele (ziua unui plan, a unei încărcări) sunt `date`. Ce vine din afară fără
fus, de pildă comenzile din ERP, e ora României; ce vine cu fus (stările de la transportatori,
în UTC) se trece în ora aceasta la primire. Spre browser, orele pleacă cu decalajul zilei
(+02:00 iarna, +03:00 vara). Testul: `TimeZoneTest`.

## Istoric

Pagina **Istoric** (`/history`) arată, pe zile, cine a făcut ce și la ce oră:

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

## Module

Platforma e făcută din module (`src/Logistics.Web/Modules/<Nume>`). Fiecare declară într-o clasă
(`<Nume>Module`, care extinde `Module`) tot ce ține de el: legăturile cu nucleul (`Register`),
paginile din navigare (`Menu`), ce se poate căuta în el (`Search`), ce e de rezolvat în el
(`Attention`), permisiunile, pagina principală (`Home`) și ce pune în bara de status.

| Modul | Ce face | Are nevoie de |
|---|---|---|
| `platform` | pagina principală, căutarea, ce e de rezolvat, Setări, logo, adaptoarele comune | (mereu pornit) |
| `inbound` | Sosiri: avizele furnizorilor, poarta, rampele pe ore, recepția, neconformitățile (căutate după aviz, furnizor, număr auto) | |
| `warehouse` | Depozit: stocul pe locații, depozitarea mărfii recepționate, culegerea pentru comenzi, rafturile (cu blocare), registrul mișcărilor (căutat după cod de produs sau locație) | `inbound`, `orders` |
| `orders` | Comenzi (căutate după număr, client, localitate) | |
| `planning` | Planificare, Curse, Panoul, rutarea, bara de status | `orders` |
| `fleet` | Vehicule (încărcarea 3D; căutate după număr auto, șofer) | `planning` |
| `labels` | Foi colete, corecturi, printare | `planning` |
| `shipping` | Expedieri: AWB și stări, din planul confirmat (căutate după AWB) | `planning` |
| `loading` | Încărcare: fiecare mașină și fiecare transportator din planul confirmat, cu comenzile în ordinea încărcării și ce e cules; se încarcă dintr-un clic | `warehouse`, `planning` |
| `history` | Istoric | |

- **Ce module are firma:** `dotnet Logistics.Web.dll modules` le arată; `--disable history`
  oprește unul; `--enable labels` pornește unul (cu tot ce îi trebuie); `--all` le pornește
  pe toate. O instalare nouă le are pe toate.
- **Un modul oprit nu există:** paginile și API-ul răspund cu 404 și nu apare în navigare, în
  căutare sau în bara de status. Oprind un modul se opresc și cele care au nevoie de el.
  Tabelele lui rămân, deci pornit din nou își găsește datele.
- **Un modul nou:** un folder `Modules/<Nume>` cu clasa modulului (și, după nevoie, `Http/`,
  `Infrastructure/`, `Views/`), plus un rând în `InstalledModules`. Controllerele din folderul
  lui sunt ale lui: cât e oprit, răspund cu 404. Tabelele lui noi sunt un script nou în
  `Infrastructure/Schema` (un script rulat nu se mai schimbă). Paginile lui JS sunt `Assets/pages/<nume>.js` (le găsește singur
  navigatorul), iar ce pune în bara de status, `Assets/status/<nume>.js`.
- **Modulele nu se folosesc între ele direct,** ci doar prin nucleu (`Logistics.`).
  `ModuleArchitectureTest` pică dacă un modul folosește clasele altuia.
- **Un caz de utilizare care scrie se salvează tot sau deloc,** chiar și peste module: la
  recepția unei sosiri, sosirea, istoricul și marfa intrată în stoc (modulul Depozit) sunt o
  singură tranzacție. Serviciile din nucleu pun granița (`IUnitOfWork`), iar repository-urile
  oricărui modul intră singure în ea (vezi [nucleul](src/Logistics.Core/README.md)).

## Utilizatori

- Conturile (ASP.NET Core Identity) se fac în două feluri, după configurarea instalării:
  - **cu parolă** (fără `Logistics__Sso__*`): le face un administrator, din consolă,
    `dotnet Logistics.Web.dll users create <email> --name "…" --role admin|dispecer` (cere parola de
    două ori; cel puțin 12 caractere);
  - **prin contul firmei** (cu `Logistics__Sso__*`): cine intră și cu ce rol hotărăște IT-ul firmei,
    la furnizorul de identitate; contul din Logistics se face singur la prima intrare (vezi
    „Intrarea prin contul firmei”).

  Nu există înregistrare publică.
- **dispecer:** sosiri, depozit, planificare, curse, vehicule, foi pentru colete, expedieri,
  istoric. Setările le vede, dar nu le poate schimba.
- **admin:** tot ce face dispecerul, plus Setările (permisiunea `setari.schimba`, din
  `PlatformModule.Permissions`).
- Paginile cer autentificare și duc singure la login când sesiunea expiră; după intrare,
  înapoi la pagina cerută. API-ul (`/api/*`) răspunde cu 401/403, fără redirecționare.
- Erorile API-ului sunt ProblemDetails (`application/problem+json`, RFC 9457): mesajul pentru om
  în `detail`, erorile pe câmpuri în `errors`. `api()` din `Assets/app/store.js` le citește.
- La email greșit, la parolă greșită și la contul blocat apare același mesaj: nu se află cine
  are cont. După 5 parole greșite contul se blochează 5 minute; pentru același email de la
  aceeași adresă sunt cel mult 10 încercări pe minut (429). Limita nu e doar pe adresă: un
  depozit întreg (sau tot traficul printr-un proxy) poate avea aceeași adresă.
- Sesiunea ține 2 ore de la ultima cerere și se închide odată cu browserul; „Ține-mă minte”
  o păstrează și după, 14 zile de la ultima cerere. O parolă schimbată închide toate sesiunile.
- Orice formular sau cerere care modifică are nevoie de tokenul antiforgery:
  `@Html.AntiForgeryToken()` în formulare, antetul `RequestVerificationToken` în `fetch`, prin
  `http()` din `Assets/app/format.js`. Fără el: 400.

## Intrarea prin contul firmei

Cu `Logistics__Sso__Authority`, `Logistics__Sso__ClientId` și `Logistics__Sso__ClientSecret`,
în Logistics se intră doar prin furnizorul de identitate al firmei (OpenID Connect: Entra ID, ADFS, Okta, Keycloak).
Pagina de login are un singur buton, „Intră cu contul firmei”; formularul cu parolă dispare, iar
`POST /login` răspunde 404.

- **Cine intră și cu ce rol** hotărăște furnizorul: rolul vine în ID token, în claim-ul
  `Logistics__Sso__RoleClaim` (implicit `roles`), cu valoarea `admin` sau `dispecer`. Cu ambele,
  contează `admin`. Fără niciunul, omul nu intră și contul nu se face („Contul tău de la firmă
  nu are acces la Logistics”).
- **Contul din Logistics** se face singur la prima intrare, fără parolă. La fiecare intrare se aduc
  la zi numele (`name`), emailul (`email` sau, dacă lipsește, `preferred_username`, adică
  UPN-ul celor fără căsuță de mail) și rolul. Omul e emitentul (`iss`) și subiectul (`sub`),
  păstrați în `user_logins` (`SsoSignIn`).
- **Un cont mai vechi, cu parolă, pe același email** se leagă de omul de la furnizor și își
  păstrează istoricul. La fel la o firmă mutată pe alt furnizor (de la ADFS la Entra ID: alt
  emitent). Nu se leagă dacă furnizorul spune că emailul e neverificat (`email_verified=false`)
  sau dacă emailul e deja al altui om de la același furnizor („taken”).
- **Un om refăcut la furnizor** (șters și făcut din nou în Entra ID: alt `sub`, același email)
  e refuzat („taken”) până când administratorul aplicației scoate legătura veche:
  `dotnet Logistics.Web.dll users unlink <email>`. Sesiunile lui deschise se închid, iar la următoarea
  intrare contul se leagă din nou, după email, cu istoricul lui.
- **Sesiunea** se închide odată cu browserul (fără „Ține-mă minte”), după 2 ore fără cereri și
  oricum după 12 ore de la intrare (`SessionCookie.SsoMaxAge`). Atunci omul trece din nou pe la
  furnizor, deci cine a fost scos de acolo, sau și-a pierdut rolul, iese cel târziu după o tură.
- **Ieșirea** închide și sesiunea de la furnizor, apoi duce la login. Pe un calculator folosit de
  mai mulți oameni, următorul nu intră pe contul celui dinainte (cât timp furnizorul nu ține
  minte contul, de pildă „Stay signed in” din Entra ID).
- **În caz de urgență** (furnizorul nu merge): `Logistics__Sso__PasswordLogin=true` și o repornire
  aduc înapoi, sub buton, formularul cu parolă, pentru conturile făcute cu `users create`.
  Altfel, acele conturi nu pot intra.

### Entra ID (Microsoft 365)

1. **App registrations → New registration:** „Accounts in this organizational directory only”
   (un singur tenant). Redirect URI (Web): `https://<adresa aplicației>/signin-oidc`.
2. **Authentication → Web → Redirect URIs:** se adaugă și
   `https://<adresa aplicației>/signout-callback-oidc` (întoarcerea după ieșire).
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

### Alți furnizori

- **ADFS:** `Logistics__Sso__Authority=https://<adfs>/adfs`, un „Application group” cu aplicație
  server, și o regulă care trimite grupurile AD ca roluri `admin` / `dispecer`.
  `Logistics__Sso__RoleClaim` e tipul claim-ului din regulă (de exemplu `role`).
- **Okta, Keycloak:** un client confidențial cu fluxul „authorization code”, aceleași adrese
  de întoarcere și un mapper care pune rolurile în ID token (Keycloak: „User Realm Role”, cu
  claim-ul `roles`; vezi `docker/keycloak/logistics-realm.json`).

În spatele unui proxy (HTTPS la proxy, HTTP la aplicație), aplicația trebuie să știe adresa
publică, altfel trimite furnizorului adrese `http://`. Imaginea Docker are deja
`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`; fără Docker, pune aceeași variabilă.

## Design

Tema aplicației folosește gri grafit pentru bara de navigare, albastru închis pentru acțiuni și
selecții și gri neutru pentru suprafețe. Panoul principal grupează indicatorii zilei, iar
listele au filtrele și acțiunile deasupra tabelului. Interfața folosește IBM Plex Sans,
încărcat local, iar codurile folosesc IBM Plex Mono.

- Culorile, colțurile și fonturile se editează în `Assets/styles/_tokens.scss`.
  Din aceleași valori se compilează Bootstrap și stylesheet-ul `theme.scss`, încărcat de
  aplicație și de pagina de print. Bootstrap și harta folosesc variabilele `--app-*` prin
  `Assets/styles/_skin.scss`, iar JavaScript și scena 3D le citesc cu `token()`.
- Formularul comun de dialog este `Views/Shared/_ActionModal.cshtml`. Modulele Sosiri,
  Depozit și Expedieri îi completează titlul, câmpurile și acțiunea de salvare.
- Comenzi, Stoc, Sosiri, Neconformități, Depozitare, Mișcări și Expedieri folosesc panoul din `Assets/styles/_list.scss`.
  Filtrele sunt deasupra tabelului, iar sumarul și paginarea stau în
  `Views/Shared/_ListFooter.cshtml`.
- În Recepție, Depozitare și Culegere, câmpurile de cantitate stau lângă produs. Bara de
  confirmare rămâne vizibilă la derulare și când tastatura virtuală micșorează zona de lucru.
- Culoarea vine din date (metode de transport, curse), din paletele de grafice ale aceluiași
  design system.
- Densitatea e de aplicație de lucru: text de 13 px, câmpuri și butoane de ~30 px, rânduri de
  tabel de 32 px și etichete mici (`@include label` din `Assets/styles/_config.scss`). Pagina
  folosește toată lățimea ferestrei. Navigarea pe secțiuni și taburile stau deasupra titlului
  paginii (vezi „Navigare”).
- Bara de sus afișează numele firmei din Setări. Sigla configurată apare pe pagina de login
  (`/company-logo` se vede și fără cont).
- Pictogramele Tabler Outline sunt în `src/Logistics.Web/wwwroot/icons/tabler.svg`. View-urile le
  folosesc prin `<app-icon name="…" />`, iar paginile JavaScript prin `icon()` din `Assets/app/icon.js`.

## Expedieri

La confirmarea planului, fiecare comandă trimisă printr-un transportator devine o expediere
„De expediat”. Pagina **Expedieri** (`/shipments`) are în stânga meniul de stări, cu numărul de
expedieri pentru fiecare: De expediat, AWB generat, Predate, În tranzit, În livrare, Probleme,
Livrate, Returnate, Anulate.

- **AWB:** la transportatorii fără integrare se scrie de mână (butonul „AWB”); la cei cu
  integrare îl generează transportatorul („Generează AWB”), cu eticheta PDF și linkul de
  urmărire.
- **Stările** trec doar pe drumurile permise (`Logistics.Shipping.ShipmentStatus.Next`): fără AWB nu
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
  (`Logistics.Shipping.Innoship.InnoshipStatus`); o stare veche, venită târziu, se ignoră.
- Testele folosesc un Innoship simulat (`FakeHttp`).
- **Altă integrare** (un curier cu API propriu): o clasă care implementează
  `Logistics.Shipping.Gateway.ICarrierGateway` și o intrare în `Gateways`, în
  `ShippingModule.Register`.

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

Datele vin din planul din `Assets/app/store.js`, același pe care îl folosesc paginile. Un
element nou e încă un obiect în `items()` din `Assets/statusbar.js`. Pe telefon rămâne doar
etapa zilei.

## Navigare

Fără bară laterală: pagina are toată lățimea, iar navigarea stă în două rânduri sus.

- **Bara de sus** (`Views/Shared/_Shell.cshtml`): butonul cu toate paginile, numele firmei (duce
  la panoul principal), **secțiunile**, căutarea și contul. Secțiunile sunt domeniile
  produsului, în ordinea drumului mărfii (`Modules/Area`; azi Sosiri, Depozit și Transport). O
  secțiune apare de îndată ce un modul pornit are pagini în ea. Administrarea (Setări) stă în
  meniul contului.
- **Taburile** (`Views/Shared/_TabBar.cshtml`): paginile secțiunii curente. Cel mult 7 pe
  secțiune (`NavigationTest` pică altfel): una care crește peste se împarte în două secțiuni.
- **O pagină nouă** a unui modul: un `MenuItem` în `Menu`, cu secțiunea, adresa, numele,
  iconița, locul printre taburi și, opțional, litera scurtăturii. Două pagini cu aceeași adresă
  sau scurtătură opresc aplicația la pornire.
- **Căutarea** (Ctrl K / ⌘ K sau `/`, `Assets/palette.js`): caută în pagini și, de la două
  caractere, pe server (`GET /api/search`), în sursele modulelor pornite (`Module.Search` →
  clase `ISearchSource`). Un cod întreg (comandă, AWB, număr auto, cu sau fără spații) vine
  primul, iar Enter dat imediat, de pildă de un scaner, îl deschide de îndată ce vine
  răspunsul.
- **Scurtături:** G apoi litera: A Panou principal, O Sosiri, M Rampe, N Neconformități, K
  Stoc, D Depozitare, G Culegere, B Încărcare, L Locații, U Mișcări, C Comenzi, P Planificare,
  R Curse, E Expedieri, F Foi colete, V Vehicule, I Istoric, S Setări.
- **Pe telefon** secțiunile trec în panoul cu toate paginile (butonul cu secțiunea curentă),
  iar taburile se derulează orizontal.
- Codul: `Shell/Navigation.cs` (secțiunile, pagina și secțiunea de la o adresă) și
  `Assets/shell.js` (panoul, scurtăturile).

## Sosiri

Marfa care vine de la furnizori (modulul `inbound`, nucleul `Logistics.Inbound`). O sosire e un aviz
al furnizorului (din ERP): ce produse vin, cât, când și pe ce rampă e programat camionul.

- **Drumul unei sosiri:** Programată → La poartă (numărul auto) → În descărcare (la o rampă) →
  Recepționată (cât a venit din fiecare produs și cât e deteriorat) → Plecată. Un aviz se poate
  anula cât camionul n-a ajuns. Fiecare pas intră în istoric.
- **Sosiri** (`/inbound`): lista zilei, cu stările și pasul următor al fiecărui camion.
  Întârzierea (peste 15 minute) și așteptarea prea lungă la poartă (30 de minute) se văd în
  coloana Stare.
- **Rampe** (`/inbound/docks`) afișează programările pe ore, cu intervalele suprapuse pe rânduri
  separate. Pe telefon, programările sunt listate pe rampă. Pentru ziua curentă se văd rampele
  libere și avizele aflate în descărcare. O rampă primește un singur camion odată.
- **Recepția** (`/inbound/receive/{id}`): cantitățile pe produs, cu diferența calculată pe loc.
- **Neconformități** (`/inbound/issues`) afișează avizele cu lipsuri, surplusuri sau marfă
  deteriorată. Căutarea găsește avizele după număr, furnizor sau produs. Dialogul arată diferențele
  în timp ce scrii nota, iar nota salvată se vede în recepție.
- **Reguli:** 4 rampe, programări de 60 de minute, toleranță 15 minute, așteptare la poartă 30
  de minute (`Logistics.Inbound.InboundRules`). Deocamdată sunt valorile implicite; urmează să se
  aleagă în Setări.
- **De rezolvat:** camioanele întârziate (critic), cele care așteaptă la poartă și recepțiile cu
  diferențe nelămurite.

## Depozit

Stocul pe locații (modulul `warehouse`, nucleul `Logistics.Warehouse`; are nevoie de Sosiri, de unde
intră marfa, și de Comenzi, pentru care se culege).

- **Drumul mărfii:** recepție (`RECEPTIE`) → raft → zona de expediere (`EXPEDIERE`) → încărcată
  (iese din depozit). Fiecare pas e o mișcare în registru.
- **Întâi marfa cea mai veche (FIFO):** marfa își păstrează ora recepției oricât s-ar muta
  (stocul e ținut pe loturi de intrare). Dintr-o locație pleacă întâi marfa cea mai veche, iar
  o listă de culegere ia întâi de pe raftul cu marfa cea mai veche, și după ce din el s-a
  cules doar o parte. Lângă un produs se vede ora recepției celei mai vechi mărfi din locație.
- **De unde vine marfa:** la recepția unei sosiri, marfa bună (primită, fără cea deteriorată)
  intră în **zona de recepție** (`RECEPTIE`). Depozitul se înscrie la Sosiri ca observator al
  recepției (`IReceiptObserver`), deci Sosirile nu știu de el; fără modulul pornit, recepția nu
  face stoc. Un produs al unui aviz intră o singură dată.
- **Depozitare** (`/warehouse/putaway`): ce așteaptă în recepție, cu raftul sugerat (unde e deja
  produsul sau primul raft liber, neblocat). Se poate depozita și doar o parte.
- **Culegere** (`/warehouse/picking`): comenzile cu produse din ultimele 2 zile primesc o
  **listă de culegere** (butonul „Fă listele de culegere”). Se culeg doar liniile comenzii cu
  cod de produs (SKU) din ERP. Lista ia fiecare produs de pe rafturi: întâi stocul cel mai
  vechi, fără rafturile blocate și fără ce e promis deja altor liste. Ce nu ajunge rămâne
  **lipsă stoc**. Când marfa care lipsea intră între timp, lista se completează din stoc, după
  aceleași reguli: „Caută în stoc” pe listă sau „Completează lipsurile” pentru toate (cele mai
  vechi întâi). „Culeasă” (cu cantitatea luată de pe fiecare raft, implicit tot) mută marfa în
  zona de expediere. „Încărcată” o scoate din depozit, comandă cu comandă; cu modulul
  Încărcare, se încarcă de obicei pe curse (mai jos). Stările listei: De cules → La expediere →
  Încărcată (`Logistics.Warehouse.PickStatus`); culegerea și încărcarea intră în istoric.
- **Stoc** (`/warehouse`): pe produs, totalul, cât e în recepție, cât e în zona de expediere și
  pe ce rafturi.
- **Locații** (`/warehouse/locations`): harta rafturilor pe rânduri și niveluri. Căutarea după
  codul raftului, codul produsului sau denumire afișează locațiile găsite. Deschide un raft pentru
  stoc, motivul blocării și acțiunea de blocare sau deblocare.
- **Mișcări** (`/warehouse/moves`) afișează intrările din recepție, depozitările, culegerile și
  încărcările, cu traseul, documentul și operatorul. Ziua și
  tipul se pot selecta, iar căutarea găsește produsul, locația, avizul sau comanda. Stocul se
  schimbă odată cu înregistrarea mișcării în registru.
- **De rezolvat:** listele cu lipsuri care se pot completa acum din stoc, comenzile fără stoc
  destul, listele neculese de peste 3 ore, marfa care stă în recepție de peste 2 ore, comenzile
  fără listă de culegere și locațiile blocate.
- **Mai mulți oameni deodată:** fiecare pas ține pe loc stocul produselor lui până salvează,
  deci două liste făcute deodată nu primesc aceeași marfă, iar aceeași marfă nu se depozitează
  de două ori. Stocul nu iese niciodată negativ (aplicația refuză, iar baza are regula
  `stock_quantity_positive`). O listă de culegere are o versiune: o culegere sau o completare
  peste o listă schimbată între timp (dublu clic, două tablete, o pagină veche) e refuzată cu
  409 și pagina se încarcă din nou. Culegerea trimite versiunea pe care a văzut-o pagina,
  pentru că pozițiile cantităților sunt ale ei.
- Nu sunt încă: mutările între rafturi și inventarul.

## Încărcare

Legătura dintre Depozit și Transport (modulul `loading`, nucleul `Logistics.Loading`; are nevoie de
Depozit și de Planificare). Planul confirmat seara pleacă a doua zi dimineață.

- **Încărcare** (`/warehouse/loading`, implicit ultimul plan confirmat, `?date=` pentru altă
  zi): câte o încărcătură pentru fiecare mașină din flotă și pentru fiecare transportator din
  plan, cu comenzile, coletele și starea culegerii fiecărei comenzi.
- **Ordinea încărcării:** la mașini, ultima oprire intră prima, ca prima livrare să fie la ușă
  (Ordine indică poziția la încărcare, iar Oprirea indică locul pe traseu).
- **Stările:** fiecare încărcătură arată câte comenzi mai sunt de cules, dacă este gata de
  încărcare sau cine a confirmat-o și când. Lipsurile apar în rezumatul încărcăturii și lângă
  comanda afectată. „Confirmă încărcarea” devine disponibil după culegerea comenzilor cu
  produse din depozit. Marfa culeasă iese atunci din stoc, iar încărcarea intră în istoric.
- Fără modulul acesta, Depozitul încarcă pe comandă, din Culegere.

## Panoul principal

Pagina de pornire (`/`), a modulului Planificare. Sus, pe un rând, indicatorii zilei: etapa
zilei, comenzile din planul de azi, comenzile fără transport și starea planului. Dedesubt stau
widgeturile: De rezolvat, Pe metode de transport, Flota proprie și Pe zone.

- **Aranjarea** e aceeași pentru toată firma și o schimbă administratorul, pe ecrane late:
  „Aranjează panoul”, apoi trage un widget de titlu ca să-l muți și de colțul din dreapta jos ca
  să-i schimbi mărimea. Acțiunile stau într-o bară care plutește sus, pe mijloc, sub bara de
  navigare. Un widget se poate ascunde și adăuga înapoi („Adaugă widget”). „Aranjarea
  implicită” le pune pe toate la locul de la început. Nimic nu se schimbă până la „Salvează”.
- Grila are 12 coloane și rânduri de 40 px. Serverul așază widgeturile direct, cu CSS grid
  (`grid-area`), iar GridStack (`gridstack`) se încarcă doar la aranjare. Pe tabletă și
  telefon, widgeturile stau unul sub altul, de sus în jos și de la stânga la dreapta.
- Aranjarea se păstrează în tabela `settings`, în rândul `dashboard` (`PUT /api/dashboard`, doar
  administratorul). Fără rând, sau cu o aranjare care nu mai e validă, panoul are aranjarea
  implicită (`DashboardLayout.Default`).
- Un widget nou are nevoie de o intrare în `DashboardLayout.Kinds` și în `Default`, de conținutul
  lui în `Modules/Planning/Views/Dashboard.cshtml` și de datele lui în `Assets/pages/dashboard.js`.

## De rezolvat

Ce trebuie făcut acum, din datele reale ale modulelor pornite: triunghiul din bara de sus (cu
numărul celor critice și al celor de azi) și lista „De rezolvat” de pe panoul principal.
Fiecare rând duce la pagina unde se rezolvă.

| Gravitate | Ce înseamnă | De unde, azi |
|---|---|---|
| Critic | blochează ziua sau un client așteaptă | camioane întârziate, comenzi neplanificate și termenul de confirmare (în ultima oră înainte de termen și după), curse supraîncărcate, expedieri cu probleme |
| Atenție | de rezolvat azi | camioane care așteaptă la poartă, recepții cu diferențe nelămurite, liste de culegere care se pot completa din stoc, comenzi fără stoc destul, liste de culegere neculese de peste 3 ore, marfă în recepție de peste 2 ore, comenzi neplanificate (înainte de ultima oră), expedieri fără AWB din zilele trecute, expedieri fără veste de 3 zile |
| De urmărit | de știut | comenzi fără listă de culegere, expedieri întoarse în ultimele 3 zile, locații blocate |

- `GET /api/attention` dă lista și numărătorile; în pagină o citește `Assets/app/attention.js`
  (la un minut, la fiecare pagină și la deschiderea meniului).
- Un modul spune ce e de rezolvat în el prin `Attention` → clase `IAttentionSource`, care întorc
  `AttentionItem` (cheie, gravitate, ce e, ce urmează, pagina). Sursele de azi:
  `ArrivalAttention`, `StockAttention`, `PlanAttention`, `ShipmentAttention`.

## Navigare fără reîncărcare

Linkurile interne și formularele GET se deschid fără reîncărcarea paginii
(`Assets/navigator.js`). Se înlocuiesc doar conținutul, titlul, bara de sus și taburile, iar
planul rămâne încărcat între pagini. Din cod se navighează cu `visit(href)`; după fiecare
pagină, pe `document` vine evenimentul `app:navigated`.

- O pagină nouă: modulul ei JS e `Assets/pages/<nume>.js` (îl găsește singur navigatorul,
  după `<div data-module="nume">`).
- `mount(el, page)` primește `page`. Prin el trec timerele (`page.every`), ascultătorii de pe
  `window`/`document` (`page.on`), abonările și tot ce trebuie oprit (`page.cleanup`).
  `page.guard(() => mesaj | null)` cere confirmare la modificări nesalvate.
- Se deschid normal: API, foi de print, descărcări, login/logout, formulare POST, linkurile cu
  `data-reload` sau `target`.

## Instalare

```sh
npm ci && npm run build                          # interfața, în src/Logistics.Web/wwwroot/build
dotnet publish src/Logistics.Web -c Release -o out
dotnet out/Logistics.Web.dll migrate             # după fiecare actualizare
dotnet out/Logistics.Web.dll                     # cu ConnectionStrings__Logistics și certificatul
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
- Pentru firmele cu Entra ID, ADFS sau Okta: intrarea doar prin contul firmei, cu
  `Logistics__Sso__*` (vezi „Intrarea prin contul firmei”). Fără ele, conturile sunt cu parolă.
- Baza trebuie să existe; `migrate` face tabelele (o dată) și ce s-a adăugat de la ultima
  versiune. O bază făcută de o schemă mai veche, înlocuită (scripturi pe care aplicația nu le
  mai are), e refuzată fără să se atingă ceva în ea: aplicația se pune pe o bază nouă.
- `/health/live` răspunde cât rulează aplicația; `/health/ready` și când baza de date răspunde.
- Urmărirea periodică a expedierilor rulează în aplicație. Cu mai multe instanțe, o lași pornită
  doar pe una (`Logistics__Shipping__TrackEveryMinutes=0` pe celelalte).

## Producție

**https://logistics.florentiu.me**, pe serverul cu Dokploy. Se lucrează pe branch-uri; **ce intră
în `main` ajunge singur în producție**:

1. push pe `main` (de obicei un merge de pull request) → CI-ul: compilarea, testele, interfața;
2. dacă au trecut toate, jobul `deploy` din CI cheamă webhook-ul aplicației din Dokploy
   (secretul `DOKPLOY_DEPLOY_URL` din GitHub);
3. Dokploy face imaginea din `Dockerfile`, iar containerul nou rulează `migrate` și pornește;
4. versiunea veche se oprește doar după ce cea nouă răspunde la `/health/live`. Dacă nu
   pornește (migrate pică, aplicația crapă, lipsește certificatul), rămâne cea veche.

Un `main` roșu nu ajunge în producție. Dokploy nu mai pornește singur la push (are declanșatorul pe
„tag”), ca să nu ocolească testele; „Deploy” din Dokploy merge oricând, de mână, pe ultimul `main`.

- Imaginea: `Dockerfile` (Vite, `dotnet publish`, `aspnet:10.0`, portul 8080). Fără argumente
  pornește aplicația, cu argumente rulează doar comanda: `docker run -it --rm <imagine> users create …`.
- Baza: PostgreSQL 17 din Dokploy. Fișierele (logo-ul) stau în volumul montat la `/app/storage`.
- Setările (`ConnectionStrings__Logistics`, `Logistics__DataProtection__CertificatePath`,
  `Logistics__DataProtection__CertificatePassword`, `Logistics__Url`, `Logistics__Routing__OsrmUrl`) sunt în
  Environment-ul aplicației din Dokploy; fișierul `.pfx` e montat în container. Serverul de
  rutare e compose-ul `osrm` din Dokploy, cu adresa în `Logistics__Routing__OsrmUrl`.
- Comenzile, în containerul care rulează:
  `docker exec -it <container> dotnet Logistics.Web.dll users create email@firma.ro --name "…" --role admin`.

## Structura

```
Logistics.slnx                  soluția
global.json               SDK-ul .NET (10.0.4xx) și motorul de teste
Directory.Build.props     setările comune: net10.0, nullable, avertismente = erori
Directory.Packages.props  versiunile pachetelor NuGet, într-un singur loc
src/Logistics.Core/             nucleul (straturile și convențiile în README.md)
src/Logistics.Web/              aplicația: Infrastructure/ (baza, schema, setările; Keys/: cheile și
                          secretele), Accounts/ (conturile, intrarea, sesiunea),
                          Http/Controllers/ (API-ul, paginile platformei, erorile), Shell/
                          (navigarea, fereastra paginilor), Views/ (Razor: layout-ul, bara de sus,
                          loginul, erorile, Setările), Modules/ (cadrul și modulele; în fiecare:
                          Http/, Infrastructure/ cu repository-urile, Views/ cu paginile), Search/,
                          Attention/, Assets/ (interfața: JS, SCSS, scena 3D) și wwwroot/ (ce se
                          servește ca atare; build/ îl face Vite)
package.json, vite.config.js  interfața: Vite, Bootstrap, Leaflet, three.js
tests/Logistics.Testing/        ce folosesc toate testele: instantaneele, datele fixe, ceasul, nucleul în memorie
tests/Logistics.Core.Tests/     testele nucleului, în memorie
tests/Logistics.Web.Tests/      testele aplicației, pe PostgreSQL
tests/Support/            datele fixe (fixtures/) și instantaneele (snapshots/)
tests/e2e/, tests/visual/ testele în browser (navigarea, regresiile vizuale, fluxul de depozit)
```

## Teste

```sh
dotnet build          # cu analizoarele: avertismentele sunt erori
dotnet test           # nucleul în memorie și aplicația pe PostgreSQL (baza logistics_dotnet_test
                      # din docker-compose, sau alta în LOGISTICS_TEST_DATABASE)
npm run build         # interfața
```

- **CI** (`.github/workflows/ci.yml`) compilează aplicația și interfața și rulează testele .NET
  pe PostgreSQL 17 la fiecare push și pull request. Testele Playwright nu rulează în CI, ci
  local, înainte de push (mai jos).
- Testele .NET folosesc date fixe: 3 dube și comenzile din 12–18.11.2026, în
  `tests/Support/fixtures/`, cu ceasul oprit la 18.11.2026, 17:00. Sunt doar pentru teste,
  aplicația nu le încarcă niciodată.
- `tests/Logistics.Core.Tests`: nucleul în memorie (`Unit`), plus testele de arhitectură și cele cu
  instantanee (`Snapshots`), care compară rezultatul întreg, ca JSON, cu
  `tests/Support/snapshots/{nume}.json`. La o diferență, testul spune primul rând diferit și
  scrie rezultatul în `{nume}.received.json` (ignorat de git). După o schimbare voită:
  `LOGISTICS_UPDATE_SNAPSHOTS=1 dotnet test`, apoi diferența se citește în git.
- `tests/Logistics.Web.Tests`: aplicația pe PostgreSQL. `Integration` verifică repository-urile și
  unitatea de lucru (o cădere a bazei la ultimul pas nu lasă nimic pe jumătate), `Feature` face
  cereri HTTP pe aplicația pornită în memorie: pagini, API, acces. `Snapshots` are instantaneele
  citite din tabele (rutarea are același instantaneu ca în nucleu).
- `tests/Logistics.Testing`: ce folosesc amândouă (datele fixe, ceasul, nucleul în memorie,
  instantaneele).

Testul în browser al navigării are nevoie de aplicația pornită, de Chrome și de un
administrator, pe o bază cu comenzile și planul de azi (de exemplu o copie a unei baze reale):

```sh
LOGISTICS_URL=http://localhost:5000 LOGISTICS_EMAIL=… LOGISTICS_PASSWORD=… npm run test:e2e
```

### Regresii vizuale și fluxul de depozit

Playwright compară listele Sosiri și Expedieri, dialogul de alocare a rampei și meniul pe mobil
cu imaginile din `tests/visual/reference/`. Încărcarea și Locațiile au capturi pe tabletă și telefon.
Testele pentru Recepție, Depozitare și Culegere verifică și
editarea pe tabletă, derularea și confirmarea cu zona vizibilă redusă. Testul de flux verifică
recepția cu diferențe, depozitarea pe raft, culegerea parțială și ieșirea mărfii din stoc la
încărcarea comenzii. Testele rulează doar local, nu în CI. La eșec, trasarea Playwright și
diferențele de imagine rămân în `TestResults/visual/` și `TestResults/warehouse-flow/`.

Pornește aplicația pe o bază nouă, migrată, cu un cont de administrator de test. Încarcă
`tests/visual/seed.sql` pentru capturi. Folosește imaginea Chromium de mai jos, cu care s-au
făcut referințele, ca să compari sau să actualizezi capturile. Pe Docker Desktop poți
folosi adresa `http://host.docker.internal:5319`, iar pe Linux `--network host` cu
`http://127.0.0.1:5319`.

```sh
export LOGISTICS_VISUAL_URL=http://host.docker.internal:5319
export LOGISTICS_VISUAL_EMAIL=vizual@example.test LOGISTICS_VISUAL_PASSWORD=…
docker run --rm --init --ipc=host --platform linux/amd64 \
  --user "$(id -u):$(id -g)" --env HOME=/tmp \
  --env LOGISTICS_VISUAL_URL --env LOGISTICS_VISUAL_EMAIL --env LOGISTICS_VISUAL_PASSWORD \
  --volume "$PWD:/work" --workdir /work \
  mcr.microsoft.com/playwright:v1.49.1-noble npm run test:visual
```

După capturi, încarcă `tests/visual/warehouse-flow.sql` și folosește `npm run test:warehouse`
în aceeași comandă Docker. Încarcă din nou scriptul SQL înainte de fiecare rulare a fluxului.
Scriptul reface avizul, comanda și stocul fictiv folosite de test.

Adaugă `-- --update-snapshots` după `npm run test:visual` când o modificare de design schimbă
intenționat referințele. Verifică imaginile actualizate înainte de commit.
