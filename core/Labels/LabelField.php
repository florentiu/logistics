<?php

namespace Tms\Labels;

use DateTimeImmutable;

/** Câmpurile unei foi care se pot corecta de mână. Valoarea e calea în foaie („recipient.name”). */
enum LabelField: string
{
    case RecipientName        = 'recipient.name';
    case RecipientStreet      = 'recipient.street';
    case RecipientCity        = 'recipient.city';
    case RecipientCounty      = 'recipient.county';
    case RecipientPostal      = 'recipient.postal';
    case RecipientCui         = 'recipient.cui';
    case Date                 = 'date';
    case TransportLabel       = 'transport.label';
    case TransportPlate       = 'transport.plate';
    case TransportDestination = 'transport.destination';
    case TransportStop        = 'transport.stop';
    case TransportUit         = 'transport.uit';
    case TransportAwb         = 'transport.awb';
    case ContentName          = 'content.name';
    case ContentQty           = 'content.qty';
    case ContentUnit          = 'content.unit';
    case ContentDims          = 'content.dims';
    case ContentKg            = 'content.kg';
    case Notes                = 'notes';

    /** Conținutul și observațiile țin de colet; restul, de toată comanda. */
    public function level(): LabelLevel
    {
        return match ($this) {
            self::ContentName, self::ContentQty, self::ContentUnit, self::ContentDims, self::ContentKg, self::Notes => LabelLevel::Colet,
            default => LabelLevel::Comanda,
        };
    }

    public function label(): string
    {
        return match ($this) {
            self::RecipientName        => 'Destinatar',
            self::RecipientStreet      => 'Stradă și număr',
            self::RecipientCity        => 'Localitate',
            self::RecipientCounty      => 'Județ',
            self::RecipientPostal      => 'Cod poștal',
            self::RecipientCui         => 'CUI',
            self::Date                 => 'Data livrării',
            self::TransportLabel       => 'Transport',
            self::TransportPlate       => 'Număr mașină',
            self::TransportDestination => 'Cursa spre',
            self::TransportStop        => 'Oprirea',
            self::TransportUit         => 'Cod UIT e-Transport',
            self::TransportAwb         => 'AWB',
            self::ContentName          => 'Conținut',
            self::ContentQty           => 'Cantitate',
            self::ContentUnit          => 'Unitate',
            self::ContentDims          => 'Dimensiuni',
            self::ContentKg            => 'Greutate (kg)',
            self::Notes                => 'Observații',
        };
    }

    /** Ce nu e în regulă cu valoarea (null = e bună). Câmpurile goale sunt voie, în afară de dată. */
    public function error(string $value): ?string
    {
        return match (true) {
            $this === self::Date && ! DateTimeImmutable::createFromFormat('!Y-m-d', $value) => 'Alege o dată.',
            $this->isQuantity() && $value !== '' && ! self::isNonNegativeNumber($value)    => 'Trebuie să fie un număr.',
            $this === self::TransportStop && $value !== '' && ! ctype_digit($value)          => 'Trebuie să fie un număr întreg.',
            default                                                                          => null,
        };
    }

    /** @return list<string> calea în foaie: ['recipient', 'name'] */
    public function path(): array
    {
        return explode('.', $this->value);
    }

    private function isQuantity(): bool
    {
        return $this === self::ContentQty || $this === self::ContentKg;
    }

    /** Număr pozitiv, cu punct sau virgulă („9,5”). */
    private static function isNonNegativeNumber(string $value): bool
    {
        $number = str_replace(',', '.', $value);

        return is_numeric($number) && (float) $number >= 0;
    }
}
