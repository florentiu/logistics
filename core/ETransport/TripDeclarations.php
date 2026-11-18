<?php

namespace Tms\ETransport;

use Tms\Planning\Depot;
use Tms\Planning\PlanService;

/**
 * Declarațiile RO e-Transport pentru cursa unei dube din planul de azi.
 * $date = ziua transportului.
 */
final class TripDeclarations
{
    public function __construct(private readonly PlanService $planning)
    {
    }

    /** Ce trebuie declarat pe cursă: totaluri, obligativitate, erori de schemă. */
    public function summary(string $vehicleId, string $date): array
    {
        [$vehicle, $plan, $eTransport] = $this->trip($vehicleId);

        $consignments = array_map(static function (array $order) use ($eTransport, $vehicle, $date) {
            $errors = ETransport::validate($eTransport->xml($order, $vehicle, $date));

            return $eTransport->summary($order) + [
                'valid'  => ! $errors,
                'errors' => array_slice($errors, 0, 3),
                'file'   => ETransport::fileName($order, $vehicle, $date),
            ];
        }, $vehicle['orders']);

        return [
            'vehicle'        => ['id' => $vehicle['id'], 'plate' => $vehicle['plate'], 'plateCode' => ETransport::plate($vehicle['plate']), 'destination' => $vehicle['destination']],
            'date'           => $date,
            'planConfirmed'  => $plan['confirmedAt'] !== null,
            'missingCompany' => $eTransport->missingCompanyData(),
            'limits'         => ['kg' => ETransport::LIMIT_KG, 'lei' => ETransport::LIMIT_LEI],
            'consignments'   => $consignments,
        ];
    }

    /**
     * Declarația unei livrări de pe cursă, verificată pe schema ANAF.
     *
     * @return array{name: string, xml: string}
     */
    public function declaration(string $vehicleId, string $orderNumber, string $date): array
    {
        [$vehicle, , $eTransport] = $this->trip($vehicleId);

        $order = current(array_filter($vehicle['orders'], static fn ($o) => $o['id'] === $orderNumber));
        if (! $order) {
            throw new OrderNotOnTrip($orderNumber, $vehicle['plate']);
        }

        $xml    = $eTransport->xml($order, $vehicle, $date);
        $errors = ETransport::validate($xml);
        if ($errors) {
            throw InvalidDeclaration::for($eTransport, $errors);
        }

        return ['name' => ETransport::fileName($order, $vehicle, $date), 'xml' => $xml];
    }

    /**
     * Toate declarațiile cursei (sau doar cele obligatorii), verificate înainte.
     *
     * @return array{name: string, files: array<string, string>} numele arhivei, fișier → XML
     */
    public function archive(string $vehicleId, string $date, bool $onlyRequired): array
    {
        [$vehicle, , $eTransport] = $this->trip($vehicleId);

        $orders = array_values(array_filter(
            $vehicle['orders'],
            static fn ($o) => ! $onlyRequired || $eTransport->summary($o)['required'],
        ));
        if (! $orders) {
            throw new NothingToDeclare();
        }

        $files = [];
        foreach ($orders as $order) {
            $xml    = $eTransport->xml($order, $vehicle, $date);
            $errors = ETransport::validate($xml);
            if ($errors) {
                throw InvalidDeclaration::for($eTransport, ["{$order['id']}: " . $errors[0]]);
            }
            $files[ETransport::fileName($order, $vehicle, $date)] = $xml;
        }

        return [
            'name'  => "eTransport_{$date}_" . ETransport::plate($vehicle['plate']) . ($onlyRequired ? '_obligatorii' : '') . '.zip',
            'files' => $files,
        ];
    }

    /** @return array{0: array, 1: array, 2: ETransport} cursa, planul, generatorul */
    private function trip(string $vehicleId): array
    {
        $plan    = $this->planning->plan();
        $vehicle = current(array_filter($plan['vehicles'], static fn ($v) => $v['id'] === $vehicleId));
        if (! $vehicle || ! $vehicle['orders']) {
            throw new TripNotFound();
        }

        return [$vehicle, $plan, new ETransport($plan['settings']['company'], Depot::locate($plan['settings']['depot']))];
    }
}
