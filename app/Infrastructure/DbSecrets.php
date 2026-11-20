<?php

namespace App\Infrastructure;

use Illuminate\Contracts\Encryption\Encrypter;
use Illuminate\Database\ConnectionInterface;
use Throwable;
use Tms\Shared\Secrets;

/**
 * Secretele firmei, criptate (cheia aplicației, APP_KEY) în tabela settings a firmei,
 * sub numele „secrets”. Nu ajung niciodată în paginile sau în API-ul aplicației.
 */
final class DbSecrets implements Secrets
{
    private const NAME = 'secrets';

    public function __construct(private readonly ConnectionInterface $db, private readonly Encrypter $crypt)
    {
    }

    public function get(string $name): ?string
    {
        $value = $this->all()[$name] ?? null;

        return is_string($value) && $value !== '' ? $value : null;
    }

    public function set(string $name, ?string $value): void
    {
        $all = $this->all();
        if ($value === null || $value === '') {
            unset($all[$name]);
        } else {
            $all[$name] = $value;
        }
        $this->db->table('settings')->updateOrInsert(['name' => self::NAME], ['value' => json_encode(['data' => $this->crypt->encryptString((string) json_encode($all))])]);
    }

    /** @return array<string, mixed> */
    private function all(): array
    {
        $stored = json_decode((string) $this->db->table('settings')->where('name', self::NAME)->value('value'), true);
        try {
            $data = is_array($stored) && is_string($stored['data'] ?? null) ? json_decode($this->crypt->decryptString($stored['data']), true) : [];
        } catch (Throwable) {
            $data = []; // cheia aplicației s-a schimbat: secretele trebuie puse din nou
        }

        return is_array($data) ? $data : [];
    }
}
