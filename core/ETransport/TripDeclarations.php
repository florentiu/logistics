<?php

namespace Tms\ETransport;

use Tms\Planning\DayPlan;
use Tms\Planning\PlannedOrder;
use Tms\Planning\PlanService;
use Tms\Planning\Trip;

/**
 * Declarațiile RO e-Transport pentru cursa unei dube din planul de azi.
 * $date = ziua transportului.
 */
final class TripDeclarations
{
    public function __construct(private readonly PlanService $planning)
    {
    }

    /**
     * Ce trebuie declarat pe cursă: totaluri, obligativitate, erori de schemă.
     *
     * @return array<string, mixed>
     */
    public function summary(string $vehicleId, string $date): array
    {
        [$day, $trip, $eTransport] = $this->trip($vehicleId);

        $consignments = array_map(static function (PlannedOrder $stop) use ($eTransport, $trip, $date) {
            $errors = ETransport::validate($eTransport->xml($stop->order, $trip->vehicle, $date));

            return $eTransport->summary($stop->order, $stop->stop) + [
                'valid'  => ! $errors,
                'errors' => array_slice($errors, 0, 3),
                'file'   => ETransport::fileName($stop->order, $stop->stop, $trip->vehicle, $date),
            ];
        }, $trip->stops);

        return [
            'vehicle'        => [
                'id'          => $trip->vehicle->id,
                'plate'       => $trip->vehicle->plate,
                'plateCode'   => ETransport::plate($trip->vehicle->plate),
                'destination' => $trip->destination,
            ],
            'date'           => $date,
            'planConfirmed'  => $day->isConfirmed(),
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
        [, $trip, $eTransport] = $this->trip($vehicleId);

        $stop   = $trip->stopFor($orderNumber) ?? throw new OrderNotOnTrip($orderNumber, $trip->vehicle->plate);
        $xml    = $eTransport->xml($stop->order, $trip->vehicle, $date);
        $errors = ETransport::validate($xml);
        if ($errors) {
            throw InvalidDeclaration::for($eTransport, $errors);
        }

        return ['name' => ETransport::fileName($stop->order, $stop->stop, $trip->vehicle, $date), 'xml' => $xml];
    }

    /**
     * Toate declarațiile cursei (sau doar cele obligatorii), verificate înainte.
     *
     * @return array{name: string, files: array<string, string>} numele arhivei, fișier → XML
     */
    public function archive(string $vehicleId, string $date, bool $onlyRequired): array
    {
        [, $trip, $eTransport] = $this->trip($vehicleId);

        $stops = array_values(array_filter(
            $trip->stops,
            static fn (PlannedOrder $stop) => ! $onlyRequired || ETransport::isRequired($stop->order),
        ));
        if (! $stops) {
            throw new NothingToDeclare();
        }

        $files = [];
        foreach ($stops as $stop) {
            $xml    = $eTransport->xml($stop->order, $trip->vehicle, $date);
            $errors = ETransport::validate($xml);
            if ($errors) {
                throw InvalidDeclaration::for($eTransport, ["{$stop->order->number}: " . $errors[0]]);
            }
            $files[ETransport::fileName($stop->order, $stop->stop, $trip->vehicle, $date)] = $xml;
        }

        return [
            'name'  => "eTransport_{$date}_" . ETransport::plate($trip->vehicle->plate) . ($onlyRequired ? '_obligatorii' : '') . '.zip',
            'files' => $files,
        ];
    }

    /** @return array{0: DayPlan, 1: Trip, 2: ETransport} ziua, cursa, generatorul */
    private function trip(string $vehicleId): array
    {
        $day  = $this->planning->plan();
        $trip = $day->plan->trip($vehicleId);
        if ($trip === null || $trip->isEmpty()) {
            throw new TripNotFound();
        }

        return [$day, $trip, new ETransport($day->settings->company, $day->settings->depot)];
    }
}
