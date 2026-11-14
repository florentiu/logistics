<?php

namespace App\Controllers;

class Clienti extends BaseController
{
    public function index(): string
    {
        return view('clienti/index', ['title' => 'Clienți']);
    }
}
