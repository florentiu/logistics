<?php

namespace App\Controllers;

class Vehicule extends BaseController
{
    public function index(): string
    {
        return view('vehicule/index', ['title' => 'Vehicule']);
    }
}
