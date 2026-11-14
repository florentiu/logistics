<?php

namespace App\Controllers;

class Curse extends BaseController
{
    public function index(): string
    {
        return view('curse/index', ['title' => 'Curse']);
    }
}
