<?php

namespace App\Attention;

/** Cât de urgent e un lucru de rezolvat. */
enum Severity: string
{
    case Critical = 'critical'; // blochează ziua sau un client așteaptă: acum
    case Warning  = 'warning';  // trebuie rezolvat azi
    case Info     = 'info';     // de urmărit

    public function title(): string
    {
        return match ($this) {
            self::Critical => 'Critic',
            self::Warning  => 'Atenție',
            self::Info     => 'De urmărit',
        };
    }

    /** Locul în listă: cele critice întâi. */
    public function rank(): int
    {
        return match ($this) {
            self::Critical => 0,
            self::Warning  => 1,
            self::Info     => 2,
        };
    }
}
