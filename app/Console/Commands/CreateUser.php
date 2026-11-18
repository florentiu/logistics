<?php

namespace App\Console\Commands;

use App\Models\Tenant;
use App\Models\User;
use Illuminate\Console\Command;
use Illuminate\Support\Facades\Validator;

/**
 * Un cont nou într-o firmă (în baza firmei). Parola se cere în terminal.
 *
 *   php artisan tms:utilizator demo ana@firma.ro --nume="Ana Pop" --rol=admin
 */
class CreateUser extends Command
{
    protected $signature = 'tms:utilizator
        {firma : identificatorul firmei (ca la tms:firma)}
        {email}
        {--nume= : numele afișat (implicit partea dinaintea @)}
        {--rol=dispecer : admin sau dispecer}';

    protected $description = 'Creează un utilizator într-o firmă';

    public function handle(): int
    {
        $tenant = Tenant::find($this->argument('firma'));
        if (! $tenant) {
            $this->error('Nu există firma „' . $this->argument('firma') . '”.');

            return self::FAILURE;
        }
        $role = (string) $this->option('rol');
        if (! isset(User::ROLES[$role])) {
            $this->error('Rolul: ' . implode(' sau ', array_keys(User::ROLES)) . '.');

            return self::FAILURE;
        }

        return $tenant->run(function () use ($role) {
            $email = (string) $this->argument('email');
            $data  = ['email' => $email, 'name' => (string) ($this->option('nume') ?: strstr($email, '@', true))];
            $check = Validator::make($data, ['email' => 'required|email|max:254|unique:users,email', 'name' => 'required|max:120']);
            if ($check->fails()) {
                $this->error($check->errors()->first());

                return self::FAILURE;
            }

            $password = (string) $this->secret('Parola (cel puțin 12 caractere)');
            if (mb_strlen($password) < 12 || $password !== (string) $this->secret('Parola, din nou')) {
                $this->error('Parola trebuie să aibă cel puțin 12 caractere și să fie aceeași de două ori.');

                return self::FAILURE;
            }

            $user = User::create($data + ['password' => $password, 'role' => $role]);
            $this->info("Utilizatorul {$user->email} ({$user->roleTitle()}) e creat în firma „" . tenant('name') . '”.');

            return self::SUCCESS;
        });
    }
}
