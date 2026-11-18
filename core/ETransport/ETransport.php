<?php

namespace Tms\ETransport;

use DOMDocument;
use LibXMLError;
use Tms\Fleet\Vehicle;
use Tms\Orders\Order;
use Tms\Settings\Company;
use Tms\Settings\Depot;

/**
 * Declarațiile RO e-Transport (ANAF) pentru cursele flotei proprii.
 *
 * O declarație = o partidă = livrarea la un client, deci o cursă cu N opriri
 * are N declarații (N coduri UIT). Format: schema oficială v2
 * (schema/schema_ETR_v2_20230126.xsd), operațiunea 30 —
 * transport pe teritoriul național, scop 101 — comercializare.
 *
 * Obligatoriu (OUG 41/2022, Ordinul ANAF/AVR 1337/1268/2024): bunuri cu risc fiscal
 * ridicat (îmbrăcămintea și încălțămintea sunt pe listă), vehicul de cel puțin 2,5 t,
 * partida peste 500 kg brut sau peste 10.000 lei fără TVA. UIT-ul se cere cu cel mult
 * 3 zile înainte de plecare și e valabil 5 zile.
 */
final class ETransport
{
    public const NS           = 'mfp:anaf:dgti:eTransport:declaratie:v2';
    public const LIMIT_KG     = 500;
    public const LIMIT_LEI    = 10000;
    private const SCHEMA      = __DIR__ . '/schema/schema_ETR_v2_20230126.xsd';
    private const OPERATION   = '30';  // TTN — transport pe teritoriul național
    private const PURPOSE     = '101'; // comercializare
    private const DOC_AVIZ    = '30';  // aviz de însoțire a mărfii

    /** Codurile de județ din schema ANAF (după indicativul auto). */
    public const COUNTIES = [
        'AB' => 1, 'AR' => 2, 'AG' => 3, 'BC' => 4, 'BH' => 5, 'BN' => 6, 'BT' => 7, 'BV' => 8, 'BR' => 9,
        'BZ' => 10, 'CS' => 11, 'CL' => 51, 'CJ' => 12, 'CT' => 13, 'CV' => 14, 'DB' => 15, 'DJ' => 16,
        'GL' => 17, 'GR' => 52, 'GJ' => 18, 'HR' => 19, 'HD' => 20, 'IL' => 21, 'IS' => 22, 'IF' => 23,
        'MM' => 24, 'MH' => 25, 'B' => 40, 'MS' => 26, 'NT' => 27, 'OT' => 28, 'PH' => 29, 'SM' => 30,
        'SJ' => 31, 'SB' => 32, 'SV' => 33, 'TR' => 34, 'TM' => 35, 'TL' => 36, 'VS' => 37, 'VL' => 38,
        'VN' => 39,
    ];

    /** @param Depot $depot locul de plecare (strada și numărul sunt ale firmei) */
    public function __construct(private readonly Company $company, private readonly Depot $depot)
    {
    }

    /**
     * Ce lipsește din datele firmei ca să putem declara.
     *
     * @return list<string>
     */
    public function missingCompanyData(): array
    {
        $missing = [];
        if (trim($this->company->name) === '') {
            $missing[] = 'denumirea firmei';
        }
        if (! Company::isValidCui($this->company->cui)) {
            $missing[] = 'CUI-ul firmei';
        }
        if (trim($this->company->street) === '') {
            $missing[] = 'strada depozitului';
        }

        return $missing;
    }

    public static function plate(string $plate): string
    {
        return preg_replace('/[^0-9A-Z]/', '', strtoupper($plate));
    }

    /**
     * Rezumatul unei partide: totaluri, dacă e obligatorie, ce lipsește.
     *
     * @param ?int $stop oprirea pe cursă
     * @return array{id: string, stop: ?int, client: string, clientCui: ?string, address: string, lines: int, grossKg: float, valueLei: float, required: bool, missing: list<string>}
     */
    public function summary(Order $order, ?int $stop = null): array
    {
        $missing = [];
        if (! $order->lines) {
            $missing[] = 'liniile de marfă';
        }
        if (empty($order->clientCui)) {
            $missing[] = 'CUI-ul clientului';
        }
        if (empty($order->street)) {
            $missing[] = 'strada de livrare';
        }

        return [
            'id'        => $order->number,
            'stop'      => $stop,
            'client'    => $order->client,
            'clientCui' => $order->clientCui,
            'address'   => trim(($order->street ?? '') . ' ' . ($order->streetNo ?? '')) . ", {$order->city}, {$order->county}",
            'lines'     => count($order->lines),
            'grossKg'   => self::grossKg($order),
            'valueLei'  => self::valueLei($order),
            'required'  => self::isRequired($order),
            'missing'   => $missing,
        ];
    }

