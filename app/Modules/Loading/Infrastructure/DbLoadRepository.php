<?php

namespace App\Modules\Loading\Infrastructure;

use DateTimeImmutable;
use Illuminate\Database\ConnectionInterface;
use Tms\Loading\Loaded;
use Tms\Loading\LoadRepository;

/** Încărcăturile încărcate (tabela loads), în baza firmei. */
final class DbLoadRepository implements LoadRepository
{
    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function on(string $planDate): array
    {
        $found = [];
        foreach ($this->db->table('loads')->where('plan_date', $planDate)->get() as $row) {
            $found[(string) $row->load_key] = new Loaded(
                (string) $row->plan_date, (string) $row->load_key, (string) $row->title, (int) $row->orders,
                (int) $row->parcels, new DateTimeImmutable((string) $row->loaded_at), (string) $row->user_name,
            );
        }

        return $found;
    }

    public function save(Loaded $loaded): void
    {
        $this->db->table('loads')->insert([
            'plan_date' => $loaded->planDate,
            'load_key'  => $loaded->key,
            'title'     => $loaded->title,
            'orders'    => $loaded->orders,
            'parcels'   => $loaded->parcels,
            'loaded_at' => $loaded->at->format('Y-m-d H:i:s'),
            'user_name' => $loaded->by,
        ]);
    }
}
