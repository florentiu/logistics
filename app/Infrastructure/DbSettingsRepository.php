<?php

namespace App\Infrastructure;

use Illuminate\Database\ConnectionInterface;
use Tms\Settings\SettingsRepository;

/** Setări salvate ca JSON într-un rând din tabela settings („planning”, „appearance”). */
final class DbSettingsRepository implements SettingsRepository
{
    public function __construct(private readonly ConnectionInterface $db, private readonly string $name = 'planning')
    {
    }

    /** @return array<string, mixed> */
    public function load(): array
    {
        $value = $this->db->table('settings')->where('name', $this->name)->value('value');

        return $value !== null ? (json_decode($value, true) ?: []) : [];
    }

    /** @param array<string, mixed> $settings */
    public function save(array $settings): void
    {
        $this->db->table('settings')->updateOrInsert(['name' => $this->name], ['value' => json_encode($settings)]);
    }

    public function delete(): void
    {
        $this->db->table('settings')->where('name', $this->name)->delete();
    }
}
