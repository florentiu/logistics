<?php

namespace App\Http\Controllers;

use App\Infrastructure\LogoFiles;
use Symfony\Component\HttpFoundation\Response;
use Tms\Settings\SettingsStore;

/** GET /company-logo: logo-ul încărcat din Setări (meniu, autentificare, dube). */
class CompanyLogoController extends Controller
{
    private const TYPES = ['png' => 'image/png', 'jpg' => 'image/jpeg', 'webp' => 'image/webp'];

    public function __invoke(SettingsStore $settings, LogoFiles $files): Response
    {
        $file = $settings->load()->company->logoFile;
        $path = $files->path($file);
        $type = self::TYPES[pathinfo($file, PATHINFO_EXTENSION)] ?? null;
        abort_unless($type && $path !== null, 404, 'Nu e încărcat niciun logo.');

        return response(file_get_contents($path), 200, [
            'Content-Type'           => $type,
            'X-Content-Type-Options' => 'nosniff',
            'Cache-Control'          => 'public, max-age=31536000', // adresa are ?v=versiune
        ]);
    }
}
