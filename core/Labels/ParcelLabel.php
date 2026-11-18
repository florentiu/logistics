<?php

namespace Tms\Labels;

use Tms\Geo\Locations;
use Tms\Orders\Order;
use Tms\Orders\Package;

/**
 * Foaia din tiplă a unui colet. Câmpurile se pot corecta (LabelField); foaia
 * ține minte ce s-a corectat („edited”). Se citește, nu se schimbă: with() dă
 * o foaie nouă.
 */
final readonly class ParcelLabel
{
    /** @param array<string, mixed> $data forma din view și din API (vezi toArray) */
    private function __construct(private array $data)
    {
    }

    /** Foaia completată automat pentru coletul $n din comandă. */
    public static function sheet(
        Order $order,
        Package $package,
        int $n,
        string $link,
        string $qr,
        LabelTransport $transport,
        Sender $sender,
        string $date,
    ): self {
        return new self([
            'code'      => (string) new ParcelCode($order->number, $n),
            'n'         => $n,
            'total'     => count($order->packages),
            'link'      => $link,
            'qr'        => $qr,
            'order'     => $order->number,
            'received'  => $order->receivedAt,
            'date'      => $date,
            'recipient' => [
                'name'   => $order->client,
                'cui'    => $order->clientCui,
                'street' => trim(($order->street ?? '') . ' ' . ($order->streetNo ?? '')),
                'city'   => $order->city,
                'county' => Locations::COUNTY_NAMES[$order->county] ?? $order->county,
                'postal' => $order->postalCode,
            ],
            'sender'    => $sender->toArray(),
            'transport' => $transport->toArray($order),
            'notes'     => '',
            'edited'    => [],
            // ce e în cutie nu știm încă (vine din ERP); până atunci se scrie pe foaie
            'content' => [
                'name' => '',
                'qty'  => '',
                'unit' => '',
                'dims' => "{$package->l} × {$package->w} × {$package->h} cm",
                'kg'   => $package->kg,
            ],
        ]);
    }

    public function code(): string
    {
        return $this->data['code'];
    }

    public function n(): int
    {
        return $this->data['n'];
    }

    /** Câte colete are comanda. */
    public function total(): int
    {
        return $this->data['total'];
    }

    public function orderNumber(): string
    {
        return $this->data['order'];
    }

    public function get(LabelField $field): mixed
    {
        return self::read($this->data, $field);
    }

    /**
     * Foaia cu câmpurile date (cheie → valoare); câmpurile necunoscute se sar.
     * Ce diferă de valoarea de acum se marchează ca modificat.
     *
     * @param array<string, mixed> $values
     */
    public function with(array $values): self
    {
        $data = $this->data;
        foreach ($values as $key => $value) {
            $field = LabelField::tryFrom((string) $key);
            if ($field === null) {
                continue;
            }
            if ((string) self::read($data, $field) !== (string) $value) {
                $data['edited'][] = $field->value;
            }
            $data = self::write($data, $field, $value);
        }
        $data['edited'] = array_values(array_unique($data['edited']));

        return new self($data);
    }

    /** @return array<string, mixed> */
    public function toArray(): array
    {
        return $this->data;
    }

    private static function read(array $data, LabelField $field): mixed
    {
        foreach ($field->path() as $part) {
            $data = $data[$part] ?? null;
        }

        return $data;
    }

    private static function write(array $data, LabelField $field, mixed $value): array
    {
        $path = $field->path();
        if (count($path) === 1) {
            $data[$path[0]] = $value;
        } else {
            $data[$path[0]][$path[1]] = $value;
        }

        return $data;
    }
}
