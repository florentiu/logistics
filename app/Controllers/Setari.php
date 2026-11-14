<?php

namespace App\Controllers;

class Setari extends BaseController
{
    public function index(): string
    {
        return view('setari/index', ['title' => 'Setări']);
    }
}
