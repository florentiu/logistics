<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Infrastructure\LogoFiles;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Tms\Geo\Locations;
use Tms\Planning\PlanService;
use Tms\Settings\SettingsForm;
use Tms\Settings\SettingsStore;
use Tms\Shared\Secrets;
use Tms\Transport\Carrier;

/**
 * GET    /api/settings         setările planificării + opțiunile pentru formular
 * PUT    /api/settings         salvează (422 cu erori pe câmp dacă ceva nu e valid)
 * DELETE /api/settings         revine la valorile implicite
 * POST   /api/settings/logo    PNG, JPG sau WebP, cel mult 2 MB (câmpul „logo”)
 * DELETE /api/settings/logo
 */
class SettingsController extends Controller
{
    public function show(PlanService $planning, Secrets $secrets): JsonResponse
    {
        $apiKeys = [];
        foreach ($planning->settings()->rules->carriers->list as $carrier) {
            $apiKeys[$carrier->id] = $secrets->get($carrier->secretKey()) !== null; // doar dacă există, niciodată cheia
        }

        return $this->json([
            'settings' => $planning->settings()->toArray(),
            'cities'   => Locations::cityNames(),
            'zones'    => Locations::ZONES,
            'fleet'    => $planning->fleet(),
            'carrier'  => ['integrations' => Carrier::INTEGRATIONS, 'colors' => Carrier::COLORS, 'apiKeys' => $apiKeys],
        ]);
    }

    public function update(Request $request, PlanService $planning, Secrets $secrets): JsonResponse
    {
        $form   = SettingsForm::submit($request->json()->all(), $planning->settings());
        $errors = $form->errors();

        // cheile API vin în același formular, dar se păstrează criptate, separat (rândul i → transportatorul i)
        $rows = array_values(is_array($request->json('carriers')) ? $request->json('carriers') : []);
        $keys = array_map(static fn ($row) => is_array($row) ? trim((string) ($row['apiKey'] ?? '')) : '', $rows);
        if (! $errors) {
            foreach ($form->settings()->rules->carriers->list as $i => $carrier) {
                if ($carrier->integration === 'innoship' && ($keys[$i] ?? '') === '' && $secrets->get($carrier->secretKey()) === null) {
                    $errors["carriers.{$i}.apiKey"] = 'Pune cheia API de la Innoship.';
                }
            }
        }
        if ($errors) {
            return $this->json(['error' => 'Verifică valorile marcate.', 'errors' => $errors], 422);
        }

        $settings = $form->settings();
        $planning->saveSettings($settings);
        foreach ($settings->rules->carriers->list as $i => $carrier) {
            if (($keys[$i] ?? '') !== '') {
                $secrets->set($carrier->secretKey(), $keys[$i]);
            }
        }

        return $this->show($planning, $secrets);
    }

    public function reset(PlanService $planning, Secrets $secrets): JsonResponse
    {
        $planning->resetSettings();

        return $this->show($planning, $secrets);
    }

    public function uploadLogo(Request $request, PlanService $planning, SettingsStore $settings, LogoFiles $files): JsonResponse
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
        if (! isset($types[$mime]) || $info === false || $info['mime'] !== $mime) {
            return $this->json(['error' => 'Logo-ul trebuie să fie PNG, JPG sau WebP.'], 422);
        }
        if ($info[0] > 4000 || $info[1] > 4000) {
            return $this->json(['error' => 'Imaginea e prea mare (cel mult 4000 × 4000 px).'], 422);
        }
        $settings->setLogo($files->store($file, $types[$mime]));

        return $this->show($planning, app(Secrets::class));
    }

    public function deleteLogo(PlanService $planning, SettingsStore $settings, LogoFiles $files): JsonResponse
    {
        $files->delete();
        $settings->setLogo('');

        return $this->show($planning, app(Secrets::class));
    }
}
