<?php

namespace App\Controllers;

/**
 * Aspect: tema, culoarea de accent, colțurile, fontul și bara laterală.
 * Le schimbă administratorul; ceilalți le văd.
 */
class Aspect extends BaseController
{
    public function index(): string
    {
        return view('aspect/index', ['title' => 'Aspect']);
    }
}
