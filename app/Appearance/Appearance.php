<?php

namespace App\Appearance;

use Tms\Settings\SettingsRepository;

/**
 * Aspectul aplicației, ales în pagina Aspect: tema, culoarea de accent,
 * colțurile, fontul și bara laterală. Devine variabile CSS (--tms-*) puse
 * de server în fiecare pagină, deci se schimbă fără build.
 *
 * @phpstan-type AppearanceChoice array{theme: string, accent: ?string, radius: string, font: string, sidebar: string}
 */
final class Appearance
{
    public const DEFAULTS = [
        'theme'   => 'grafit',
        'accent'  => null,       // null = accentul temei
        'radius'  => 'drepte',
        'font'    => 'plex',
        'sidebar' => 'deschisa',
    ];

    /** Bara laterală închisă (aceeași pe toate temele deschise). */
    private const DARK_SIDEBAR = [
        'side-bg' => '#1d1d1b', 'side-ink' => '#f1f0ec', 'side-ink-2' => '#a8a69e',
        'side-line' => '#33322e', 'side-hover' => '#292926', 'side-accent' => '#f1f0ec',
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

        foreach (['theme' => Themes::PRESETS, 'radius' => Themes::RADII, 'font' => Themes::FONTS, 'sidebar' => Themes::SIDEBARS] as $key => $options) {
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

        $side = $s['sidebar'] === 'inchisa' || $theme['scheme'] === 'dark'
            ? ($theme['scheme'] === 'dark'
                ? ['side-bg' => $theme['surface'], 'side-ink' => $theme['ink'], 'side-ink-2' => $theme['ink-2'], 'side-line' => $theme['line'], 'side-hover' => $theme['surface-2'], 'side-accent' => $tokens['accent']]
                : self::DARK_SIDEBAR)
            : ['side-bg' => $theme['surface'], 'side-ink' => $theme['ink'], 'side-ink-2' => $theme['ink-2'], 'side-line' => $theme['line'], 'side-hover' => $theme['surface-2'], 'side-accent' => $tokens['accent']];

        return $tokens + $side;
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
