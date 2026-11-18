<?php

namespace App\Controllers\Api;

use App\Controllers\BaseController;
use CodeIgniter\HTTP\ResponseInterface;
use Tms\Geo\Locations;

/**
 * GET    /api/setari   setările planificării + opțiunile pentru formular
 * PUT    /api/setari   salvează (422 cu erori pe câmp dacă ceva nu e valid)
 * DELETE /api/setari   revine la valorile implicite
 */
class Setari extends BaseController
{
    public function show(): ResponseInterface
    {
        $planning = service('planService');

        return $this->response->setJSON([
            'settings' => $planning->settings(),
            'cities'   => Locations::cityNames(),
            'zones'    => Locations::ZONES,
            'fleet'    => $planning->fleet(),
        ]);
    }

    public function update(): ResponseInterface
    {
        $planning           = service('planService');
        [$settings, $errors] = $planning->validateSettings($this->request->getJSON(true) ?? []);

        if ($errors) {
            return $this->response->setStatusCode(422)->setJSON(['error' => 'Verifică valorile marcate.', 'errors' => $errors]);
        }

        $planning->saveSettings($settings);

        return $this->show();
    }

    public function reset(): ResponseInterface
    {
        service('planService')->resetSettings();

        return $this->show();
    }

    /** POST /api/setari/logo (multipart, câmpul „logo”) — PNG, JPG sau WebP, cel mult 2 MB. */
    public function uploadLogo(): ResponseInterface
    {
        $file  = $this->request->getFile('logo');
        $types = ['image/png' => 'png', 'image/jpeg' => 'jpg', 'image/webp' => 'webp'];

        if (! $file || ! $file->isValid()) {
            return $this->fail('Alege o imagine.');
        }
        if ($file->getSize() > 2 * 1024 * 1024) {
            return $this->fail('Imaginea e prea mare (cel mult 2 MB).');
        }
        $mime = $file->getMimeType();
        $info = @getimagesize($file->getTempName());
        if (! isset($types[$mime]) || ! $info || ($info['mime'] ?? '') !== $mime) {
            return $this->fail('Logo-ul trebuie să fie PNG, JPG sau WebP.');
        }
        if ($info[0] > 4000 || $info[1] > 4000) {
            return $this->fail('Imaginea e prea mare (cel mult 4000 × 4000 px).');
        }

        $name = 'logo-firma.' . $types[$mime];
        foreach (glob(WRITEPATH . 'uploads/logo-firma.*') ?: [] as $old) {
            unlink($old);
        }
        $file->move(WRITEPATH . 'uploads', $name, true);
        service('planService')->setLogo($name);

        return $this->show();
    }

    /** DELETE /api/setari/logo */
    public function deleteLogo(): ResponseInterface
    {
        foreach (glob(WRITEPATH . 'uploads/logo-firma.*') ?: [] as $old) {
            unlink($old);
        }
        service('planService')->setLogo('');

        return $this->show();
    }

    private function fail(string $message): ResponseInterface
    {
        return $this->response->setStatusCode(422)->setJSON(['error' => $message]);
    }
}
