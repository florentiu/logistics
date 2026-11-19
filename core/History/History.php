<?php

namespace Tms\History;

use DateTimeImmutable;
use Tms\Shared\Clock;
use Tms\Shared\CurrentUser;

/** Istoricul acțiunilor: înregistrează cine și când (din CurrentUser și Clock) și îl citește pe zile. */
final readonly class History
{
    public function __construct(private HistoryRepository $entries, private Clock $clock, private CurrentUser $user)
    {
    }

    /**
     * @param string               $subject comanda, coletul sau ziua (Y-m-d)
     * @param array<string, mixed> $details ce trebuie să rămână scris (valori și texte de atunci)
     */
    public function record(Action $action, string $subject, array $details = []): void
    {
        $this->entries->add(new Entry($this->clock->now(), $this->user->actor(), $action, $subject, $details));
    }

    /**
     * Acțiunile dintr-o zi, cele mai noi întâi.
     *
     * @return list<Entry>
     */
    public function ofDay(DateTimeImmutable $day, ?string $search = null): array
    {
        $from = $day->setTime(0, 0);

        return $this->entries->between($from, $from->modify('+1 day'), $search);
    }
}
