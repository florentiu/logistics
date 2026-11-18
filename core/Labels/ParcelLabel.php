<?php

namespace Tms\Labels;

use Tms\Orders\Order;
use Tms\Orders\Package;

/**
 * Foaia din tiplă a unui colet: destinatarul, expeditorul, transportul și conținutul,
 * fiecare bloc cu tipurile lui. Câmpurile din LabelField se pot corecta; foaia ține
 * minte ce s-a corectat (edited). Nu se schimbă: with() dă o foaie nouă.
 */
final readonly class ParcelLabel
{
    use Correctable {
        withValue as private;
    }

    /** @param list<string> $edited câmpurile corectate de mână (valorile din LabelField) */
    public function __construct(
        public string $code,
        public int $n,
        public int $total,
        public string $link,
        public string $qr,
        public string $order,
        public string $received,
        public string $date,
        public Recipient $recipient,
        public Sender $sender,
        public TransportBlock $transport,
        public string $notes,
        public array $edited,
        public Content $content,
    ) {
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
        return new self(
            code: (string) new ParcelCode($order->number, $n),
            n: $n,
            total: count($order->packages),
            link: $link,
            qr: $qr,
            order: $order->number,
            received: $order->receivedAt,
            date: $date,
            recipient: Recipient::of($order),
            sender: $sender,
            transport: $transport->block($order),
            notes: '',
            edited: [],
            content: Content::of($package),
        );
    }

    public function get(LabelField $field): mixed
    {
        [$first, $second] = $field->path() + [1 => null];

        return $second === null ? $this->{$first} : $this->{$first}->{$second};
    }

    /**
     * Foaia cu câmpurile date (cheie → valoare); câmpurile necunoscute se sar.
     * Ce diferă de valoarea de acum se marchează ca modificat.
     *
     * @param array<string, mixed> $values
     */
    public function with(array $values): self
    {
        $label  = $this;
        $edited = $this->edited;
        foreach ($values as $key => $value) {
            $field = LabelField::tryFrom((string) $key);
            if ($field === null) {
                continue;
            }
            if ((string) $label->get($field) !== (string) $value) {
                $edited[] = $field->value;
            }
            $label = $label->set($field, $value);
        }

        return $label->withValue('edited', array_values(array_unique($edited)));
    }

    /**
     * Forma de date a foii (pentru referințele din teste).
     *
     * @return array<string, mixed>
     */
    public function toArray(): array
    {
        return [
            'code'      => $this->code,
            'n'         => $this->n,
            'total'     => $this->total,
            'link'      => $this->link,
            'qr'        => $this->qr,
            'order'     => $this->order,
            'received'  => $this->received,
            'date'      => $this->date,
            'recipient' => $this->recipient->toArray(),
            'sender'    => $this->sender->toArray(),
            'transport' => $this->transport->toArray(),
            'notes'     => $this->notes,
            'edited'    => $this->edited,
            'content'   => $this->content->toArray(),
        ];
    }

    /** Câmpul $field cu altă valoare: pe foaie (date, notes) sau în blocul lui. */
    private function set(LabelField $field, mixed $value): self
    {
        [$first, $second] = $field->path() + [1 => null];

        return $second === null
            ? $this->withValue($first, $value)
            : $this->withValue($first, $this->{$first}->withValue($second, $value));
    }
}
