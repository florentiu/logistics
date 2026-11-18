<?php

use CodeIgniter\Test\CIUnitTestCase;

/**
 * Regula proiectului: nucleul (core/, namespace Tms\) nu depinde de CodeIgniter.
 * Tot ce ține de framework (bază de date, HTTP, configurare, căi) stă în app/
 * și ajunge în core prin interfețe.
 *
 * @internal
 */
final class ArchitectureTest extends CIUnitTestCase
{
    private const FORBIDDEN = [
        '/\b(?:use\s+|\\\\)(?:CodeIgniter|Config|App)\\\\/'                                                     => 'clasă din framework sau din app/',
        '/\b(?:site_url|base_url|db_connect|env|service|model|view|helper|session|config|log_message|esc)\s*\(/' => 'funcție CodeIgniter',
        '/\b(?:WRITEPATH|APPPATH|ROOTPATH|FCPATH|SYSTEMPATH|ENVIRONMENT)\b/'                                     => 'constantă CodeIgniter',
    ];

    public function testCoreDoesNotDependOnTheFramework(): void
    {
        $violations = [];
        $files      = new RecursiveIteratorIterator(new RecursiveDirectoryIterator(ROOTPATH . 'core', FilesystemIterator::SKIP_DOTS));

        foreach ($files as $file) {
            if ($file->getExtension() !== 'php') {
                continue;
            }
            foreach (file($file->getPathname()) as $n => $line) {
                $code = preg_replace('#^\s*(?://|\*|/\*).*#', '', $line); // fără comentarii
                foreach (self::FORBIDDEN as $pattern => $what) {
                    if (preg_match($pattern, $code)) {
                        $violations[] = substr($file->getPathname(), strlen(ROOTPATH)) . ':' . ($n + 1) . " ({$what}): " . trim($line);
                    }
                }
            }
        }

        $this->assertSame([], $violations, "core/ trebuie să fie independent de CodeIgniter:\n" . implode("\n", $violations));
    }
}
