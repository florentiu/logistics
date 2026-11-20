<?php

namespace App\Modules\Platform\Http;

use App\Http\Controllers\Controller;
use App\Modules\Modules;
use App\Navigation\Navigation;
use Illuminate\Http\RedirectResponse;
use Illuminate\View\View;

/**
 * Pagina principală (/): a primului modul pornit care are una (panoul planificării).
 * Dacă niciun modul pornit nu are, duce la prima pagină din navigare.
 */
class HomeController extends Controller
{
    public function __invoke(Modules $modules, Navigation $navigation): View|RedirectResponse
    {
        $home = $modules->home();
        if ($home !== null) {
            return view($home, ['title' => 'Panou principal']);
        }

        return redirect(url($navigation->firstPage()->url ?? 'settings'));
    }
}
