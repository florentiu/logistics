<?php

namespace Config;

use CodeIgniter\Settings\Config\Settings as BaseSettings;

/**
 * Pachetul codeigniter4/settings (folosit de Shield). Tabela lui se numește
 * ci_settings: „settings” e deja tabela cu setările planificării.
 */
class Settings extends BaseSettings
{
    public $database = [
        'class'       => \CodeIgniter\Settings\Handlers\DatabaseHandler::class,
        'table'       => 'ci_settings',
        'group'       => null,
        'writeable'   => true,
        'deferWrites' => false,
    ];
}
