<?php

namespace App\Controllers;

use App\Libraries\Planning;
use CodeIgniter\Exceptions\PageNotFoundException;
use CodeIgniter\HTTP\ResponseInterface;

/**
 * GET /logo-firma — logo-ul încărcat din Setări (pentru dubele din Vehicule).
 */
class Firma extends BaseController
{
    private const TYPES = ['png' => 'image/png', 'jpg' => 'image/jpeg', 'webp' => 'image/webp'];

    public function logo(): ResponseInterface
    {
        $file = (new Planning())->settings()['company']['logoFile'] ?? '';
        $path = WRITEPATH . 'uploads/' . basename($file);
        $type = self::TYPES[pathinfo($file, PATHINFO_EXTENSION)] ?? null;

        if ($file === '' || ! $type || ! is_file($path)) {
            throw PageNotFoundException::forPageNotFound('Nu e încărcat niciun logo.');
        }

        return $this->response
            ->setContentType($type)
            ->setHeader('X-Content-Type-Options', 'nosniff')
            ->setHeader('Cache-Control', 'public, max-age=31536000') // adresa are ?v=versiune
            ->setBody(file_get_contents($path));
    }
}
