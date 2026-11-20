<?php

namespace App\Appearance;

use Tms\Settings\SettingsRepository;

/**
 * Aspectul aplicației, ales în pagina Aspect: tema, culoarea de accent,
 * colțurile, fontul și bara de sus. Devine variabile CSS (--tms-*) puse
 * de server în fiecare pagină, deci se schimbă fără build.
 *
 * @phpstan-type AppearanceChoice array{theme: string, accent: ?string, radius: string, font: string, shell: string}
 */
final class Appearance
{
    public const DEFAULTS = [
        'theme'  => 'standard',
        'accent' => null,       // null = accentul temei
        'radius' => 'drepte',
        'font'   => 'plex',
        'shell'  => 'deschisa',
    ];

    /** Bara de sus închisă pe temele deschise: gri neutru (UI Shell din @carbon/themes g100), merge cu orice accent. */
    private const DARK_SHELL = [
        'shell-bg' => '#161616', 'shell-ink' => '#f4f4f4', 'shell-ink-2' => '#c6c6c6',
        'shell-line' => '#393939', 'shell-hover' => '#262626', 'shell-accent' => '#f4f4f4',
    ];

    /** @var AppearanceChoice|null */
    private ?array $current = null;

    public function __construct(private readonly SettingsRepository $store)
    {
    }

    /** @return AppearanceChoice */
    public function settings(): array
    {
        return $this->current ??= self::clean($this->store->load() + self::DEFAULTS)[0];
    }

    /** @param AppearanceChoice $settings */
    public function save(array $settings): void
    {
        $this->store->save($settings);
        $this->current = null;
    }

    public function reset(): void
    {
        $this->store->delete();
        $this->current = null;
    }

    /**
     * Verifică alegerile din pagina Aspect.
     *
     * @return array{0: AppearanceChoice, 1: array<string, string>} [aspect curat, erori pe câmp]
     * @param array<string, mixed> $in
     */
    public static function clean(array $in): array
    {
        $out    = self::DEFAULTS;
        $errors = [];

        foreach (['theme' => Themes::PRESETS, 'radius' => Themes::RADII, 'font' => Themes::FONTS, 'shell' => Themes::SHELLS] as $key => $options) {
            $value = $in[$key] ?? null;
            if (is_string($value) && isset($options[$value])) {
                $out[$key] = $value;
            } elseif ($value !== null) {
                $errors[$key] = 'Alege una dintre variante.';
            }
        }

        $accent = $in['accent'] ?? null;
        if ($accent === null || $accent === '') {
            $out['accent'] = null;
        } elseif (is_string($accent) && preg_match('/^#[0-9a-fA-F]{6}$/', $accent)) {
            $out['accent'] = strtolower($accent);
        } else {
            $errors['accent'] = 'Culoarea trebuie să fie de forma #1d1d1b.';
        }

        return [$out, $errors];
    }

    /**
     * Valorile tokenurilor pentru aspectul dat (fără prefixul --tms-).
     *
     * @return array<string, string>
     * @param array<string, mixed> $settings
     */
    public static function tokens(array $settings): array
    {
        [$s]    = self::clean($settings);
        $theme  = Themes::PRESETS[$s['theme']]['tokens'];
        $tokens = $theme;

        if ($s['accent'] !== null) {
            $tokens['accent'] = $s['accent'];
        }
        $tokens['accent-ink'] = self::readableOn($tokens['accent'], $theme['ink'], $theme['surface']);

        $tokens['radius']    = Themes::RADII[$s['radius']]['value'];
        $tokens['font']      = Themes::FONTS[$s['font']]['sans'];
        $tokens['font-mono'] = Themes::FONTS[$s['font']]['mono'];

        // Bara de sus: din suprafața temei, sau închisă la alegere (pe temele închise e deja închisă)
        $shell = $s['shell'] === 'inchisa' && $theme['scheme'] !== 'dark'
            ? self::DARK_SHELL
            : ['shell-bg' => $theme['surface'], 'shell-ink' => $theme['ink'], 'shell-ink-2' => $theme['ink-2'], 'shell-line' => $theme['line'], 'shell-hover' => $theme['surface-2'], 'shell-accent' => $tokens['accent']];

        return $tokens + $shell;
    }

    /** <style> cu tokenurile aspectului salvat (are prioritate față de valorile implicite din CSS). */
    public function style(): string
    {
        $css = '';
        foreach (self::tokens($this->settings()) as $name => $value) {
            $css .= "--tms-{$name}:{$value};";
        }

        return '<style id="tms-theme">html:root{' . $css . '}</style>';
    }

    /** „light” sau „dark”, pentru <html data-scheme>. */
    public function scheme(): string
    {
        return Themes::PRESETS[$this->settings()['theme']]['tokens']['scheme'];
    }

    /**
     * Textul care se citește pe o culoare: cea mai închisă sau cea mai deschisă
     * dintre cele două (contrastul e mai mare de partea lor peste luminanța 0,2).
     */
    private static function readableOn(string $hex, string $a, string $b): string
    {
        $darker  = self::luminance($a) < self::luminance($b) ? $a : $b;
        $lighter = $darker === $a ? $b : $a;

        return self::luminance($hex) > 0.2 ? $darker : $lighter;
    }

    /** Luminanța relativă (WCAG) a unei culori #rrggbb. */
    private static function luminance(string $hex): float
    {
        $lin = static fn (float $c): float => $c <= 0.03928 ? $c / 12.92 : (($c + 0.055) / 1.055) ** 2.4;
        [$r, $g, $b] = array_map(static fn ($c) => $lin(hexdec($c) / 255), str_split(substr($hex, 1), 2));

        return 0.2126 * $r + 0.7152 * $g + 0.0722 * $b;
    }
}
