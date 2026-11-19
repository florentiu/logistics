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
- Migrările unei firme sunt în `database/migrations/tenant/`. Pentru toate firmele:
  `php artisan tenants:migrate`.
- Un domeniu fără firmă răspunde cu 404.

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

## Utilizatori

- Conturile le face un administrator:
  `php artisan tms:utilizator <firma> <email> --nume="…" --rol=admin|dispecer`.
  Nu există înregistrare publică.
- **dispecer:** planificare, curse, vehicule, foi pentru colete, e-Transport, istoric. Setările
  și Aspectul le vede, dar nu le poate schimba.
- **admin:** tot ce face dispecerul, plus Setările și Aspectul (Gate-ul din
  `AppServiceProvider`).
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

- **Tema:** Grafit (implicită), Oxid, Pădure sau Cărbune (închisă).
- **Culoarea de accent.**
- **Colțurile:** drepte, discrete sau ușor rotunjite.
- **Fontul:** IBM Plex Sans sau fontul sistemului.
- **Bara laterală:** deschisă sau închisă.

Schimbările se văd pe loc și se păstrează după „Salvează aspectul”, separat pentru
fiecare firmă. Sigla firmei din Setări apare în meniu și la autentificare.

Cum funcționează:

- Toate culorile, colțurile și fonturile sunt variabile CSS (`--tms-*`). Valorile
  implicite sunt în `src/styles/_tokens.scss`, iar Bootstrap și harta sunt legate
  de ele în `src/styles/_skin.scss`.
- Serverul pune tema firmei în fiecare pagină (`app/Appearance/`). JS-ul și scena
  3D citesc aceleași variabile (`token()` din `src/tms/format.js`).
- O temă nouă înseamnă o intrare în `app/Appearance/Themes.php`, cu toate tokenurile.
- Regulile: fără umbre, colțuri drepte implicit, accentul se folosește cu măsură.
  Culoarea vine din date (metode de transport, curse).

## Navigare fără reîncărcare

Linkurile interne și formularele GET se deschid fără reîncărcarea paginii
(`src/navigator.js`). Se înlocuiesc doar conținutul, titlul, meniul și tema, iar
planul rămâne încărcat între pagini.

- O pagină nouă are nevoie de un modul în `src/pages/` și de o intrare în `MODULES`
  din navigator.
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
