<?php

namespace App\Controllers;

class Curieri extends BaseController
{
    public function index(): string
    {
        return view('curieri/index', ['title' => 'Curieri']);
    }
}
