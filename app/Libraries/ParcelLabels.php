<?php

namespace App\Libraries;

use App\Models\OrderModel;
use chillerlan\QRCode\Common\EccLevel;
use chillerlan\QRCode\Output\QRMarkupSVG;
use chillerlan\QRCode\QRCode;
use chillerlan\QRCode\QROptions;
use Tms\Demo\DemoData;
use Tms\ETransport\ETransport;
use Tms\Geo\Locations;
use Tms\Planning\Depot;
use Tms\Planning\Planner;
use Tms\Planning\PlanService;

/**
 * Foaia din tiplă: câte una pe colet, completată automat din comandă
 * și din planul de transport de azi. Orice câmp se poate corecta de mână;
 * corecturile se păstrează în label_overrides.
 */
class ParcelLabels
{
    /**
     * Câmpurile care se pot corecta: cheie => [nivel, etichetă].
     * „comanda” se aplică tuturor coletelor comenzii, „colet” doar coletului.
     */
    public const FIELDS = [
        'recipient.name'        => ['comanda', 'Destinatar'],
        'recipient.street'      => ['comanda', 'Stradă și număr'],
        'recipient.city'        => ['comanda', 'Localitate'],
        'recipient.county'      => ['comanda', 'Județ'],
        'recipient.postal'      => ['comanda', 'Cod poștal'],
        'recipient.cui'         => ['comanda', 'CUI'],
        'date'                  => ['comanda', 'Data livrării'],
        'transport.label'       => ['comanda', 'Transport'],
        'transport.plate'       => ['comanda', 'Număr mașină'],
        'transport.destination' => ['comanda', 'Cursa spre'],
        'transport.stop'        => ['comanda', 'Oprirea'],
        'transport.uit'         => ['comanda', 'Cod UIT e-Transport'],
        'transport.awb'         => ['comanda', 'AWB'],
        'content.name'          => ['colet', 'Conținut'],
        'content.qty'           => ['colet', 'Cantitate'],
        'content.unit'          => ['colet', 'Unitate'],
        'content.dims'          => ['colet', 'Dimensiuni'],
        'content.kg'            => ['colet', 'Greutate (kg)'],
        'notes'                 => ['colet', 'Observații'],
    ];

    private PlanService $planning;
    private ?array $plan = null;
    private ?QROptions $qrOptions = null;

    public function __construct(?PlanService $planning = null)
    {
        $this->planning = $planning ?? service('planService');
    }

    private function plan(): array
    {
        return $this->plan ??= $this->planning->plan();
    }

    /** Foile pentru toate coletele unei comenzi (cu corecturile salvate, dacă $edited). */
    public function forOrder(string $number, string $date, bool $edited = true): ?array
    {
        $row = (new OrderModel())->where('number', $number)->first();
        if (! $row) {
            return null;
        }

        $plan    = $this->plan();
        $planned = current(array_filter($plan['orders'], static fn ($o) => $o['id'] === $number)) ?: null;
        $order   = $planned ?? Planner::base($row, new \DateTimeImmutable());
        $vehicle = $planned && $planned['vehicleId']
            ? current(array_filter($plan['vehicles'], static fn ($v) => $v['id'] === $planned['vehicleId']))
            : null;
        $method = $planned['method'] ?? ($this->planning->transportFor([$number])[$number]['method'] ?? null);

        $labels = $this->labels($order, $method, $vehicle ?: null, $date);

        return $edited ? $this->withOverrides($labels) : $labels;
    }

    /** Foile pentru toate coletele unei curse, în ordinea opririlor. */
    public function forTrip(string $vehicleId, string $date): ?array
    {
        $vehicle = current(array_filter($this->plan()['vehicles'], static fn ($v) => $v['id'] === $vehicleId));
        if (! $vehicle || ! $vehicle['orders']) {
            return null;
        }

        $labels = [];
        foreach ($vehicle['orders'] as $order) {
            array_push($labels, ...$this->withOverrides($this->labels($order, 'flota', $vehicle, $date)));
        }

        return ['vehicle' => $vehicle, 'labels' => $labels];
    }

