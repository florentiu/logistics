<?php

declare(strict_types=1);

/**
 * This file is part of CodeIgniter Shield.
 *
 * (c) CodeIgniter Foundation <admin@codeigniter.com>
 *
 * For the full copyright and license information, please view
 * the LICENSE file that was distributed with this source code.
 */

namespace Config;

use CodeIgniter\Shield\Config\AuthGroups as ShieldAuthGroups;

class AuthGroups extends ShieldAuthGroups
{
    /**
     * --------------------------------------------------------------------
     * Default Group
     * --------------------------------------------------------------------
     * The group that a newly registered user is added to.
     */
    public string $defaultGroup = 'dispecer';

    /**
     * Grupurile TMS. Un utilizator nou intră în grupul implicit (dispecer).
     * php spark shield:user addgroup -e email@firma.ro -g admin
     */
    public array $groups = [
        'admin' => [
            'title'       => 'Administrator',
            'description' => 'Tot ce face dispecerul, plus setările firmei și ale planificării.',
        ],
        'dispecer' => [
            'title'       => 'Dispecer',
            'description' => 'Planificare, curse, foi pentru colete și declarații e-Transport.',
        ],
    ];

    public array $permissions = [
        'setari.schimba' => 'Poate schimba setările (firma, logo, planificarea)',
        'demo.reset'     => 'Poate regenera datele demo',
    ];

    public array $matrix = [
        'admin'    => ['setari.*', 'demo.*'],
        'dispecer' => [],
    ];
}
