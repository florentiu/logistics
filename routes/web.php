<?php

use Illuminate\Support\Facades\Route;

// Domeniile platformei (nu ale unei firme). Firmele: <firma>.<domeniu> (routes/tenant.php).
Route::view('/', 'central', ['title' => 'Platforma TMS']);