    /** Partida trece de prag (500 kg brut sau 10.000 lei fără TVA), deci se declară. */
    public static function isRequired(Order $order): bool
    {
        return self::grossKg($order) > self::LIMIT_KG || self::valueLei($order) > self::LIMIT_LEI;
    }

    private static function grossKg(Order $order): float
    {
        return round(array_sum(array_column($order->lines, 'grossKg')), 2);
    }

    private static function valueLei(Order $order): float
    {
        return round(array_sum(array_column($order->lines, 'valueLei')), 2);
    }

    /** Declarația (XML) pentru livrarea unei comenzi cu mașina dată. */
    public function xml(Order $order, Vehicle $vehicle, string $date): string
    {
        $doc               = new DOMDocument('1.0', 'UTF-8');
        $doc->formatOutput = true;

        $el = static function (string $name, array $attributes = []) use ($doc) {
            $node = $doc->createElementNS(self::NS, $name);
            foreach ($attributes as $key => $value) {
                if ($value !== null && $value !== '') {
                    $node->setAttribute($key, (string) $value);
                }
            }

            return $node;
        };
        $dec = static fn ($n) => number_format((float) $n, 2, '.', '');

        $root = $doc->appendChild($el('eTransport', [
            'codDeclarant' => $this->company->cui,
            'refDeclarant' => $order->number,
        ]));
        $notification = $root->appendChild($el('notificare', ['codTipOperatiune' => self::OPERATION]));

        foreach ($order->lines as $line) {
            $notification->appendChild($el('bunuriTransportate', [
                'codScopOperatiune' => self::PURPOSE,
                'codTarifar'        => $line['cn'],
                'denumireMarfa'     => $line['name'],
                'cantitate'         => $dec($line['qty']),
                'codUnitateMasura'  => $line['unit'],
                'greutateNeta'      => $dec($line['netKg']),
                'greutateBruta'     => $dec($line['grossKg']),
                'valoareLeiFaraTva' => $dec($line['valueLei']),
            ]));
        }

        $notification->appendChild($el('partenerComercial', [
            'codTara'  => 'RO',
            'cod'      => $order->clientCui,
            'denumire' => $order->client,
        ]));

        $notification->appendChild($el('dateTransport', [
            'nrVehicul'            => self::plate($vehicle->plate),
            'codTaraOrgTransport'  => 'RO',
            'codOrgTransport'      => $this->company->cui,
            'denumireOrgTransport' => $this->company->name,
            'dataTransport'        => $date,
        ]));

        $start = $notification->appendChild($el('locStartTraseuRutier'));
        $start->appendChild($el('locatie', [
            'codJudet'           => self::COUNTIES[$this->depot->county] ?? null,
            'denumireLocalitate' => $this->depot->name,
            'denumireStrada'     => $this->company->street,
            'numar'              => $this->company->number,
            'codPostal'          => $this->company->postalCode,
        ]));

        $end = $notification->appendChild($el('locFinalTraseuRutier'));
        $end->appendChild($el('locatie', [
            'codJudet'           => self::COUNTIES[$order->county] ?? null,
            'denumireLocalitate' => $order->city,
            'denumireStrada'     => $order->street,
            'numar'              => $order->streetNo,
            'codPostal'          => $order->postalCode,
        ]));

        $notification->appendChild($el('documenteTransport', [
            'tipDocument'   => self::DOC_AVIZ,
            'numarDocument' => $order->number,
            'dataDocument'  => $date,
        ]));

        return $doc->saveXML();
    }

    /**
     * Verifică XML-ul pe schema oficială ANAF.
     *
     * @return list<string> erorile (goală = valid)
     */
    public static function validate(string $xml): array
    {
        $previous = libxml_use_internal_errors(true);
        libxml_clear_errors();

        $doc = new DOMDocument();
        $doc->loadXML($xml);
        $doc->schemaValidate(self::SCHEMA);

        $errors = array_map(static fn (LibXMLError $e) => trim($e->message), libxml_get_errors());
        libxml_clear_errors();
        libxml_use_internal_errors($previous);

        return array_values(array_unique($errors));
    }

    /** Numele fișierului: ziua, mașina, oprirea și comanda. */
    public static function fileName(Order $order, int $stop, Vehicle $vehicle, string $date): string
    {
        return "eTransport_{$date}_" . self::plate($vehicle->plate) . "_{$stop}_{$order->number}.xml";
    }
}
