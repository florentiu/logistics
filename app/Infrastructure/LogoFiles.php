<?php

namespace App\Infrastructure;

use CodeIgniter\HTTP\Files\UploadedFile;

/** Fișierul cu logo-ul firmei (writable/uploads/logo-firma.*). */
final class LogoFiles
{
    public function __construct(private readonly string $dir = WRITEPATH . 'uploads')
    {
    }

    /** Pune fișierul încărcat în locul logo-ului vechi; întoarce numele lui. */
    public function store(UploadedFile $file, string $extension): string
    {
        $name = 'logo-firma.' . $extension;
        $this->delete();
        $file->move($this->dir, $name, true);

        return $name;
    }

    public function delete(): void
    {
        foreach (glob($this->dir . '/logo-firma.*') ?: [] as $old) {
            unlink($old);
        }
    }

    /** Calea fișierului salvat sub numele dat, dacă există. */
    public function path(string $file): ?string
    {
        $path = $this->dir . '/' . basename($file);

        return $file !== '' && is_file($path) ? $path : null;
    }
}
