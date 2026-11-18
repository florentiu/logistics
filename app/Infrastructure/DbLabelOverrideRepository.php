<?php

namespace App\Infrastructure;

use CodeIgniter\Database\BaseConnection;
use Tms\Labels\LabelOverrideRepository;

/** Corecturile foilor, în tabela label_overrides (câmpurile ca JSON). */
final class DbLabelOverrideRepository implements LabelOverrideRepository
{
    public function __construct(private readonly BaseConnection $db)
    {
    }

    public function find(array $keys): array
    {
        $rows = $this->db->table('label_overrides')->whereIn('key', $keys)->get()->getResultArray();

        return array_map(static fn ($r) => json_decode($r['fields'], true) ?: [], array_column($rows, null, 'key'));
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
        return array_column($this->db->table('label_overrides')->select('key')->get()->getResultArray(), 'key');
    }
}
