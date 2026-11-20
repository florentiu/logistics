<?php

use Tests\TestCase;
use App\Appearance\Appearance;
use App\Appearance\Themes;

/**
 * Tokenurile de design: valorile implicite din CSS sunt aceleași ca tema
 * implicită de pe server, alegerile se validează, textul pe accent se citește.
 *
 * @internal
 */
final class AppearanceTest extends TestCase
{
    public function testCssDefaultsMatchTheDefaultTheme(): void
    {
        preg_match_all('/--tms-([a-z0-9-]+):\s*([^;]+);/', file_get_contents(base_path('src/styles/_tokens.scss')), $m, PREG_SET_ORDER);
        $css    = array_column($m, 2, 1);
        $tokens = Appearance::tokens(Appearance::DEFAULTS);

        foreach ($tokens as $name => $value) {
            $this->assertArrayHasKey($name, $css, "--tms-{$name} lipsește din _tokens.scss");
            $this->assertSame($value, trim($css[$name]), "--tms-{$name} diferă între _tokens.scss și tema implicită");
        }
    }

    public function testEveryThemeDefinesEveryToken(): void
    {
        foreach (Themes::PRESETS as $id => $theme) {
            $this->assertSame(Themes::TOKENS, array_keys($theme['tokens']), "tema {$id}");
            foreach ($theme['tokens'] as $name => $value) {
                if ($name !== 'scheme') {
                    $this->assertMatchesRegularExpression('/^#[0-9a-f]{6}$/', $value, "{$id}.{$name}");
                }
            }
        }
    }

    public function testChoicesAreValidated(): void
    {
        [$clean, $errors] = Appearance::clean(['theme' => 'contrast', 'accent' => '#A63D1A', 'radius' => 'rotunjite', 'font' => 'sistem', 'shell' => 'inchisa']);
        $this->assertSame([], $errors);
        $this->assertSame(['theme' => 'contrast', 'accent' => '#a63d1a', 'radius' => 'rotunjite', 'font' => 'sistem', 'shell' => 'inchisa'], $clean);

        [, $errors] = Appearance::clean(['shell' => 'laterala']);
        $this->assertSame(['shell'], array_keys($errors));

        [$clean, $errors] = Appearance::clean(['theme' => 'neon', 'accent' => 'red;}body{display:none', 'radius' => '20px']);
        $this->assertSame(['theme', 'radius', 'accent'], array_keys($errors));
        $this->assertSame(Appearance::DEFAULTS, $clean);
    }

    public function testAccentAndReadableText(): void
    {
        $light = Appearance::tokens(['accent' => '#f2d74e']);
        $this->assertSame('#f2d74e', $light['accent']);
        $this->assertSame('#131e29', $light['accent-ink'], 'pe galben: textul temei');

        $dark = Appearance::tokens(['accent' => '#1f5c45']);
        $this->assertSame('#ffffff', $dark['accent-ink'], 'pe verde închis: text deschis');

        $night = Appearance::tokens(['theme' => 'carbune']);
        $this->assertSame($night['surface'], $night['accent-ink'], 'tema închisă: pe accentul deschis, textul închis al temei');

        $this->assertSame('4px', Appearance::tokens(['radius' => 'rotunjite'])['radius']);
    }

    public function testTheShellBarIsLightOrDark(): void
    {
        $light = Appearance::tokens(['shell' => 'deschisa', 'accent' => '#a63d1a']);
        $this->assertSame(['#ffffff', '#131e29', '#a63d1a'], [$light['shell-bg'], $light['shell-ink'], $light['shell-accent']], 'deschisă: suprafața și accentul temei');

        $dark = Appearance::tokens(['shell' => 'inchisa', 'accent' => '#a63d1a']);
        $this->assertSame(['#161616', '#f4f4f4', '#f4f4f4'], [$dark['shell-bg'], $dark['shell-ink'], $dark['shell-accent']], 'închisă: gri neutru, oricare ar fi accentul');

        $night = Appearance::tokens(['theme' => 'carbune', 'shell' => 'inchisa']);
        $this->assertSame([$night['surface'], $night['accent']], [$night['shell-bg'], $night['shell-accent']], 'pe tema închisă, bara e din temă');
    }
}
