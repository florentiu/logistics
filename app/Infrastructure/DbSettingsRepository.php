<?php

namespace App\Infrastructure;

use CodeIgniter\Database\BaseConnection;
use Tms\Planning\SettingsRepository;

/** Setările planificării: un rând JSON în tabela settings. */
final class DbSettingsRepository implements SettingsRepository
{
    private const NAME = 'planning';

    public function __construct(private readonly BaseConnection $db)
    {
    }

    public function load(): array
    {
        $row = $this->db->table('settings')->where('name', self::NAME)->get()->getRowArray();

        return $row ? (json_decode($row['value'], true) ?: []) : [];
    }

    public function save(array $settings): void
    {
        $this->db->table('settings')->replace(['name' => self::NAME, 'value' => json_encode($settings)]);
    }

    public function delete(): void
    {
        $this->db->table('settings')->where('name', self::NAME)->delete();
    }
}
