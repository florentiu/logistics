<?php

namespace App\Controllers\Api;

use App\Appearance\Appearance;
use App\Appearance\Themes;
use App\Controllers\BaseController;
use CodeIgniter\HTTP\ResponseInterface;

/**
 * GET    /api/aspect                 aspectul salvat + variantele pentru formular
 * POST   /api/aspect/previzualizare  tokenurile pentru alegerile trimise (fără să le salveze)
 * PUT    /api/aspect                 salvează (doar administratorul)
 * DELETE /api/aspect                 revine la aspectul implicit (doar administratorul)
 */
class Aspect extends BaseController
{
    public function show(): ResponseInterface
    {
        $settings = service('appearance')->settings();

        return $this->response->setJSON([
            'appearance' => $settings,
            'tokens'     => Appearance::tokens($settings),
            'themes'     => array_map(static fn ($id, $t) => [
                'id'     => $id,
                'title'  => $t['title'],
                'note'   => $t['note'],
                'scheme' => $t['tokens']['scheme'],
                'swatch' => array_map(static fn ($k) => $t['tokens'][$k], ['bg', 'surface', 'ink', 'accent', 'flota', 'platforma', 'curier', 'neplanificat']),
            ], array_keys(Themes::PRESETS), Themes::PRESETS),
            'radii'    => array_map(static fn ($r) => $r['title'], Themes::RADII),
            'fonts'    => array_map(static fn ($f) => $f['title'], Themes::FONTS),
            'sidebars' => Themes::SIDEBARS,
        ]);
    }

    public function preview(): ResponseInterface
    {
        [$settings, $errors] = Appearance::clean($this->request->getJSON(true) ?? []);

        return $errors
            ? $this->response->setStatusCode(422)->setJSON(['error' => 'Verifică valorile marcate.', 'errors' => $errors])
            : $this->response->setJSON(['tokens' => Appearance::tokens($settings), 'scheme' => Themes::PRESETS[$settings['theme']]['tokens']['scheme']]);
    }

    public function update(): ResponseInterface
    {
        [$settings, $errors] = Appearance::clean($this->request->getJSON(true) ?? []);
        if ($errors) {
            return $this->response->setStatusCode(422)->setJSON(['error' => 'Verifică valorile marcate.', 'errors' => $errors]);
        }
        service('appearance')->save($settings);

        return $this->show();
    }

    public function reset(): ResponseInterface
    {
        service('appearance')->reset();

        return $this->show();
    }
}
