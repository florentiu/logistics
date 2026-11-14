<?php

namespace App\Controllers\Api;

use App\Controllers\BaseController;
use App\Libraries\DemoData;
use App\Libraries\Planning;
use CodeIgniter\HTTP\ResponseInterface;

/**
 * GET    /api/setari   setările planificării + opțiunile pentru formular
 * PUT    /api/setari   salvează (422 cu erori pe câmp dacă ceva nu e valid)
 * DELETE /api/setari   revine la valorile implicite
 */
class Setari extends BaseController
{
    public function show(): ResponseInterface
    {
        $planning = new Planning();
        $planning->ensureDemoData();

        return $this->response->setJSON([
            'settings' => $planning->settings(),
            'cities'   => DemoData::cityNames(),
            'zones'    => DemoData::ZONES,
            'fleet'    => $planning->fleet(),
        ]);
    }

    public function update(): ResponseInterface
    {
        $planning           = new Planning();
        [$settings, $errors] = $planning->validateSettings($this->request->getJSON(true) ?? []);

        if ($errors) {
            return $this->response->setStatusCode(422)->setJSON(['error' => 'Verifică valorile marcate.', 'errors' => $errors]);
        }

        $planning->saveSettings($settings);

        return $this->show();
    }

    public function reset(): ResponseInterface
    {
        (new Planning())->resetSettings();

        return $this->show();
    }
}
