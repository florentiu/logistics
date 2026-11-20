<?php

namespace App\Models;

// use Illuminate\Contracts\Auth\MustVerifyEmail;
use Illuminate\Database\Eloquent\Attributes\Fillable;
use Illuminate\Database\Eloquent\Attributes\Hidden;
use Illuminate\Foundation\Auth\User as Authenticatable;
use Illuminate\Notifications\Notifiable;

/**
 * Un utilizator al unei firme (în baza firmei). Rolul: admin (inclusiv Setări și
 * Aspect) sau dispecer.
 */
#[Fillable(['name', 'email', 'password', 'role'])]
#[Hidden(['password', 'remember_token', 'two_factor_secret', 'two_factor_recovery_codes'])]
class User extends Authenticatable
{
    use Notifiable;

    /**
     * Get the attributes that should be cast.
     *
     * @return array<string, string>
     */
    protected function casts(): array
    {
        return [
            'email_verified_at' => 'datetime',
            'password' => 'hashed',
        ];
    }

    public const ROLES = ['admin' => 'Administrator', 'dispecer' => 'Dispecer'];

    public function isAdmin(): bool
    {
        return $this->role === 'admin';
    }

    public function roleTitle(): string
    {
        return self::ROLES[$this->role] ?? $this->role;
    }

    /** Cum apare în aplicație: numele sau, dacă nu are, emailul. */
    public function displayName(): string
    {
        return $this->name ?: $this->email;
    }

    /** Inițialele din bara de sus: „ȘT” pentru „Șef Test”, „AD” pentru „ana.dobre@firma.ro”. */
    public function initials(): string
    {
        $parts = preg_split('/[\s._@-]+/u', $this->displayName(), -1, PREG_SPLIT_NO_EMPTY) ?: ['?'];

        return mb_strtoupper(mb_substr($parts[0], 0, 1) . mb_substr($parts[1] ?? '', 0, 1));
    }
}
