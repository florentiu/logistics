<?php

namespace App\Infrastructure;

use Illuminate\Database\ConnectionInterface;
use Tms\Labels\LabelOverrideRepository;

/** Corecturile foilor, în tabela label_overrides (câmpurile ca JSON). */
final class DbLabelOverrideRepository implements LabelOverrideRepository
{
    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function find(array $keys): array
    {
        return $this->db->table('label_overrides')->whereIn('key', $keys)->pluck('fields', 'key')
            ->map(static fn ($fields) => json_decode($fields, true) ?: [])->all();
    }

    public function insert(string $key, array $fields, string $updatedAt): void
    {
        $this->db->table('label_overrides')->insert(['key' => $key, 'fields' => json_encode($fields, JSON_UNESCAPED_UNICODE), 'updated_at' => $updatedAt]);
    }

    public function delete(array $keys): void
    {
        $this->db->table('label_overrides')->whereIn('key', $keys)->delete();
    }

    public function keys(): array
    {
        return $this->db->table('label_overrides')->orderBy('key')->pluck('key')->all();
    }
}
