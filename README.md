# TMS

Sistem de management al transportului: comenzile zilei, planificarea pe trasee
(flota proprie, platformă de curierat, curier), cursele pe hartă, încărcarea dubelor
în 3D, foile pentru colete și declarațiile RO e-Transport.

- Logica e în [`core/`](core/README.md) (namespace `Tms\`), fără framework.
- Stratul web e CodeIgniter 4 (`app/`), cu autentificarea prin CodeIgniter Shield.
- Interfața e în `src/` (Vite, Bootstrap, Leaflet, three.js).

## Pornire locală

```
composer install
npm install && npm run build
php spark migrate --all
php spark shield:user create -n nume -e email@firma.ro -g admin   # cere parola
php spark serve                                                   # http://localhost:8080
```

- La prima cerere, dacă baza e goală, se pun datele demo.
- Distanțele reale vin de la serverul de rutare: `npm run routing:setup`, apoi
  `docker compose up -d osrm`. Fără el, distanțele sunt estimate.
- Numele firmei se completează în Setări (e nevoie de el pentru e-Transport).

## Utilizatori

- Conturile le face un administrator, cu
  `php spark shield:user create -n nume -e email -g admin|dispecer`.
  Nu există înregistrare publică.
- **dispecer** (grupul implicit): planificare, curse, vehicule, foi pentru colete,
  e-Transport. Setările le vede, dar nu le poate schimba.
- **admin**: tot ce face dispecerul, plus Setările (firma, logo, regulile
  planificării) și regenerarea datelor demo.
- Alte comenzi utile: `shield:user list`, `password -e email`, `addgroup -e email -g admin`,
  `deactivate -e email`.

Paginile cer autentificare. API-ul (`/api/*`) răspunde cu 401/403 în JSON, iar
paginile duc singure la login când sesiunea expiră. Cererile care modifică date au
nevoie de tokenul CSRF: formularele folosesc `csrf_field()`, iar `fetch` folosește
`X-CSRF-TOKEN` din `<meta name="csrf-token">`, prin `http()` din `src/tms/format.js`.

## Aspect (design personalizabil)

Designul se schimbă din aplicație, fără build: **Administrare → Aspect** (doar
administratorul). Acolo alegi:

- **Tema:** Grafit (implicită), Oxid, Pădure sau Cărbune (închisă).
- **Culoarea de accent.**
- **Colțurile:** drepte, discrete sau ușor rotunjite.
- **Fontul:** IBM Plex Sans sau fontul sistemului.
- **Bara laterală:** deschisă sau închisă.

Schimbările se văd pe loc și se păstrează după „Salvează aspectul”. Sigla firmei
din Setări apare în meniu și la autentificare.

Cum funcționează:

- Toate culorile, colțurile și fonturile sunt variabile CSS (`--tms-*`). Valorile
  implicite sunt în `src/styles/_tokens.scss`, iar Bootstrap și harta sunt legate
  de ele în `src/styles/_skin.scss`.
- Serverul pune tema aleasă în fiecare pagină (`app/Appearance/`). JS-ul și scena
  3D citesc aceleași variabile (`token()` din `src/tms/format.js`).
- O temă nouă înseamnă o intrare în `app/Appearance/Themes.php`, cu toate tokenurile.
  Apare singură în pagina Aspect.
- Regulile: fără umbre, colțuri drepte implicit, accentul se folosește cu măsură.
  Culoarea vine din date (metode de transport, curse).
- Testul `tests/unit/AppearanceTest.php` verifică că valorile din CSS și tema
  implicită de pe server sunt aceleași.

## Deploy (după o actualizare)

```
composer install --no-dev
npm ci && npm run build
php spark migrate --all
```

- Prima dată pe server: creezi un administrator cu `php spark shield:user create … -g admin`.
- În spatele HTTPS (Traefik), pune în `.env`: `cookie.secure = true`.

## Navigare fără reîncărcare

Linkurile interne și formularele GET (filtrele din Comenzi) se deschid fără
reîncărcarea paginii (`src/navigator.js`). Se înlocuiesc doar conținutul, titlul,
meniul și tema, iar planul rămâne încărcat între pagini. Înapoi/Înainte merg normal.

- O pagină nouă are nevoie de un modul în `src/pages/` și de o intrare în `MODULES`
  din navigator. `mount(el, page)` primește `page`: timerele (`page.every`),
  ascultătorii de pe `window`/`document` (`page.on`), abonările și tot ce trebuie
  oprit (`page.cleanup`) trec prin el. Navigatorul le oprește la plecare.
- Modificările nesalvate: `page.guard(() => mesaj | null)` cere confirmare înainte
  de plecare.
- Se deschid normal, cu reîncărcare: API, foi de print, descărcări, login/logout,
  formularele POST și linkurile cu `data-reload` sau `target`.

## Teste

```
vendor/bin/phpunit --no-coverage
```

Testul în browser al navigării are nevoie de aplicația pornită, de un administrator
și de Chrome:

```
TMS_URL=http://localhost:8080 TMS_EMAIL=… TMS_PASSWORD=… npm run test:e2e
```

Detalii despre testele de caracterizare și despre referințele din
`tests/_support/golden/` sunt în [`core/README.md`](core/README.md#testele).
