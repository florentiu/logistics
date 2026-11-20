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
        '/(?:\buse\s+|\\\\)(?:Illuminate|Laravel|Stancl|Symfony\\\\Component\\\\HttpFoundation|App)\\\\/' => 'clasă din framework sau din app/',
        '/(?<![\w>$:])(?<!function )(?:app|config|env|url|route|view|request|response|session|auth|cache|logger|storage_path|base_path|database_path|public_path|resource_path|asset|collect|now|today|trans|__|dd|dump)\s*\(/' => 'funcție a framework-ului',
        '/\bLARAVEL_START\b/' => 'constantă a framework-ului',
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

    /**
     * Straturile nucleului, de jos în sus. Un namespace folosește doar namespace-uri
     * de pe straturile de sub el, deci nu pot apărea dependențe circulare.
     */
    private const LAYERS = [
        'Shared'     => 0, // ceasul, adresele
        'Geo'        => 0, // puncte, localități
        'Transport'  => 0, // metodele de transport
        'Fleet'      => 0, // mașinile
        'Orders'     => 1, // comenzile
        'Routing'    => 1, // distanțe și drumuri
        'History'    => 1, // cine a făcut ce și când
        'Settings'   => 2, // ce a ales firma: program, depozit, praguri, firma
        'Inbound'    => 2, // sosirile de marfă: avize, poartă, rampe, recepție
        'Planning'   => 3, // planul zilei
        'Warehouse'  => 3, // stocul: locații, depozitare, culegere, mișcări (după recepțiile din Sosiri și comenzi)
        'Loading'    => 4, // încărcarea pe curse: planul confirmat + ce e cules în depozit
        'ETransport' => 4, // declarațiile pentru cursele din plan
        'Shipping'   => 4, // expedierile prin transportatori, din planul confirmat
        'Labels'     => 5, // foile pentru colete (folosesc și e-Transport)
    ];

    public function testCoreLayersOnlyLookDown(): void
    {
        $violations = [];
        $root       = base_path() . '/';
        $files      = new RecursiveIteratorIterator(new RecursiveDirectoryIterator($root . 'core', FilesystemIterator::SKIP_DOTS));

        foreach ($files as $file) {
            if ($file->getExtension() !== 'php') {
                continue;
            }
            $path   = substr($file->getPathname(), strlen($root));
            $tokens = token_get_all(file_get_contents($file->getPathname()));
            $from   = null;

            foreach ($tokens as $i => $token) {
                if (! is_array($token)) {
                    continue;
                }
                if ($token[0] === T_NAMESPACE) {
                    $from = explode('\\', $tokens[$i + 2][1])[1] ?? null;
                    if (! isset(self::LAYERS[$from])) {
                        $violations[] = "{$path}: Tms\\{$from} nu are strat (adaugă-l în LAYERS)";
                    }
                }
                // numele calificate din cod (în use și în rest), fără comentarii și texte
                if (in_array($token[0], [T_NAME_QUALIFIED, T_NAME_FULLY_QUALIFIED], true)
                    && preg_match('/^\\\\?Tms\\\\(\w+)\\\\/', $token[1], $m)
                    && $from !== null && $m[1] !== $from) {
                    $to = $m[1];
                    if ((self::LAYERS[$to] ?? INF) >= (self::LAYERS[$from] ?? -INF)) {
                        $violations[] = "{$path}: Tms\\{$from} folosește {$token[1]}, dar {$to} nu e sub {$from}";
                    }
                }
            }
        }

        $this->assertSame([], array_values(array_unique($violations)), "Straturile din core/ (vezi LAYERS):\n" . implode("\n", array_unique($violations)));
    }
    /**
     * Modulele (app/Modules/<Nume>) nu se folosesc între ele direct: fiecare vorbește
     * doar cu nucleul (Tms\), cu platforma comună (App\Infrastructure, App\Http ...) și
     * cu cadrul de module (App\Modules\Module, MenuItem, Area, Modules). Așa un modul se poate
     * opri, scoate sau înlocui fără să le strice pe celelalte. Și view-urile unui modul
     * („planning::index”) se folosesc doar în modulul lui.
     */
    public function testModulesDoNotUseEachOther(): void
    {
        $violations = [];
        $root       = base_path() . '/';
        $files      = new RecursiveIteratorIterator(new RecursiveDirectoryIterator($root . 'app/Modules', FilesystemIterator::SKIP_DOTS));
        $ids        = array_map(static fn ($m) => $m->id(), app(\App\Modules\Modules::class)->all());

        foreach ($files as $file) {
            $path = substr($file->getPathname(), strlen($root));
            if (! preg_match('#^app/Modules/(\w+)/#', $path, $own)) {
                continue; // cadrul: Module.php, MenuItem.php, Area.php, Modules.php
            }
            $code = (string) file_get_contents($file->getPathname());

            if (preg_match_all('/App\\\\Modules\\\\(\w+)\\\\/', $code, $uses)) {
                foreach (array_unique($uses[1]) as $other) {
                    if ($other !== $own[1]) {
                        $violations[] = "{$path} folosește modulul {$other}";
                    }
                }
            }
            $ownId = strtolower($own[1]);
            if (preg_match_all('/[\'"](' . implode('|', $ids) . ')::/', $code, $views)) {
                foreach (array_unique($views[1]) as $view) {
                    if ($view !== $ownId && app(\App\Modules\Modules::class)->get($view)->path() !== $root . 'app/Modules/' . $own[1]) {
                        $violations[] = "{$path} folosește view-urile modulului {$view}";
                    }
                }
            }
        }

        $this->assertSame([], $violations, "Modulele se folosesc doar prin nucleu:\n" . implode("\n", $violations));
    }
}
