<?php

namespace App\Controllers;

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
        $file = service('planService')->settings()['company']['logoFile'] ?? '';
        $path = service('logoFiles')->path($file);
        $type = self::TYPES[pathinfo($file, PATHINFO_EXTENSION)] ?? null;

        if (! $type || $path === null) {
            throw PageNotFoundException::forPageNotFound('Nu e încărcat niciun logo.');
        }

        return $this->response
            ->setContentType($type)
            ->setHeader('X-Content-Type-Options', 'nosniff')
            ->setHeader('Cache-Control', 'public, max-age=31536000') // adresa are ?v=versiune
            ->setBody(file_get_contents($path));
    }
}
