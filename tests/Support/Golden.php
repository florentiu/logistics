<?php

namespace Tests\Support;

use Tms\Labels\ParcelLabel;

/**
 * Compară un rezultat cu fișierul de referință din tests/Support/golden/.
 *
 * Fișierele s-au generat înainte de refactorizare și fotografiază comportamentul
 * de atunci. Dacă o schimbare de comportament e intenționată, se regenerează cu:
 *   UPDATE_GOLDEN=1 php artisan test
 */
trait Golden
{
    protected function assertGolden(string $name, mixed $data): void
    {
        $file   = base_path("tests/Support/golden/{$name}.json");
        $actual = json_encode($data, JSON_PRETTY_PRINT | JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES | JSON_PRESERVE_ZERO_FRACTION) . "\n";

        if (getenv('UPDATE_GOLDEN') || ! is_file($file)) {
            if (! is_dir(dirname($file))) {
                mkdir(dirname($file), 0777, true);
            }
            file_put_contents($file, $actual);
        }

        $this->assertSame(file_get_contents($file), $actual, "Rezultatul diferă de referința {$name}.json");
    }

    /**
     * Foile ca în referință. Codurile QR sunt SVG-uri lungi, așa că păstrăm doar amprenta lor.
     *
     * @param list<ParcelLabel> $labels
     */
    protected static function withoutQr(array $labels): array
    {
        return array_map(static fn (ParcelLabel $l) => ['qr' => sha1($l->toArray()['qr'])] + $l->toArray(), $labels);
    }
}
