<?php

use Tests\TestCase;

/**
 * Regula proiectului: nucleul (core/, namespace Tms\) nu depinde de niciun framework.
 * Tot ce ține de Laravel (bază de date, HTTP, configurare, căi, sesiune) stă în
 * app/ și ajunge în nucleu prin interfețe. Așa nucleul se poate testa în memorie
 * și poate trece pe alt framework fără rescriere.
 *
 * @internal
 */
final class ArchitectureTest extends TestCase
{
    private const FORBIDDEN = [
        '/(?:\buse\s+|\\\\)(?:Illuminate|Laravel|Stancl|Symfony\\\\Component\\\\HttpFoundation|CodeIgniter|Config|App)\\\\/' => 'clasă din framework sau din app/',
        '/(?<![\w>$:])(?<!function )(?:app|config|env|url|route|view|request|response|session|auth|cache|logger|storage_path|base_path|database_path|public_path|resource_path|asset|collect|now|today|trans|__|dd|dump|site_url|db_connect|service|esc)\s*\(/' => 'funcție a framework-ului',
        '/\b(?:WRITEPATH|APPPATH|ROOTPATH|FCPATH|SYSTEMPATH|LARAVEL_START)\b/' => 'constantă a framework-ului',
    ];

    public function testCoreDoesNotDependOnAnyFramework(): void
    {
        $violations = [];
        $root       = base_path() . '/';
        $files      = new RecursiveIteratorIterator(new RecursiveDirectoryIterator($root . 'core', FilesystemIterator::SKIP_DOTS));

        foreach ($files as $file) {
            if ($file->getExtension() !== 'php') {
                continue;
            }
            foreach (file($file->getPathname()) as $n => $line) {
                $code = preg_replace('#^\s*(?://|\*|/\*).*#', '', $line); // fără comentarii
                $code = preg_replace("/'[^']*'|\"[^\"]*\"/", "''", $code); // fără texte
                foreach (self::FORBIDDEN as $pattern => $what) {
                    if (preg_match($pattern, $code)) {
                        $violations[] = substr($file->getPathname(), strlen($root)) . ':' . ($n + 1) . " ({$what}): " . trim($line);
                    }
                }
            }
        }

        $this->assertSame([], $violations, "core/ trebuie să fie independent de framework:\n" . implode("\n", $violations));
    }
}
