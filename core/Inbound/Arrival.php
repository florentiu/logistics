<?php

namespace Tms\Inbound;

use DateTimeImmutable;

/**
 * O sosire de marfă: avizul furnizorului (ce vine, când, pe ce rampă e programată) și
 * ce s-a întâmplat cu el: camionul la poartă, la rampă, recepția pe linii, plecarea.
 * Fiecare pas e permis doar din starea dinainte; altfel InvalidArrivalStep.
 */
final readonly class Arrival
{
    /** @param list<ArrivalLine> $lines */
    public function __construct(
        public ?int $id,
        public string $number,
        public string $supplier,
        public ?string $supplierCui,
        public DateTimeImmutable $expectedAt,
        public int $slotMinutes,
        public ?int $dock,
        public ?string $plate,
        public array $lines,
        public ArrivalStatus $status,
        public DateTimeImmutable $announcedAt,
        public ?DateTimeImmutable $arrivedAt = null,
        public ?DateTimeImmutable $dockedAt = null,
        public ?DateTimeImmutable $receivedAt = null,
        public ?DateTimeImmutable $departedAt = null,
        public ?DateTimeImmutable $resolvedAt = null,
        public string $resolution = '',
    ) {
    }

    /**
     * Un aviz nou, primit acum, pentru un camion așteptat la $expectedAt pe rampa $dock.
     *
     * @param list<ArrivalLine> $lines
     */
    public static function announce(string $number, string $supplier, ?string $supplierCui, DateTimeImmutable $expectedAt, int $slotMinutes, ?int $dock, ?string $plate, array $lines, DateTimeImmutable $at): self
    {
        if ($lines === []) {
            throw new InvalidArrivalStep("Avizul {$number} nu are niciun produs.");
        }

        return new self(null, $number, $supplier, $supplierCui, $expectedAt, $slotMinutes, $dock, $plate !== null ? self::plate($plate) : null, $lines, ArrivalStatus::Scheduled, $at);
    }

    /** Camionul a ajuns la poartă (cu numărul lui de înmatriculare). */
    public function checkIn(string $plate, DateTimeImmutable $at): self
    {
        $this->expect(ArrivalStatus::Scheduled, 'să intre pe poartă');
        $plate = self::plate($plate);
        if ($plate === '') {
            throw new InvalidArrivalStep('Scrie numărul de înmatriculare al camionului.');
        }

        return $this->with(['status' => ArrivalStatus::AtGate, 'plate' => $plate, 'arrivedAt' => $at]);
    }

    /** Camionul trage la rampa $dock și începe descărcarea. */
    public function dockAt(int $dock, DateTimeImmutable $at): self
    {
        $this->expect(ArrivalStatus::AtGate, 'să tragă la rampă');

        return $this->with(['status' => ArrivalStatus::Unloading, 'dock' => $dock, 'dockedAt' => $at]);
    }

    /**
     * Recepția: pentru fiecare produs, cât a venit și cât e deteriorat.
     *
     * @param array<string, array{received: float, damaged: float}> $counts cod produs → cantități
     */
    public function receive(array $counts, DateTimeImmutable $at): self
    {
        $this->expect(ArrivalStatus::Unloading, 'să fie recepționată');
        $lines = [];
        foreach ($this->lines as $line) {
            $count = $counts[$line->code] ?? throw new InvalidArrivalStep("Lipsește cantitatea primită pentru {$line->name}.");
            $lines[] = $line->withReceipt($count['received'], $count['damaged']);
        }

        return $this->with(['status' => ArrivalStatus::Received, 'lines' => $lines, 'receivedAt' => $at]);
    }

    /** Camionul a plecat (după recepție). */
    public function depart(DateTimeImmutable $at): self
    {
        $this->expect(ArrivalStatus::Received, 'să plece');

        return $this->with(['status' => ArrivalStatus::Departed, 'departedAt' => $at]);
    }

    /** Avizul nu mai vine (doar cât camionul n-a ajuns). */
    public function cancel(): self
    {
        $this->expect(ArrivalStatus::Scheduled, 'să fie anulată');

        return $this->with(['status' => ArrivalStatus::Cancelled]);
    }

    /** Diferențele de la recepție sunt lămurite (cu furnizorul, în ERP): cum. */
    public function resolve(string $note, DateTimeImmutable $at): self
    {
        if (! $this->hasOpenIssues()) {
            throw new InvalidArrivalStep("Avizul {$this->number} nu are diferențe de rezolvat.");
        }
        $note = trim($note);
        if (mb_strlen($note) < 3) {
            throw new InvalidArrivalStep('Scrie pe scurt cum s-a rezolvat (de exemplu: furnizorul trimite diferența).');
        }

        return $this->with(['resolvedAt' => $at, 'resolution' => mb_substr($note, 0, 200)]);
    }

    /** Ora până la care e programată rampa. */
    public function slotEnd(): DateTimeImmutable
    {
        return $this->expectedAt->modify("+{$this->slotMinutes} minutes");
    }

    /** Cu câte minute întârzie camionul (0 dacă nu întârzie sau a sosit). */
    public function minutesLate(DateTimeImmutable $now): int
    {
        if ($this->status !== ArrivalStatus::Scheduled || $now <= $this->expectedAt) {
            return 0;
        }

        return intdiv($now->getTimestamp() - $this->expectedAt->getTimestamp(), 60);
    }

    /** De câte minute așteaptă camionul la poartă (0 dacă nu e la poartă). */
    public function minutesAtGate(DateTimeImmutable $now): int
    {
        return $this->status === ArrivalStatus::AtGate && $this->arrivedAt !== null
            ? intdiv(max(0, $now->getTimestamp() - $this->arrivedAt->getTimestamp()), 60)
            : 0;
    }

    /** @return list<ArrivalLine> liniile cu diferențe la recepție */
    public function issues(): array
    {
        return array_values(array_filter($this->lines, static fn (ArrivalLine $l) => $l->hasIssue()));
    }

    /** Are diferențe de la recepție nelămurite încă? */
    public function hasOpenIssues(): bool
    {
        return $this->issues() !== [] && $this->resolvedAt === null;
    }

    public function totalExpected(): float
    {
        return array_sum(array_map(static fn (ArrivalLine $l) => $l->expected, $this->lines));
    }

    /** Numărul de înmatriculare scris la fel: litere mari, spații simple („B 214 MKD”). */
    public static function plate(string $plate): string
    {
        return strtoupper(trim((string) preg_replace('/\s+/', ' ', $plate)));
    }

    private function expect(ArrivalStatus $status, string $what): void
    {
        if ($this->status !== $status) {
            throw new InvalidArrivalStep("Avizul {$this->number} e „{$this->status->title()}”: nu poate {$what}.");
        }
    }

    /** @param array<string, mixed> $changes */
    private function with(array $changes): self
    {
        $values = get_object_vars($this);

        return new self(...array_replace($values, $changes));
    }
}
