<?php

namespace App\Controllers;

class Soferi extends BaseController
{
    public function index(): string
    {
        return view('soferi/index', ['title' => 'Șoferi']);
    }
}
