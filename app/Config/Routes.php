<?php

use CodeIgniter\Router\RouteCollection;

/** @var RouteCollection $routes */
$routes->get('/', 'Home::index');

// Operațiuni
$routes->get('comenzi', 'Comenzi::index');
$routes->post('comenzi/simuleaza', 'Comenzi::simulate');
$routes->get('planificare', 'Planificare::index');
$routes->get('curse', 'Curse::index');
$routes->get('urmarire', 'Urmarire::index');

// Flotă
$routes->get('vehicule', 'Vehicule::index');
$routes->get('soferi', 'Soferi::index');

// Parteneri
$routes->get('clienti', 'Clienti::index');
$routes->get('curieri', 'Curieri::index');

// Administrare
$routes->get('setari', 'Setari::index');

// API (JSON) — folosit de paginile cu planificare
$routes->group('api', ['namespace' => 'App\Controllers\Api'], static function ($routes) {
    $routes->get('comenzi', 'Comenzi::index');

    $routes->get('plan', 'Plan::index');
    $routes->post('plan/mutari', 'Plan::move');
    $routes->delete('plan/mutari', 'Plan::clearMoves');
    $routes->post('plan/confirmare', 'Plan::confirm');

    $routes->get('setari', 'Setari::show');
    $routes->put('setari', 'Setari::update');
    $routes->delete('setari', 'Setari::reset');

    $routes->post('demo/reset', 'Demo::reset');
});