    private function labels(array $order, ?string $method, ?array $vehicle, string $date): array
    {
        $settings   = $this->plan()['settings'];
        $depot      = Depot::locate($settings['depot']);
        $eTransport = new ETransport($settings['company'], $depot);
        $summary    = $eTransport->summary($order + ['stop' => $order['stop'] ?? null]);
        $packages   = $order['packages'];
        $total      = count($packages);

        $transport = match ($method) {
            'flota'        => 'Mașina proprie',
            'platforma'    => 'Platformă curierat',
            'curier'       => 'Curier',
            'maine'        => 'Planul de mâine',
            'neplanificat' => 'De planificat',
            default        => '—',
        };

        $labels = [];
        foreach ($packages as $i => $package) {
            $n       = $i + 1;
            $product = DemoData::productFor($package);
            $code    = sprintf('%s-%02d', $order['id'], $n);
            $link    = site_url("colet/{$order['id']}/{$n}");

            $labels[] = [
                'code'      => $code,
                'n'         => $n,
                'total'     => $total,
                'link'      => $link,
                'qr'        => $this->qr($link),
                'order'     => $order['id'],
                'received'  => $order['receivedAt'] ?? null,
                'date'      => $date,
                'recipient' => [
                    'name'    => $order['client'],
                    'cui'     => $order['clientCui'] ?? null,
                    'street'  => trim(($order['street'] ?? '') . ' ' . ($order['streetNo'] ?? '')),
                    'city'    => $order['city'],
                    'county'  => Locations::COUNTY_NAMES[$order['county']] ?? $order['county'],
                    'postal'  => $order['postalCode'] ?? null,
                ],
                'sender' => [
                    'name'   => $settings['company']['name'],
                    'cui'    => $settings['company']['cui'] ?: null,
                    'street' => trim($settings['company']['street'] . ' ' . $settings['company']['number']),
                    'city'   => $depot['name'],
                    'county' => Locations::COUNTY_NAMES[$depot['county']] ?? $depot['county'],
                ],
                'transport' => [
                    'method'      => $method,
                    'label'       => $transport,
                    'plate'       => $vehicle['plate'] ?? null,
                    'destination' => $vehicle['destination'] ?? null,
                    'stop'        => $order['stop'] ?? null,
                    'stops'       => $vehicle ? count($vehicle['orders']) : null,
                    'uitRequired' => $method === 'flota' && $summary['required'],
                    'uit'         => '',
                    'awb'         => '',
                ],
                'notes'   => '',
                'edited'  => [],
                'content' => [
                    'name'  => $product['name'],
                    'qty'   => $product['perBox'],
                    'unit'  => $product['unit'] === 'PR' ? 'perechi' : 'buc.',
                    'dims'  => "{$package['l']} × {$package['w']} × {$package['h']} cm",
                    'kg'    => $package['kg'],
                ],
            ];
        }

        return $labels;
    }

    // ---------- Corecturi de mână ----------

    public static function get(array $label, string $key): mixed
    {
        $value = $label;
        foreach (explode('.', $key) as $part) {
            $value = $value[$part] ?? null;
        }

        return $value;
    }

    public static function set(array $label, string $key, mixed $value): array
    {
        $parts = explode('.', $key);
        if (count($parts) === 1) {
            $label[$key] = $value;
        } else {
            $label[$parts[0]][$parts[1]] = $value;
        }

        return $label;
    }

    /** Aplică pe o foaie câmpurile date (cheie => valoare) și le marchează ca modificate. */
    public static function apply(array $label, array $fields): array
    {
        foreach ($fields as $key => $value) {
            if (! isset(self::FIELDS[$key])) {
                continue;
            }
            if ((string) self::get($label, $key) !== (string) $value) {
                $label['edited'][] = $key;
            }
            $label = self::set($label, $key, $value);
        }
        $label['edited'] = array_values(array_unique($label['edited']));

        return $label;
    }

