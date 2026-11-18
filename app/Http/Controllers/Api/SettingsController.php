<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Infrastructure\LogoFiles;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Tms\Geo\Locations;
use Tms\Planning\PlanService;

/**
 * GET    /api/setari         setările planificării + opțiunile pentru formular
 * PUT    /api/setari         salvează (422 cu erori pe câmp dacă ceva nu e valid)
 * DELETE /api/setari         revine la valorile implicite
 * POST   /api/setari/logo    PNG, JPG sau WebP, cel mult 2 MB (câmpul „logo”)
 * DELETE /api/setari/logo
 */
class SettingsController extends Controller
{
    public function show(PlanService $planning): JsonResponse
    {
        return $this->json([
            'settings' => $planning->settings(),
            'cities'   => Locations::cityNames(),
            'zones'    => Locations::ZONES,
            'fleet'    => $planning->fleet(),
        ]);
    }

    public function update(Request $request, PlanService $planning): JsonResponse
    {
        [$settings, $errors] = $planning->validateSettings($request->json()->all());
        if ($errors) {
            return $this->json(['error' => 'Verifică valorile marcate.', 'errors' => $errors], 422);
        }
        $planning->saveSettings($settings);

        return $this->show($planning);
    }

    public function reset(PlanService $planning): JsonResponse
    {
        $planning->resetSettings();

        return $this->show($planning);
    }

    public function uploadLogo(Request $request, PlanService $planning, LogoFiles $files): JsonResponse
    {
        $file  = $request->file('logo');
        $types = ['image/png' => 'png', 'image/jpeg' => 'jpg', 'image/webp' => 'webp'];

        if (! $file || ! $file->isValid()) {
            return $this->json(['error' => 'Alege o imagine.'], 422);
        }
        if ($file->getSize() > 2 * 1024 * 1024) {
            return $this->json(['error' => 'Imaginea e prea mare (cel mult 2 MB).'], 422);
        }
        $mime = $file->getMimeType();
        $info = @getimagesize($file->getRealPath());
        if (! isset($types[$mime]) || ! $info || ($info['mime'] ?? '') !== $mime) {
            return $this->json(['error' => 'Logo-ul trebuie să fie PNG, JPG sau WebP.'], 422);
        }
        if ($info[0] > 4000 || $info[1] > 4000) {
            return $this->json(['error' => 'Imaginea e prea mare (cel mult 4000 × 4000 px).'], 422);
        }
        $planning->setLogo($files->store($file, $types[$mime]));

        return $this->show($planning);
    }

    public function deleteLogo(PlanService $planning, LogoFiles $files): JsonResponse
    {
        $files->delete();
        $planning->setLogo('');

        return $this->show($planning);
    }
}
