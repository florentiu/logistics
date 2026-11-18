<?php

use App\Appearance\Appearance;
use App\Appearance\Themes;
use CodeIgniter\Test\CIUnitTestCase;

/**
 * Tokenurile de design: valorile implicite din CSS sunt aceleași ca tema
 * implicită de pe server, alegerile se validează, textul pe accent se citește.
 *
 * @internal
 */
final class AppearanceTest extends CIUnitTestCase
{
    public function testCssDefaultsMatchTheDefaultTheme(): void
    {
        preg_match_all('/--tms-([a-z0-9-]+):\s*([^;]+);/', file_get_contents(ROOTPATH . 'src/styles/_tokens.scss'), $m, PREG_SET_ORDER);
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
        [$clean, $errors] = Appearance::clean(['theme' => 'oxid', 'accent' => '#A63D1A', 'radius' => 'rotunjite', 'font' => 'sistem', 'sidebar' => 'inchisa']);
        $this->assertSame([], $errors);
        $this->assertSame(['theme' => 'oxid', 'accent' => '#a63d1a', 'radius' => 'rotunjite', 'font' => 'sistem', 'sidebar' => 'inchisa'], $clean);

        [$clean, $errors] = Appearance::clean(['theme' => 'neon', 'accent' => 'red;}body{display:none', 'radius' => '20px']);
        $this->assertSame(['theme', 'radius', 'accent'], array_keys($errors));
        $this->assertSame(Appearance::DEFAULTS, $clean);
    }

    public function testAccentAndReadableText(): void
    {
        $light = Appearance::tokens(['accent' => '#f2d74e']);
        $this->assertSame('#f2d74e', $light['accent']);
        $this->assertSame('#1d1d1b', $light['accent-ink'], 'pe galben: text închis');

        $dark = Appearance::tokens(['accent' => '#1f5c45']);
        $this->assertSame('#ffffff', $dark['accent-ink'], 'pe verde închis: text deschis');

        $night = Appearance::tokens(['theme' => 'carbune']);
        $this->assertSame($night['surface'], $night['accent-ink'], 'tema închisă: pe accentul deschis, textul închis al temei');
        $this->assertSame($night['surface'], $night['side-bg'], 'tema închisă: bara laterală din temă');

        $this->assertSame('4px', Appearance::tokens(['radius' => 'rotunjite'])['radius']);
        $this->assertSame('#1d1d1b', Appearance::tokens(['sidebar' => 'inchisa'])['side-bg']);
    }
}
