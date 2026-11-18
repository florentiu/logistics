<?php

namespace App\Http\Controllers\Api;

use App\Appearance\Appearance;
use App\Appearance\Themes;
use App\Http\Controllers\Controller;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;

/**
 * GET    /api/appearance                 aspectul salvat + variantele pentru formular
 * POST   /api/appearance/preview  tokenurile pentru alegerile trimise (fără să le salveze)
 * PUT    /api/appearance                 salvează (doar administratorul)
 * DELETE /api/appearance                 revine la aspectul implicit (doar administratorul)
 */
class AppearanceController extends Controller
{
    public function show(Appearance $appearance): JsonResponse
    {
        $settings = $appearance->settings();

        return $this->json([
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

    public function preview(Request $request): JsonResponse
    {
        [$settings, $errors] = Appearance::clean($request->json()->all());

        return $errors
            ? $this->json(['error' => 'Verifică valorile marcate.', 'errors' => $errors], 422)
            : $this->json(['tokens' => Appearance::tokens($settings), 'scheme' => Themes::PRESETS[$settings['theme']]['tokens']['scheme']]);
    }

    public function update(Request $request, Appearance $appearance): JsonResponse
    {
        [$settings, $errors] = Appearance::clean($request->json()->all());
        if ($errors) {
            return $this->json(['error' => 'Verifică valorile marcate.', 'errors' => $errors], 422);
        }
        $appearance->save($settings);

        return $this->show($appearance);
    }

    public function reset(Appearance $appearance): JsonResponse
    {
        $appearance->reset();

        return $this->show($appearance);
    }
}
