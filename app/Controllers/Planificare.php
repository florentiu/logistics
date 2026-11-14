<?php

namespace App\Controllers;

class Planificare extends BaseController
{
    public function index(): string
    {
        return view('planificare/index', ['title' => 'Planificare']);
    }
}
