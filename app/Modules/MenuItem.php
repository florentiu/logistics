<?php

namespace App\Modules;

use LogicException;

/**
 * O pagină a unui modul în navigare: secțiunea în care stă (Area), adresa, numele,
 * iconița (SVG, 24×24, fără <svg>), locul printre paginile secțiunii și, opțional,
 * litera scurtăturii: G apoi litera deschide pagina de oriunde.
 */
final readonly class MenuItem
{
    /** Scurtătura paginii principale (G A = Acasă); nicio pagină nu o poate lua. */
    public const HOME_KEY = 'a';

    public function __construct(
        public Area $area,
        public string $url,
        public string $label,
        public string $icon,
        public int $order = 0,
        public ?string $key = null,
    ) {
        if ($url === '' || $url === '/' || $url !== trim($url, '/')) {
            throw new LogicException("Pagina „{$label}” are adresa „{$url}”: e o cale fără „/” la capete (pagina principală nu intră în meniu).");
        }
        if ($key !== null && preg_match('/^[a-z]$/', $key) !== 1) {
            throw new LogicException("Scurtătura paginii „{$label}” e o literă mică (a–z), nu „{$key}”.");
        }
        if ($key === self::HOME_KEY) {
            throw new LogicException("Scurtătura „" . self::HOME_KEY . "” e a paginii principale; „{$label}” trebuie să aibă alta.");
        }
    }

    /** Scurtătura de tastatură, pentru oameni („G C”), sau '' dacă pagina nu are. */
    public function shortcut(): string
    {
        return $this->key !== null ? 'G ' . strtoupper($this->key) : '';
    }
}
