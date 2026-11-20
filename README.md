# TMS

Platformă cloud pentru depozitul și transportul unei firme: comenzile zilei,
planificarea pe trasee (flota proprie, platformă de curierat, curier), cursele pe
hartă, încărcarea dubelor în 3D, foile pentru colete și declarațiile RO e-Transport.

- **Nucleul** e în [`core/`](core/README.md) (namespace `Tms\`), fără framework.
- **Aplicația** e Laravel 13 (`app/`, `routes/`, `resources/views/`). Autentificarea
  e prin Fortify.
- **Fiecare firmă are baza ei de date** (stancl/tenancy, PostgreSQL) și adresa ei:
  `<firma>.<domeniu>`.
- **Interfața** e în `src/` (Vite, Bootstrap, Leaflet, three.js).

## Pornire locală

```
docker compose up -d postgres            # PostgreSQL 17 pe 127.0.0.1:5434
composer install && npm install && npm run build
cp .env.example .env && php artisan key:generate
php artisan migrate                       # baza centrală (firmele și domeniile)
php artisan tms:firma acme "Acme Logistic SRL"
php artisan tms:utilizator acme email@firma.ro --nume="Nume Prenume" --rol=admin   # cere parola
php artisan serve                         # http://acme.localhost:8000
```

- O firmă nouă pornește fără comenzi și fără flotă: ele vin din ERP. Nu există
  date demo.

- `*.localhost` merge în browser fără configurare.
- Distanțele reale vin de la serverul de rutare: `npm run routing:setup`, apoi
  `docker compose up -d osrm`. Fără el, distanțele sunt estimate.
- Numele firmei se completează în Setări. E nevoie de el pentru e-Transport.
- `npm run dev` pornește Vite cu reîncărcare la schimbarea view-urilor.

## Firme

- `php artisan tms:firma <id> "<nume>" [--domain=…]` creează baza
  `tms_firma_<id>`, o migrează și adaugă domeniul (implicit `<id>.localhost`).
- Totul despre firmă stă în baza ei: utilizatorii, comenzile, flota, setările,
  aspectul, istoricul, cache-ul de rute. Baza centrală știe doar ce firme există și ce domenii au.
- Migrările unei firme: schema comună de la început în `database/migrations/tenant/`,
  apoi ale fiecărui modul în `app/Modules/<Nume>/migrations/`. Pentru toate firmele:
  `php artisan tenants:migrate`.
- Un domeniu fără firmă răspunde cu 404.

## Ora

Aplicația merge pe ora României (`Europe/Bucharest`, în `config/app.php`), ca firmele:
comenzile din ERP, ora limită, termenul planificării, programările la rampe și orele
din istoric sunt ora locală și așa se scriu în bază. Ce vine din afară cu fus orar,
de pildă stările de la transportatori (în UTC), se trece în ora aceasta la primire.
Spre browser, orele pleacă cu decalajul zilei (+02:00 iarna, +03:00 vara). Testul:
`TimeZoneTest`.

## Istoric

Pagina **Istoric** (`/history`) arată, pe zile, cine a făcut ce și la ce oră:

- **mutare:** comanda, de unde → unde („Propunerea automată → Mașina B 02 TMS”);
- **mutări anulate:** câte mutări erau;
- **plan confirmat:** câte comenzi și câte curse;
- **foaie corectată / corecturi șterse:** coletul și fiecare câmp schimbat,
  înainte → după, cu „(toată comanda)” pentru câmpurile care se aplică tuturor
  coletelor.

Se poate căuta după comandă sau colet (`?q=`). Fiecare rând păstrează numele
utilizatorului și valorile de atunci, deci istoricul rămâne la fel și după ce un
cont sau o mașină se schimbă. Ce se face din consolă apare pe numele „Sistem”.

## Module

Platforma e făcută din module (`app/Modules/<Nume>`). Fiecare declară într-o clasă
(`<Nume>Module`) tot ce ține de el: legăturile cu nucleul, rutele, paginile din
navigare, ce se poate căuta în el, ce e de rezolvat în el, migrările, permisiunile,
pagina principală, ce pune în bara de status și datele lui sintetice.

| Modul | Ce face | Are nevoie de |
|---|---|---|
| `platform` | pagina principală, căutarea, ce e de rezolvat, Setări, Aspect, logo, adaptoarele comune | (mereu pornit) |
| `inbound` | Sosiri: avizele furnizorilor, poarta, rampele pe ore, recepția, neconformitățile (căutate după aviz, furnizor, număr auto) | |
| `warehouse` | Depozit: stocul pe locații, depozitarea mărfii recepționate, culegerea pentru comenzi și încărcarea, rafturile (cu blocare), registrul mișcărilor (căutat după cod de produs sau locație) | `inbound`, `orders` |
| `orders` | Comenzi (căutate după număr, client, localitate) | |
| `planning` | Planificare, Curse, Panoul, rutarea, bara de status | `orders` |
| `fleet` | Vehicule (încărcarea 3D; căutate după număr auto, șofer) | `planning` |
| `labels` | Foi colete, corecturi, printare | `planning` |
| `etransport` | declarațiile RO e-Transport | `planning` |
| `shipping` | Expedieri: AWB și stări, din planul confirmat (căutate după AWB) | `planning` |
| `loading` | Încărcare: fiecare mașină și fiecare transportator din planul confirmat, cu comenzile în ordinea încărcării și ce e cules; se încarcă dintr-un clic | `warehouse`, `planning` |
| `history` | Istoric | |

- **Pe firmă:** `php artisan tms:module <firma>` arată modulele;
  `--opreste=history` oprește unul; `--porneste=labels` pornește unul (cu tot ce îi
  trebuie); `--toate` le pornește pe toate. O firmă nouă le are pe toate.
- **Un modul oprit nu există pentru firmă:** paginile și API-ul răspund cu 404 și
  nu apare în navigare, în căutare sau în bara de status. Oprind un modul se opresc
  și cele care au nevoie de el. Tabelele lui rămân, deci pornit din nou își găsește
  datele.
- **Un modul nou:** un folder `app/Modules/<Nume>` cu o clasă care extinde
  `App\Modules\Module` (și, după nevoie, `Http/`, `Infrastructure/`, `views/`,
  `migrations/`), plus un rând în `config/modules.php`. Paginile lui intră în
  navigare prin `menu()` (vezi „Navigare”), datele lui în căutare prin `search()`,
  ce e de rezolvat în el prin `attention()` (vezi „De rezolvat”), iar datele lui
  sintetice prin `synthetic()` (vezi „Date sintetice”). Paginile lui JS sunt
  `src/pages/<nume>.js` (le găsește singur navigatorul), iar ce pune în bara de
  status, `src/status/<nume>.js`.
- **Modulele nu se folosesc între ele direct,** ci doar prin nucleu (`Tms\`).
  `ArchitectureTest::testModulesDoNotUseEachOther` pică dacă un modul folosește
  clasele sau view-urile altuia.

## Utilizatori

- Conturile le face un administrator:
  `php artisan tms:utilizator <firma> <email> --nume="…" --rol=admin|dispecer`.
  Nu există înregistrare publică.
- **dispecer:** planificare, curse, vehicule, foi pentru colete, e-Transport, istoric. Setările
  și Aspectul le vede, dar nu le poate schimba.
- **admin:** tot ce face dispecerul, plus Setările și Aspectul (permisiunea
  `setari.schimba`, din `PlatformModule::permissions()`).
- Paginile cer autentificare. API-ul (`/api/*`) răspunde cu 401/403 în JSON, iar
  paginile duc singure la login când sesiunea expiră.
- La email greșit și la parolă greșită apare același mesaj. Încercările sunt
  limitate pe firmă, email și IP.
- Protecția CSRF e cea din Laravel 13. Cererile de pe același site sunt recunoscute
  după antetul `Sec-Fetch-Site`, pe care browserul îl pune singur. Celelalte au
  nevoie de token: `@csrf` în formulare, `X-CSRF-TOKEN` în `fetch`, prin `http()`
  din `src/tms/format.js`.

## Aspect (design personalizabil)

Designul se schimbă din aplicație, fără build, din **Administrare → Aspect** (doar
administratorul). Acolo alegi:

- **Tema:** Standard (implicită), Contrast, Seară (închisă) sau Cărbune (închisă).
  Valorile vin din design system-urile publice ale aplicațiilor enterprise (SAP
  Fiori Horizon, IBM Carbon), inclusiv paletele de grafice pentru metode și curse.
- **Culoarea de accent.**
- **Colțurile:** drepte, discrete sau ușor rotunjite.
- **Fontul:** IBM Plex Sans sau fontul sistemului.
- **Bara de sus:** deschisă (implicit) sau închisă (gri neutru, ca UI Shell din IBM
  Carbon). Pe temele închise e mereu din temă.

Schimbările se văd pe loc și se păstrează după „Salvează aspectul”, separat pentru
fiecare firmă. Sigla firmei din Setări apare în bara de sus și la autentificare.

Cum funcționează:

- Toate culorile, colțurile și fonturile sunt variabile CSS (`--tms-*`). Valorile
  implicite sunt în `src/styles/_tokens.scss`, iar Bootstrap și harta sunt legate
  de ele în `src/styles/_skin.scss`.
- Serverul pune tema firmei în fiecare pagină (`app/Appearance/`). JS-ul și scena
  3D citesc aceleași variabile (`token()` din `src/tms/format.js`).
- O temă nouă înseamnă o intrare în `app/Appearance/Themes.php`, cu toate tokenurile.
- Regulile: fără umbre, colțuri drepte implicit, accentul se folosește cu măsură.
  Culoarea vine din date (metode de transport, curse).
- Densitatea e de aplicație de lucru: text de 13 px, câmpuri și butoane de ~30 px,
  rânduri de tabel de 32 px, etichete mici fără majuscule rărite (`@include label`
  din `src/styles/_config.scss`). Pagina are toată lățimea ferestrei: navigarea stă
  sus (vezi „Navigare”).

## Expedieri

La confirmarea planului, fiecare comandă trimisă printr-un transportator devine o
expediere „De expediat”. Pagina **Expedieri** (`/shipments`) are în stânga meniul de
stări, cu numărul de expedieri pentru fiecare: De expediat, AWB generat, Predate, În
tranzit, În livrare, Probleme, Livrate, Returnate, Anulate.

- **AWB:** la transportatorii fără integrare se scrie de mână (butonul „AWB”); la cei
  cu integrare îl generează transportatorul („Generează AWB”), cu eticheta PDF și
  linkul de urmărire.
- **Stările** trec doar pe drumurile permise (`Tms\\Shipping\\ShipmentStatus::next`):
  fără AWB nu pleacă nimic, iar după predare AWB-ul nu se mai anulează. O trecere
  nepermisă e refuzată cu un mesaj clar.
- **Reconfirmarea** planului nu dublează expedierile: una fără AWB urmează planul
  (alt transportator sau anulată, dacă a trecut pe flotă).
- Fiecare pas rămâne în **pașii expedierii** (din plan, de mână, de la transportator)
  și în **Istoric** (cine și când).

## Integrarea Innoship

Un transportator din **Setări → Transportatori** poate avea integrarea **Innoship
(API)**. Pentru el completezi cheia API, locația (depozitul înregistrat în contul
Innoship) și, opțional, curierul și serviciul; fără curier, Innoship alege singur.

- **Cheia API** se păstrează criptată (cu `APP_KEY`), separat de setări, și nu se mai
  trimite niciodată în pagină: acolo apare doar că e „salvată”.
- **AWB, etichetă, anulare:** „Generează AWB” trimite comanda la Innoship
  (`POST /api/Order`), eticheta e PDF A6, iar „Anulează AWB-ul” o anulează și la ei.
  Curierul cere telefonul destinatarului: vine din ERP odată cu comanda (`orders.phone`).
- **Stările** vin pe două căi: prin webhook (adresa, cu tokenul firmei, e afișată în
  Setări; o pui în contul Innoship) și prin `php artisan tms:urmarire`, care rulează
  singură la 15 minute (`routes/console.php`; pe server trebuie pornit `schedule:run`).
  Codurile Innoship (1 … 110) se traduc în stările noastre într-un singur loc
  (`Tms\Shipping\Innoship\InnoshipStatus`); o stare veche, venită târziu, se ignoră.
- **Adresele API** sunt în `config/services.php` (`INNOSHIP_API_URL`,
  `INNOSHIP_QUERY_URL`). Testele folosesc un Innoship simulat.
- **Altă integrare** (un curier cu API propriu): o clasă care implementează
  `Tms\Shipping\Gateway\CarrierGateway` și o intrare în `Gateways`, în
  `ShippingModule::register()`.

## Transportatori

Pe unde pleacă ce nu duce flota se alege în **Setări → Transportatori**: oricâți,
fiecare cu nume, preț pe colet (pentru costul estimat), integrare (deocamdată
manual, AWB scris de mână) și culoare. Tot acolo, pentru fiecare zonă, prin ce
transportator pleacă comenzile mici.

- Fiecare transportator are coloana lui în Planificare, în filtrul din Comenzi, pe
  hartă, pe foi și pe Panou.
- Cheia lui (de exemplu `curier-rapid`, din nume) e cea din plan și din datele
  salvate, deci se păstrează când îi schimbi numele. Implicit, firma are
  `platforma` (Platformă curierat) și `curier` (Curier).
- Un transportator șters nu strică nimic: comenzile mutate la el ajung în
  Neplanificate, cu motivul spus, iar planurile vechi îl arată după cheie.

## Bara de status

Jos, pe toată lățimea ferestrei, mereu vizibilă (ca în editoare):

- **etapa zilei:** „Se primesc comenzi · 2 h 10 min până la 16:00”, apoi Planificare,
  cu roșu în ultima jumătate de oră;
- **planul de azi:** confirmat la ce oră sau câte comenzi mai sunt neplanificate
  (duce la Planificare);
- **rutarea**, doar când e o problemă: „Distanțe aproximative · rutarea nu răspunde”
  (kilometrii și costurile din plan sunt atunci estimate);
- **legătura cu serverul:** ora ultimei actualizări a planului sau „Fără legătură”;
- în dreapta, firma și versiunea (`APP_VERSION`).

Datele vin din planul din `src/tms/store.js`, același pe care îl folosesc paginile.
Un element nou e încă un obiect în `items()` din `src/statusbar.js`. Pe telefon
rămâne doar etapa zilei.

## Navigare

Fără bară laterală: pagina are toată lățimea, iar navigarea stă în două rânduri sus.

- **Bara de sus** (`resources/views/partials/shell.blade.php`): butonul cu toate
  paginile, sigla firmei (duce la panoul principal), **secțiunile**, căutarea și
  contul. Secțiunile sunt domeniile produsului, în ordinea drumului mărfii
  (`App\Modules\Area`; azi Sosiri, Depozit și Transport). O secțiune apare de îndată ce un modul
  pornit are pagini în ea. Administrarea (Setări, Aspect) stă în meniul contului.
- **Taburile** (`partials/tabbar.blade.php`): paginile secțiunii curente. Cel mult 7
  pe secțiune (`NavigationTest` pică altfel): una care crește peste se împarte în
  două secțiuni.
- **O pagină nouă** a unui modul: un `MenuItem` în `menu()`, cu secțiunea, adresa,
  numele, iconița, locul printre taburi și, opțional, litera scurtăturii. Două pagini
  cu aceeași adresă sau scurtătură opresc aplicația la pornire.
- **Căutarea** (Ctrl K / ⌘ K sau `/`, `src/palette.js`): caută în pagini și, de la
  două caractere, pe server (`GET /api/search`), în sursele modulelor pornite
  (`Module::search()` → clase `App\Search\SearchSource`). Un cod întreg (comandă,
  AWB, număr auto, cu sau fără spații) vine primul, iar Enter dat imediat, de pildă
  de un scaner, îl deschide de îndată ce vine răspunsul.
- **Scurtături:** G apoi litera: A Panou principal, O Sosiri, M Rampe,
  N Neconformități, K Stoc, D Depozitare, G Culegere, B Încărcare, L Locații, U Mișcări, C Comenzi, P Planificare, R Curse, E Expedieri, F Foi colete,
  V Vehicule, I Istoric, S Setări.
- **Pe telefon** secțiunile trec în panoul cu toate paginile (butonul cu secțiunea
  curentă), iar taburile se derulează orizontal.
- Codul: `app/Navigation/Navigation.php` (secțiunile, pagina și secțiunea de la o
  adresă) și `src/shell.js` (panoul, scurtăturile).

## Sosiri

Marfa care vine de la furnizori (modulul `inbound`, nucleul `Tms\Inbound`). O sosire
e un aviz al furnizorului (din ERP): ce produse vin, cât, când și pe ce rampă e
programat camionul.

- **Drumul unei sosiri:** Programată → La poartă (numărul auto) → În descărcare (la
  o rampă) → Recepționată (cât a venit din fiecare produs și cât e deteriorat) →
  Plecată. Un aviz se poate anula cât camionul n-a ajuns. Fiecare pas intră în istoric.
- **Sosiri** (`/inbound`): lista zilei, cu stările și pasul următor al fiecărui camion.
  Întârzierea (peste 15 minute) și așteptarea prea lungă la poartă (30 de minute) se
  văd în coloana Stare.
- **Rampe** (`/inbound/docks`): rampele pe ore, cu programările și ora de acum. O
  rampă primește un singur camion odată.
- **Recepția** (`/inbound/receive/{id}`): cantitățile pe produs, cu diferența calculată
  pe loc. Lipsurile, plusurile și marfa deteriorată ajung în **Neconformități**
  (`/inbound/issues`), până când cineva scrie cum s-au lămurit.
- **Reguli:** 4 rampe, programări de 60 de minute, toleranță 15 minute, așteptare la
  poartă 30 de minute (`Tms\Inbound\InboundRules`). Deocamdată sunt valorile
  implicite; urmează să se aleagă în Setări.
- **De rezolvat:** camioanele întârziate (critic), cele care așteaptă la poartă și
  recepțiile cu diferențe nelămurite.

## Depozit

Stocul pe locații (modulul `warehouse`, nucleul `Tms\Warehouse`; are nevoie de Sosiri,
de unde intră marfa, și de Comenzi, pentru care se culege).

- **Drumul mărfii:** recepție (`RECEPTIE`) → raft → zona de expediere (`EXPEDIERE`) →
  încărcată (iese din depozit). Fiecare pas e o mișcare în registru.
- **De unde vine marfa:** la recepția unei sosiri, marfa bună (primită, fără cea
  deteriorată) intră în **zona de recepție** (`RECEPTIE`). Depozitul se înscrie la
  Sosiri ca observator al recepției (`Tms\Inbound\ReceiptObserver`, eticheta
  `inbound.observers`), deci Sosirile nu știu de el; fără modulul pornit, recepția nu
  face stoc. Un produs al unui aviz intră o singură dată.
- **Depozitare** (`/warehouse/putaway`): ce așteaptă în recepție, cu raftul sugerat
  (unde e deja produsul sau primul raft liber, neblocat). Se poate depozita și doar o
  parte.
- **Culegere** (`/warehouse/picking`): comenzile cu produse din ultimele 2 zile
  primesc o **listă de culegere** (butonul „Fă listele de culegere”). Se culeg doar
  liniile comenzii cu cod de produs (SKU) din ERP. Lista ia fiecare produs de pe
  rafturi: întâi stocul cel mai vechi, fără rafturile blocate și fără ce e promis deja
  altor liste. Ce nu ajunge rămâne **lipsă stoc**. Când marfa care lipsea intră între
  timp, lista se completează din stoc, după aceleași reguli: „Caută în stoc” pe listă sau
  „Completează lipsurile” pentru toate (cele mai vechi întâi); un raft găsit pentru un
  produs care se ia deja de acolo se adună la rândul lui. „Culeasă” (cu cantitatea luată de pe
  fiecare raft, implicit tot) mută marfa în zona de expediere. „Încărcată” o scoate din
  depozit, comandă cu comandă; cu modulul Încărcare, se încarcă de obicei pe curse
  (mai jos). Stările listei: De cules → La expediere → Încărcată
  (`Tms\Warehouse\PickStatus`); culegerea și încărcarea intră în istoric.
- **Stoc** (`/warehouse`): pe produs, totalul, cât e în recepție, cât e în zona de
  expediere și pe ce rafturi.
- **Locații** (`/warehouse/locations`): rafturile pe rânduri (codul: rând-coloană-nivel,
  „B-04-2”), libere, ocupate sau blocate. Dintr-o locație blocată (cu motiv) nu se mai
  pune și nu se mai culege.
- **Mișcări** (`/warehouse/moves`): registrul de stoc al zilei: intrările din recepție,
  depozitările, culegerile și încărcările, cu avizul sau comanda și cine le-a făcut.
  Stocul se schimbă doar printr-o mișcare, deodată cu registrul.
- **De rezolvat:** listele cu lipsuri care se pot completa acum din stoc, comenzile fără
  stoc destul (pentru care nu e încă marfă), listele neculese de peste 3 ore, marfa
  care stă în recepție de peste 2 ore, comenzile fără listă de culegere și locațiile
  blocate.
- Nu sunt încă: mutările între rafturi și inventarul.

## Încărcare

Legătura dintre Depozit și Transport (modulul `loading`, nucleul `Tms\Loading`; are
nevoie de Depozit și de Planificare). Planul confirmat seara pleacă a doua zi
dimineață.

- **Încărcare** (`/warehouse/loading`, implicit ultimul plan confirmat, `?date=` pentru
  altă zi): câte o încărcătură pentru fiecare mașină din flotă și pentru fiecare
  transportator din plan, cu comenzile, coletele și starea culegerii fiecărei comenzi.
- **Ordinea încărcării:** la mașini, ultima oprire intră prima, ca prima livrare să fie
  la ușă (coloana # e ordinea de încărcare, Oprirea e locul pe traseu).
- **Stările:** Se culege (mai sunt comenzi neculese sau fără listă) → Gata de încărcare →
  Încărcată (cu ora și omul). „Încărcată” e permis doar când tot e cules; atunci marfa
  comenzilor iese din depozit, iar încărcarea intră în istoric (și fiecare comandă). O
  comandă fără produse din depozit sau încărcată deja din Culegere nu ține încărcătura.
- Fără modulul acesta, Depozitul încarcă pe comandă, din Culegere.

## De rezolvat

Ce trebuie făcut acum, din datele reale ale modulelor pornite: triunghiul din bara
de sus (cu numărul celor critice și al celor de azi) și lista „De rezolvat” de pe
panoul principal. Fiecare rând duce la pagina unde se rezolvă.

| Gravitate | Ce înseamnă | De unde, azi |
|---|---|---|
| Critic | blochează ziua sau un client așteaptă | camioane întârziate, comenzi neplanificate și termenul de confirmare (în ultima oră înainte de termen și după), curse supraîncărcate, expedieri cu probleme |
| Atenție | de rezolvat azi | camioane care așteaptă la poartă, recepții cu diferențe nelămurite, liste de culegere care se pot completa din stoc, comenzi fără stoc destul, liste de culegere neculese de peste 3 ore, marfă în recepție de peste 2 ore, comenzi neplanificate (înainte de ultima oră), expedieri fără AWB din zilele trecute, expedieri fără veste de 3 zile, datele firmei lipsă pentru declarațiile e-Transport de azi |
| De urmărit | de știut | comenzi fără listă de culegere, expedieri întoarse în ultimele 3 zile, locații blocate |

- `GET /api/attention` dă lista și numărătorile; în pagină o citește
  `src/tms/attention.js` (la un minut, la fiecare pagină și la deschiderea
  meniului).
- Un modul spune ce e de rezolvat în el prin `attention()` → clase
  `App\Attention\AttentionSource`, care întorc `Attention` (cheie, gravitate, ce e,
  ce urmează, pagina). Sursele de azi: `ArrivalAttention`, `StockAttention`, `PlanAttention`,
  `ShipmentAttention`, `DeclarationAttention`.

## Date sintetice

Cât timp firma de dezvoltare nu are date reale (sincronizarea cu ERP-ul nu e făcută),
o comandă de consolă o aduce la zi cu date sintetice:

```
php artisan tms:date-sintetice acme                       # până acum (prima dată: ultimele 7 zile)
php artisan tms:date-sintetice acme --zile=14             # prima dată: de acum 14 zile
php artisan tms:date-sintetice acme --pana-la="2026-11-21 12:00"
```

- **Nu șterge nimic:** adaugă doar ce a trecut de la ultima rulare (ține minte în
  tabela `settings`, rândul `synthetic`, pentru fiecare modul). Un modul pornit mai
  târziu își face datele de la începutul datelor sintetice, ca celelalte. Pașii făcuți
  deja nu se refac. Rulată de mai multe ori pe zi, firma arată
  ca una reală: comenzi noi, seara planul confirmat, a doua zi AWB-urile și livrările.
- **Prin aplicație:** fiecare modul își pune datele lui (`Module::synthetic()` →
  `App\Synthetic\SyntheticSource`), prin serviciile din nucleu, cu ceasul la ora
  fiecărui pas. Întâi ce intră (comenzi, flotă), apoi ce fac oamenii și
  transportatorii: dispecerul rezolvă neplanificatele și confirmă planul la 18:30, scrie
  AWB-urile seara; transportatorul trimite stările (câteva cu probleme, câteva
  întoarse, câteva uitate fără AWB). La sosiri, avizele vin cu o zi înainte, iar
  camioanele trec prin poartă, rampă, recepție (unele cu diferențe) și pleacă. În
  depozit (patru rânduri de rafturi, două locații blocate), fiecare recepție se pune pe
  rafturi la ora ei. Fiecare comandă cu produse primește lista de culegere și e culeasă
  în 1–3 ore (înainte, ce lipsea se caută din nou în stoc). Planul confirmat seara se încarcă a doua zi pe curse: mașinile între 06:30
  și 07:30, ce pleacă prin transportatori între 08:00 și 08:45. Fără modulul Încărcare,
  comenzile de dimineață se încarcă seara, celelalte a doua zi dimineață.
  Locațiile și flota se fac doar dacă firma nu are deja. În istoric, acțiunile dispecerului apar pe numele
  primului dispecer al firmei, iar stările de la transportator, pe „Sistem”.
- **Același nomenclator, stoc pe măsura vânzărilor:** avizele și comenzile folosesc
  produsele din `App\Synthetic\Catalog` (cod, denumire, unități, cod vamal, greutate,
  preț, ambalaj), ca marfa care intră să fie și cea care se culege. Avizele aduc din
  fiecare produs cât se vinde pe săptămână (`Catalog::WEEKLY_NET_KG`), plus 15%. Dacă
  se schimbă volumul comenzilor, se schimbă și numărul acesta (testul
  `SyntheticDataTest` pică dacă lipsurile trec de 5% din liste).
- **Depozitul nu pornește gol:** sosirile și depozitul (`App\Synthetic\StartsBeforeSales`)
  încep cu 5 zile înaintea primelor comenzi (`SyntheticData::DAYS_BEFORE_SALES`), ca la o
  firmă care lucra deja.
- **De la zero:** comanda nu șterge nimic. Pentru o firmă refăcută (de pildă după o
  schimbare a generatoarelor), se golesc întâi tabelele cu activitatea ei (comenzi,
  planuri, expedieri, sosiri, stoc, culegere, încărcări, istoric) și rândul `synthetic` din
  `settings`. Utilizatorii, setările, flota și locațiile rămân.
- **Aceleași date pentru aceeași firmă:** programul fiecărei zile și clienții (cu CUI
  valid) se trag din identificatorul firmei, deci o zi completată în mai multe
  rulări iese la fel.
- **Nu rulează în producție** și nu există în aplicație (niciun buton, niciun API).
  Testele aplicației au datele lor fixe; comanda are testul ei (`SyntheticDataTest`).

## Navigare fără reîncărcare

Linkurile interne și formularele GET se deschid fără reîncărcarea paginii
(`src/navigator.js`). Se înlocuiesc doar conținutul, titlul, bara de sus, taburile
și tema, iar planul rămâne încărcat între pagini. Din cod se navighează cu
`visit(href)`; după fiecare pagină, pe `document` vine evenimentul `tms:navigated`.

- O pagină nouă: modulul ei JS e `src/pages/<nume>.js` (îl găsește singur
  navigatorul, după `<div data-module="nume">`).
- `mount(el, page)` primește `page`. Prin el trec timerele (`page.every`),
  ascultătorii de pe `window`/`document` (`page.on`), abonările și tot ce trebuie
  oprit (`page.cleanup`). `page.guard(() => mesaj | null)` cere confirmare la
  modificări nesalvate.
- Se deschid normal: API, foi de print, descărcări, login/logout, formulare POST,
  linkurile cu `data-reload` sau `target`.

## Deploy (după o actualizare)

```
composer install --no-dev --optimize-autoloader
npm ci && npm run build
php artisan migrate --force            # baza centrală
php artisan tenants:migrate --force    # bazele firmelor
php artisan config:cache && php artisan route:cache && php artisan view:cache
```

- **Domenii:** `TENANCY_CENTRAL_DOMAINS` conține domeniul platformei. Firmele au
  nevoie de DNS și de un certificat wildcard (`*.domeniu`), de exemplu în Traefik.
- **Baza de date:** utilizatorul PostgreSQL trebuie să poată crea baze (`CREATEDB`),
  ca înrolarea unei firme să-i creeze baza.
- **Cozi:** cât timp `QUEUE_CONNECTION=database`, rulează un worker
  (`php artisan queue:work`).

## Teste

```
php artisan test
composer analyse        # PHPStan (Larastan), nivelul din phpstan.neon
```

- **CI** (`.github/workflows/ci.yml`) rulează la fiecare push și pull request:
  PHPStan, apoi toate testele pe PostgreSQL 17, pe PHP 8.4 (minimul din
  `composer.json`) și 8.5. Construiește și interfața, pentru că paginile cer
  fișierele Vite.
- PHPStan e la nivelul 6, cu 0 erori, fără baseline. Nivelul crește doar când
  codul trece de nivelul nou fără erori ignorate.
- PHP: cel puțin 8.4.1 (dependențele Symfony 8 din `composer.lock`).

- Toate testele folosesc aceleași date fixe: 3 dube și comenzile din 12–18.11.2026,
  în `tests/Support/fixtures/`, cu ceasul oprit la 18.11.2026, 17:00. Sunt doar
  pentru teste, aplicația nu le încarcă niciodată.
- `tests/Unit` testează nucleul în memorie, plus testul de arhitectură.
- `tests/Characterization` compară comportamentul cu `tests/Support/golden/`.
  Rulează pe PostgreSQL (`tms_testing_core`).
- `tests/Integration` verifică repository-urile pe PostgreSQL (aceeași bază).
- `tests/Feature` face cereri HTTP pe o firmă de test (`test.localhost`, baza
  `tms_firma_test`, cu baza centrală `tms_testing`): pagini, API, acces, aspect,
  izolarea firmelor.

Testul în browser al navigării are nevoie de aplicația pornită, de Chrome și de un
administrator al unei firme care are comenzi și flotă:

```
TMS_URL=http://acme.localhost:8000 TMS_EMAIL=… TMS_PASSWORD=… npm run test:e2e
```
