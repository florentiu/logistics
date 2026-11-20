<?php

namespace Tms\Warehouse;

/**
 * Un loc din depozit. Rafturile au codul rândului, al coloanei și al nivelului
 * („B-04-2” = rândul B, coloana 4, nivelul 2). Două zone nu sunt rafturi: recepția
 * (RECEPTIE), unde ajunge marfa recepționată până se depozitează, și expedierea
 * (EXPEDIERE), unde stă marfa culeasă până se încarcă. Un raft se poate bloca
 * (deteriorat, la inventar), cu un motiv: din el nu se mai pune și nu se mai culege.
 */
final readonly class Location
{
    public const RECEIVING = 'RECEPTIE';

    public const DISPATCH = 'EXPEDIERE';

    public function __construct(
        public string $code,
        public string $row,
        public int $column,
        public int $level,
        public ?string $blockedReason = null,
    ) {
    }

    public static function rack(string $row, int $column, int $level): self
    {
        return new self(sprintf('%s-%02d-%d', $row, $column, $level), $row, $column, $level);
    }

    public static function receiving(): self
    {
        return new self(self::RECEIVING, '', 0, 0);
    }

    public static function dispatch(): self
    {
        return new self(self::DISPATCH, '', 0, 0);
    }

    public function isReceiving(): bool
    {
        return $this->code === self::RECEIVING;
    }

    public function isDispatch(): bool
    {
        return $this->code === self::DISPATCH;
    }

    /** E un raft (nu una dintre zone)? */
    public function isRack(): bool
    {
        return ! $this->isReceiving() && ! $this->isDispatch();
    }

    public function isBlocked(): bool
    {
        return $this->blockedReason !== null;
    }

    /** Pentru oameni: „Recepție”, „Expediere” sau codul raftului. */
    public function title(): string
    {
        return self::titleOf($this->code);
    }

    /** Numele unei locații după cod; null = în afara depozitului (marfa încărcată). */
    public static function titleOf(?string $code): string
    {
        return match ($code) {
            null            => 'Încărcată',
            self::RECEIVING => 'Recepție',
            self::DISPATCH  => 'Expediere',
            default         => $code,
        };
    }

    public function block(string $reason): self
    {
        if (! $this->isRack()) {
            throw new InvalidStockMove('Zona de ' . mb_strtolower($this->title()) . ' nu se blochează.');
        }
        $reason = trim($reason);
        if (mb_strlen($reason) < 3) {
            throw new InvalidStockMove('Scrie de ce e blocată locația (de exemplu: raft deteriorat).');
        }

        return new self($this->code, $this->row, $this->column, $this->level, mb_substr($reason, 0, 120));
    }

    public function unblock(): self
    {
        return new self($this->code, $this->row, $this->column, $this->level);
    }
}
