<?php

namespace App\Controllers;

class Urmarire extends BaseController
{
    public function index(): string
    {
        return view('urmarire/index', ['title' => 'Urmărire']);
    }
}
