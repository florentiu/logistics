<?php

/**
 * Legătura dintre CodeIgniter și Vite.
 *
 * - Dev (`npm run dev` pornit): există fișierul public/hot, deci încărcăm
 *   scripturile direct de pe serverul Vite, cu reload automat.
 * - Producție (`npm run build`): citim public/build/.vite/manifest.json
 *   și scoatem <link> și <script> către fișierele compilate.
 */
if (! function_exists('vite')) {
    function vite(string $entry = 'src/main.js'): string
    {
        $hotFile = FCPATH . 'hot';

        if (is_file($hotFile)) {
            $server = rtrim(trim((string) file_get_contents($hotFile)), '/');

            return '<script type="module" src="' . esc($server . '/@vite/client', 'attr') . '"></script>' . "\n"
                . '<script type="module" src="' . esc($server . '/' . $entry, 'attr') . '"></script>';
        }

        static $manifest = null;

        if ($manifest === null) {
            $path = FCPATH . 'build/.vite/manifest.json';

            if (! is_file($path)) {
                throw new RuntimeException('Lipsește manifestul Vite. Rulează "npm run dev" sau "npm run build".');
            }

            $manifest = json_decode((string) file_get_contents($path), true, 512, JSON_THROW_ON_ERROR);
        }

        if (! isset($manifest[$entry])) {
            throw new RuntimeException("Entry-ul \"{$entry}\" nu există în manifestul Vite.");
        }

        $chunk = $manifest[$entry];
        $tags  = '';

        foreach ($chunk['css'] ?? [] as $css) {
            $tags .= '<link rel="stylesheet" href="' . esc(base_url('build/' . $css), 'attr') . '">' . "\n";
        }

        return $tags . '<script type="module" src="' . esc(base_url('build/' . $chunk['file']), 'attr') . '"></script>';
    }
}
