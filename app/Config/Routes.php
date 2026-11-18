<?php

use CodeIgniter\Router\RouteCollection;

/** @var RouteCollection $routes */
$routes->get('/', 'Home::index');

// Autentificare (CodeIgniter Shield): doar login și logout; conturile le face un administrator
service('auth')->routes($routes, ['except' => ['register', 'magic-link', 'auth-actions']]);

// Operațiuni
$routes->get('comenzi', 'Comenzi::index');
$routes->post('comenzi/simuleaza', 'Comenzi::simulate');
$routes->get('planificare', 'Planificare::index');
$routes->get('curse', 'Curse::index');

// Flotă
$routes->get('vehicule', 'Vehicule::index');

// Administrare
$routes->get('setari', 'Setari::index');
$routes->get('aspect', 'Aspect::index');

// API (JSON) — folosit de paginile cu planificare
$routes->group('api', ['namespace' => 'App\Controllers\Api'], static function ($routes) {
    $routes->get('comenzi', 'Comenzi::index');

    $routes->get('plan', 'Plan::index');
    $routes->post('plan/mutari', 'Plan::move');
    $routes->delete('plan/mutari', 'Plan::clearMoves');
    $routes->post('plan/confirmare', 'Plan::confirm');

    $routes->get('setari', 'Setari::show');
    $routes->put('setari', 'Setari::update', ['filter' => 'apiauth:setari.schimba']);
    $routes->delete('setari', 'Setari::reset', ['filter' => 'apiauth:setari.schimba']);
    $routes->post('setari/logo', 'Setari::uploadLogo', ['filter' => 'apiauth:setari.schimba']);
    $routes->delete('setari/logo', 'Setari::deleteLogo', ['filter' => 'apiauth:setari.schimba']);

    $routes->get('aspect', 'Aspect::show');
    $routes->post('aspect/previzualizare', 'Aspect::preview');
    $routes->put('aspect', 'Aspect::update', ['filter' => 'apiauth:setari.schimba']);
    $routes->delete('aspect', 'Aspect::reset', ['filter' => 'apiauth:setari.schimba']);

    $routes->get('rute', 'Rute::index');
    $routes->get('colete', 'Colete::index');
    $routes->get('colete/(:segment)/(:num)', 'Colete::show/$1/$2');
    $routes->put('colete/(:segment)/(:num)', 'Colete::update/$1/$2');
    $routes->delete('colete/(:segment)/(:num)', 'Colete::reset/$1/$2');

    $routes->post('demo/reset', 'Demo::reset', ['filter' => 'apiauth:demo.reset']);
});

// RO e-Transport: declarațiile pentru cursa unei dube
$routes->get('etransport/(:segment)/rezumat', 'Declaratii::summary/$1');
$routes->get('etransport/(:segment)/xml/(:segment)', 'Declaratii::xml/$1/$2');
$routes->get('etransport/(:segment)/zip', 'Declaratii::zip/$1');

// Foile din tiplă (câte una pe colet), gata de printat
$routes->get('etichete/comanda/(:segment)', 'Etichete::order/$1');
$routes->get('etichete/cursa/(:segment)', 'Etichete::trip/$1');
$routes->get('colet/(:segment)/(:num)', 'Etichete::parcel/$1/$2');
$routes->post('colet/(:segment)/(:num)/previzualizare', 'Etichete::preview/$1/$2');
$routes->get('foi-colete', 'FoiColete::index');

// Logo-ul firmei (încărcat din Setări)
$routes->get('logo-firma', 'Firma::logo');
