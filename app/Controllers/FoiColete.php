<?php

namespace App\Controllers;

/**
 * Foi colete: alegi fiecare colet, îi vezi foaia din tiplă și o printezi.
 */
class FoiColete extends BaseController
{
    public function index(): string
    {
        return view('foi-colete/index', ['title' => 'Foi colete']);
    }
}
