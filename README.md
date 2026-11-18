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

## Deploy (după o actualizare)

```
composer install --no-dev
npm ci && npm run build
php spark migrate --all
```

- Prima dată pe server: creezi un administrator cu `php spark shield:user create … -g admin`.
- În spatele HTTPS (Traefik), pune în `.env`: `cookie.secure = true`.

## Teste

```
vendor/bin/phpunit --no-coverage
```

Detalii despre testele de caracterizare și despre referințele din
`tests/_support/golden/` sunt în [`core/README.md`](core/README.md#testele).
