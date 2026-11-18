<?php

namespace App\Appearance;

/**
 * Temele predefinite: valorile tokenurilor de design (--tms-*).
 * „grafit” e tema implicită și are aceleași valori ca src/styles/_tokens.scss.
 *
 * O temă nouă: adaugi o intrare aici (toate cheile din TOKENS). Apare singură
 * în pagina Aspect.
 */
final class Themes
{
    /** Tokenurile pe care le definește fiecare temă. */
    public const TOKENS = [
        'scheme', 'bg', 'surface', 'surface-2', 'line', 'line-strong', 'ink', 'ink-2', 'ink-3',
        'accent', 'danger', 'warning', 'success',
        'flota', 'platforma', 'curier', 'neplanificat',
        'stop-1', 'stop-2', 'stop-3', 'stop-4', 'stop-5', 'stop-6', 'stop-7', 'stop-8', 'stop-9', 'stop-10', 'on-stop',
    ];

    public const PRESETS = [
        'grafit' => [
            'title'  => 'Grafit',
            'note'   => 'Neutru, cerneală pe hârtie. Culoarea vine doar din date.',
            'tokens' => [
                'scheme' => 'light',
                'bg' => '#f1f0ec', 'surface' => '#ffffff', 'surface-2' => '#f6f5f1',
                'line' => '#dcdad3', 'line-strong' => '#1d1d1b',
                'ink' => '#1d1d1b', 'ink-2' => '#5a5952', 'ink-3' => '#8c8a82',
                'accent' => '#1d1d1b',
                'danger' => '#b42318', 'warning' => '#a16207', 'success' => '#2d6a4f',
                'flota' => '#2d6a4f', 'platforma' => '#4f5d75', 'curier' => '#b7791f', 'neplanificat' => '#b42318',
                'stop-1' => '#2d6a4f', 'stop-2' => '#b7791f', 'stop-3' => '#4f5d75', 'stop-4' => '#9c2f5a', 'stop-5' => '#6b5b95',
                'stop-6' => '#1f7a8c', 'stop-7' => '#a0522d', 'stop-8' => '#5a7d2a', 'stop-9' => '#8c3b1f', 'stop-10' => '#3d5a80',
                'on-stop' => '#ffffff',
            ],
        ],
        'oxid' => [
            'title'  => 'Oxid',
            'note'   => 'Hârtie caldă, accent ruginiu.',
            'tokens' => [
                'scheme' => 'light',
                'bg' => '#f2ece2', 'surface' => '#fffdf9', 'surface-2' => '#f8f2e9',
                'line' => '#dfd3c2', 'line-strong' => '#2b211a',
                'ink' => '#2b211a', 'ink-2' => '#665849', 'ink-3' => '#9a8b7a',
                'accent' => '#a63d1a',
                'danger' => '#a32a1e', 'warning' => '#9a6412', 'success' => '#3f6b4a',
                'flota' => '#3f6b4a', 'platforma' => '#5b5f73', 'curier' => '#b07a1c', 'neplanificat' => '#a32a1e',
                'stop-1' => '#3f6b4a', 'stop-2' => '#b07a1c', 'stop-3' => '#5b5f73', 'stop-4' => '#94324f', 'stop-5' => '#6d5a8c',
                'stop-6' => '#2c7480', 'stop-7' => '#a63d1a', 'stop-8' => '#647a2c', 'stop-9' => '#7a4a2a', 'stop-10' => '#46597a',
                'on-stop' => '#ffffff',
            ],
        ],
        'padure' => [
            'title'  => 'Pădure',
            'note'   => 'Gri rece, accent verde închis.',
            'tokens' => [
                'scheme' => 'light',
                'bg' => '#ecefeb', 'surface' => '#ffffff', 'surface-2' => '#f3f5f2',
                'line' => '#d3dad2', 'line-strong' => '#17221c',
                'ink' => '#17221c', 'ink-2' => '#4e5c54', 'ink-3' => '#85918a',
                'accent' => '#1f5c45',
                'danger' => '#a8291f', 'warning' => '#946010', 'success' => '#1f5c45',
                'flota' => '#1f5c45', 'platforma' => '#4c5a70', 'curier' => '#a8741c', 'neplanificat' => '#a8291f',
                'stop-1' => '#1f5c45', 'stop-2' => '#a8741c', 'stop-3' => '#4c5a70', 'stop-4' => '#93304f', 'stop-5' => '#645691',
                'stop-6' => '#1d7282', 'stop-7' => '#9a4e2a', 'stop-8' => '#58782a', 'stop-9' => '#84381f', 'stop-10' => '#3b577a',
                'on-stop' => '#ffffff',
            ],
        ],
        'carbune' => [
            'title'  => 'Cărbune',
            'note'   => 'Închisă, pentru dispecerat seara.',
            'tokens' => [
                'scheme' => 'dark',
                'bg' => '#121211', 'surface' => '#1b1b19', 'surface-2' => '#232320',
                'line' => '#353430', 'line-strong' => '#ecebe6',
                'ink' => '#ecebe6', 'ink-2' => '#b4b2a9', 'ink-3' => '#85837b',
                'accent' => '#ecebe6',
                'danger' => '#ef6b5b', 'warning' => '#e0a548', 'success' => '#6fbf8e',
                'flota' => '#6fbf8e', 'platforma' => '#93a3c2', 'curier' => '#e0a548', 'neplanificat' => '#ef6b5b',
                'stop-1' => '#6fbf8e', 'stop-2' => '#e0a548', 'stop-3' => '#93a3c2', 'stop-4' => '#e07aa2', 'stop-5' => '#a99be0',
                'stop-6' => '#5fc0d0', 'stop-7' => '#d98e5e', 'stop-8' => '#9cc46a', 'stop-9' => '#e0795a', 'stop-10' => '#7f9fd1',
                'on-stop' => '#121211',
            ],
        ],
    ];

    /** Colțurile: valoarea lui --tms-radius. */
    public const RADII = [
        'drepte'    => ['title' => 'Drepte', 'value' => '0px'],
        'discrete'  => ['title' => 'Discrete', 'value' => '2px'],
        'rotunjite' => ['title' => 'Ușor rotunjite', 'value' => '4px'],
    ];

    public const FONTS = [
        'plex' => [
            'title' => 'IBM Plex Sans',
            'sans'  => '"IBM Plex Sans", system-ui, -apple-system, "Segoe UI", Roboto, sans-serif',
            'mono'  => '"IBM Plex Mono", ui-monospace, SFMono-Regular, Menlo, monospace',
        ],
        'sistem' => [
            'title' => 'Fontul sistemului',
            'sans'  => 'system-ui, -apple-system, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif',
            'mono'  => 'ui-monospace, SFMono-Regular, Menlo, Consolas, monospace',
        ],
    ];

    public const SIDEBARS = [
        'deschisa' => 'Deschisă',
        'inchisa'  => 'Închisă',
    ];
}