    private function withOverrides(array $labels): array
    {
        if (! $labels) {
            return $labels;
        }
        $order = $labels[0]['order'];
        $keys  = [$order, ...array_column($labels, 'code')];
        $rows  = db_connect()->table('label_overrides')->whereIn('key', $keys)->get()->getResultArray();
        $saved = array_map(static fn ($r) => json_decode($r['fields'], true) ?: [], array_column($rows, null, 'key'));

        return array_map(static fn ($l) => self::apply($l, ($saved[$order] ?? []) + ($saved[$l['code']] ?? [])), $labels);
    }

    /**
     * Verifică și curăță valorile din formular.
     *
     * @return array{0: array<string, string>, 1: array<string, string>} [valori, erori]
     */
    public static function clean(array $input): array
    {
        $values = [];
        $errors = [];
        foreach (self::FIELDS as $key => [, $label]) {
            if (! array_key_exists($key, $input)) {
                continue;
            }
            $value = mb_substr(trim((string) $input[$key]), 0, 150);

            if ($key === 'date' && ! \DateTimeImmutable::createFromFormat('!Y-m-d', $value)) {
                $errors[$key] = 'Alege o dată.';
            } elseif (in_array($key, ['content.qty', 'content.kg'], true) && $value !== '' && (! is_numeric(str_replace(',', '.', $value)) || (float) str_replace(',', '.', $value) < 0)) {
                $errors[$key] = 'Trebuie să fie un număr.';
            } elseif ($key === 'transport.stop' && $value !== '' && ! ctype_digit($value)) {
                $errors[$key] = 'Trebuie să fie un număr întreg.';
            }
            $values[$key] = $value;
        }

        return [$values, $errors];
    }

    /**
     * Salvează corecturile unui colet: câmpurile de comandă pentru toată comanda,
     * cele de colet doar pentru el. Ce e la fel ca datele automate nu se salvează.
     */
    public function save(string $order, int $n, string $date, array $values): void
    {
        $auto = $this->forOrder($order, $date, false)[$n - 1] ?? null;
        if (! $auto) {
            return;
        }

        $levels = ['comanda' => [], 'colet' => []];
        foreach ($values as $key => $value) {
            if (isset(self::FIELDS[$key]) && (string) self::get($auto, $key) !== (string) $value) {
                $levels[self::FIELDS[$key][0]][$key] = $value;
            }
        }

        $table = db_connect()->table('label_overrides');
        foreach (['comanda' => $order, 'colet' => $auto['code']] as $level => $key) {
            $table->where('key', $key)->delete();
            if ($levels[$level]) {
                $table->insert(['key' => $key, 'fields' => json_encode($levels[$level], JSON_UNESCAPED_UNICODE), 'updated_at' => date('Y-m-d H:i:s')]);
            }
        }
    }

    /** Șterge corecturile: ale coletului și pe cele ale comenzii lui. */
    public function reset(string $order, int $n): void
    {
        db_connect()->table('label_overrides')->whereIn('key', [$order, sprintf('%s-%02d', $order, $n)])->delete();
    }

    /** Toate cheile cu corecturi (pentru a marca coletele modificate în listă). */
    public static function editedKeys(): array
    {
        return array_column(db_connect()->table('label_overrides')->select('key')->get()->getResultArray(), 'key');
    }

    /**
     * Cod QR ca SVG (vectorial, clar la print).
     * Câte un QRCode nou pentru fiecare cod: render() adaugă la datele de dinainte.
     */
    private function qr(string $data): string
    {
        $this->qrOptions ??= new QROptions([
            'outputInterface'  => QRMarkupSVG::class,
            'outputBase64'     => false,
            'eccLevel'         => EccLevel::M,
            'addQuietzone'     => true,
            'quietzoneSize'    => 1,
            'svgAddXmlHeader'  => false,
            'drawLightModules' => false,
            'connectPaths'     => true,
        ]);

        return (new QRCode($this->qrOptions))->render($data);
    }
}
