<?php

namespace App\Infrastructure;

use Illuminate\Http\UploadedFile;

/**
 * Fișierul cu logo-ul firmei. Stă în storage-ul firmei (FilesystemTenancyBootstrapper
 * pune fiecare firmă în folderul ei), deci firmele nu își văd fișierele una alteia.
 */
final class LogoFiles
{
    private function dir(): string
    {
        return storage_path('app/uploads');
    }

    /** Pune fișierul încărcat în locul logo-ului vechi; întoarce numele lui. */
    public function store(UploadedFile $file, string $extension): string
    {
        $name = 'logo-firma.' . $extension;
        $this->delete();
        $file->move($this->dir(), $name);

        return $name;
    }

    public function delete(): void
    {
        foreach (glob($this->dir() . '/logo-firma.*') ?: [] as $old) {
            unlink($old);
        }
    }

    /** Calea fișierului salvat sub numele dat, dacă există. */
    public function path(string $file): ?string
    {
        $path = $this->dir() . '/' . basename($file);

        return $file !== '' && is_file($path) ? $path : null;
    }
}
