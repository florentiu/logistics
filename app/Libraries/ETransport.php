<?php

namespace App\Libraries;

use DOMDocument;
use LibXMLError;

/**
 * Declarațiile RO e-Transport (ANAF) pentru cursele flotei proprii.
 *
 * O declarație = o partidă = livrarea la un client, deci o cursă cu N opriri
 * are N declarații (N coduri UIT). Format: schema oficială v2
 * (app/ThirdParty/anaf/schema_ETR_v2_20230126.xsd), operațiunea 30 —
 * transport pe teritoriul național, scop 101 — comercializare.
 *
 * Obligatoriu (OUG 41/2022, Ordinul ANAF/AVR 1337/1268/2024): bunuri cu risc fiscal
 * ridicat (îmbrăcămintea și încălțămintea sunt pe listă), vehicul de cel puțin 2,5 t,
 * partida peste 500 kg brut sau peste 10.000 lei fără TVA. UIT-ul se cere cu cel mult
 * 3 zile înainte de plecare și e valabil 5 zile.
 */
class ETransport
{
    public const NS           = 'mfp:anaf:dgti:eTransport:declaratie:v2';
    public const LIMIT_KG     = 500;
    public const LIMIT_LEI    = 10000;
    private const SCHEMA      = APPPATH . 'ThirdParty/anaf/schema_ETR_v2_20230126.xsd';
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

    /**
     * @param array $company firma: name, cui, street, number, postalCode
     * @param array $depot   localitatea depozitului: name, county
     */
    public function __construct(private readonly array $company, private readonly array $depot)
    {
    }

    /** Ce lipsește din datele firmei ca să putem declara. */
    public function missingCompanyData(): array
    {
        $missing = [];
        if (trim($this->company['name'] ?? '') === '') {
            $missing[] = 'denumirea firmei';
        }
        if (! preg_match('/^(\d{2,10}|\d{13})$/', $this->company['cui'] ?? '')) {
            $missing[] = 'CUI-ul firmei';
        }
        if (trim($this->company['street'] ?? '') === '') {
            $missing[] = 'strada depozitului';
        }

        return $missing;
    }

    public static function plate(string $plate): string
    {
        return preg_replace('/[^0-9A-Z]/', '', strtoupper($plate));
    }

    /** Rezumatul unei partide: totaluri, dacă e obligatorie, ce lipsește. */
    public function summary(array $order): array
    {
        $lines   = $order['lines'] ?? [];
        $gross   = round(array_sum(array_column($lines, 'grossKg')), 2);
        $value   = round(array_sum(array_column($lines, 'valueLei')), 2);
        $missing = [];
        if (! $lines) {
            $missing[] = 'liniile de marfă';
        }
        if (empty($order['clientCui'])) {
            $missing[] = 'CUI-ul clientului';
        }
        if (empty($order['street'])) {
            $missing[] = 'strada de livrare';
        }

        return [
            'id'        => $order['id'],
            'stop'      => $order['stop'],
            'client'    => $order['client'],
            'clientCui' => $order['clientCui'],
            'address'   => trim(($order['street'] ?? '') . ' ' . ($order['streetNo'] ?? '')) . ", {$order['city']}, {$order['county']}",
            'lines'     => count($lines),
            'grossKg'   => $gross,
            'valueLei'  => $value,
            'required'  => $gross > self::LIMIT_KG || $value > self::LIMIT_LEI,
            'missing'   => $missing,
        ];
    }

    /** Declarația (XML) pentru livrarea unei comenzi cu duba dată. */
    public function xml(array $order, array $vehicle, string $date): string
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
            'codDeclarant' => $this->company['cui'] ?? '',
            'refDeclarant' => $order['id'],
        ]));
        $notification = $root->appendChild($el('notificare', ['codTipOperatiune' => self::OPERATION]));

        foreach ($order['lines'] ?? [] as $line) {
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
            'cod'      => $order['clientCui'] ?? null,
            'denumire' => $order['client'],
        ]));

        $notification->appendChild($el('dateTransport', [
            'nrVehicul'            => self::plate($vehicle['plate']),
            'codTaraOrgTransport'  => 'RO',
            'codOrgTransport'      => $this->company['cui'] ?? null,
            'denumireOrgTransport' => $this->company['name'],
            'dataTransport'        => $date,
        ]));

        $start = $notification->appendChild($el('locStartTraseuRutier'));
        $start->appendChild($el('locatie', [
            'codJudet'           => self::COUNTIES[$this->depot['county']] ?? null,
            'denumireLocalitate' => $this->depot['name'],
            'denumireStrada'     => $this->company['street'] ?? null,
            'numar'              => $this->company['number'] ?? null,
            'codPostal'          => $this->company['postalCode'] ?? null,
        ]));

        $end = $notification->appendChild($el('locFinalTraseuRutier'));
        $end->appendChild($el('locatie', [
            'codJudet'           => self::COUNTIES[$order['county']] ?? null,
            'denumireLocalitate' => $order['city'],
            'denumireStrada'     => $order['street'] ?? null,
            'numar'              => $order['streetNo'] ?? null,
            'codPostal'          => $order['postalCode'] ?? null,
        ]));

        $notification->appendChild($el('documenteTransport', [
            'tipDocument'   => self::DOC_AVIZ,
            'numarDocument' => $order['id'],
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

    public static function fileName(array $order, array $vehicle, string $date): string
    {
        return "eTransport_{$date}_" . self::plate($vehicle['plate']) . "_{$order['stop']}_{$order['id']}.xml";
    }
}
