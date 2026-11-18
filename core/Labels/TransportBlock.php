<?php

namespace Tms\Labels;

use Tms\Transport\Method;
use Tms\Transport\OrderTransport;

/**
 * Blocul „transport” de pe foaie: cu ce pleacă, mașina și oprirea (flota), UIT-ul
 * sau AWB-ul. Textele de pe foaie se pot corecta; cu ce pleacă, nu.
 */
final readonly class TransportBlock
{
    use Correctable;

    /**
     * @param int|string|null $stop        automat, a câta oprire e; corectat, ce s-a scris
     * @param ?int            $stops       câte opriri are cursa
     * @param bool            $uitRequired partida trece de pragul e-Transport
     */
    public function __construct(
        public OrderTransport $transport,
        public string $label,
        public ?string $plate,
        public ?string $destination,
        public int|string|null $stop,
        public ?int $stops,
        public bool $uitRequired,
        public string $uit = '',
        public string $awb = '',
    ) {
    }

    /** Pleacă cu flota proprie: pe foaie apar oprirea și UIT-ul. */
    public function isFleet(): bool
    {
        return $this->transport->method === Method::Flota;
    }

    /** Pleacă prin platformă sau curier: pe foaie apare AWB-ul. */
    public function isCourier(): bool
    {
        return in_array($this->transport->method, [Method::Platforma, Method::Curier], true);
    }

    /** @return array<string, mixed> */
    public function toArray(): array
    {
        return [
            'method'      => $this->transport->key(),
            'label'       => $this->label,
            'plate'       => $this->plate,
            'destination' => $this->destination,
            'stop'        => $this->stop,
            'stops'       => $this->stops,
            'uitRequired' => $this->uitRequired,
            'uit'         => $this->uit,
            'awb'         => $this->awb,
        ];
    }
}
