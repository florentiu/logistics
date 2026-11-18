<?php

namespace App\Infrastructure;

use CodeIgniter\Database\BaseConnection;
use Tms\Planning\SettingsRepository;

/** Setări salvate ca JSON într-un rând din tabela settings („planning”, „appearance”). */
final class DbSettingsRepository implements SettingsRepository
{
    public function __construct(private readonly BaseConnection $db, private readonly string $name = 'planning')
    {
    }

    public function load(): array
    {
        $row = $this->db->table('settings')->where('name', $this->name)->get()->getRowArray();

        return $row ? (json_decode($row['value'], true) ?: []) : [];
    }

    public function save(array $settings): void
    {
        $this->db->table('settings')->replace(['name' => $this->name, 'value' => json_encode($settings)]);
    }

    public function delete(): void
    {
        $this->db->table('settings')->where('name', $this->name)->delete();
    }
}
