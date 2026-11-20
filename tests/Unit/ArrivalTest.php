<?php

use App\Synthetic\Cui;
use Random\Engine\Mt19937;
use Random\Randomizer;
use Tests\TestCase;
use Tms\Inbound\Arrival;
use Tms\Inbound\ArrivalLine;
use Tms\Inbound\ArrivalStatus;
use Tms\Inbound\InvalidArrivalStep;

/**
 * O sosire de marfă: pașii permiși (poartă → rampă → recepție → plecare), întârzierea,
 * așteptarea la poartă și diferențele de la recepție (lipsă, în plus, deteriorat).
 *
 * @internal
 */
final class ArrivalTest extends TestCase
{
    public function testTheTruckGoesThroughGateDockReceiptAndDeparture(): void
    {
        $arrival = $this->arrival()->checkIn(' b 214  mkd ', $this->at('09:58'));
        $this->assertSame([ArrivalStatus::AtGate, 'B 214 MKD'], [$arrival->status, $arrival->plate]);

        $arrival = $arrival->dockAt(2, $this->at('10:10'));
        $this->assertSame([ArrivalStatus::Unloading, 2], [$arrival->status, $arrival->dock]);

        $arrival = $arrival->receive(['SKU-1' => ['received' => 96, 'damaged' => 0], 'SKU-2' => ['received' => 30, 'damaged' => 0]], $this->at('10:55'));
        $this->assertSame(ArrivalStatus::Received, $arrival->status);
        $this->assertSame([], $arrival->issues());
        $this->assertFalse($arrival->hasOpenIssues());

        $arrival = $arrival->depart($this->at('11:10'));
        $this->assertSame(ArrivalStatus::Departed, $arrival->status);
        $this->assertSame(['09:58', '10:10', '10:55', '11:10'], array_map(static fn (?DateTimeImmutable $t) => $t?->format('H:i'), [$arrival->arrivedAt, $arrival->dockedAt, $arrival->receivedAt, $arrival->departedAt]));
    }

    public function testStepsOnlyFollowEachOther(): void
    {
        $scheduled = $this->arrival();
        foreach ([
            'să tragă la rampă'      => static fn () => $scheduled->dockAt(1, new DateTimeImmutable()),
            'să fie recepționată'    => static fn () => $scheduled->receive([], new DateTimeImmutable()),
            'să plece'               => static fn () => $scheduled->depart(new DateTimeImmutable()),
            'să intre pe poartă'     => static fn () => $scheduled->checkIn('B 1 ABC', new DateTimeImmutable())->checkIn('B 1 ABC', new DateTimeImmutable()),
            'să fie anulată'         => static fn () => $scheduled->checkIn('B 1 ABC', new DateTimeImmutable())->cancel(),
            'numărul de înmatriculare' => static fn () => $scheduled->checkIn('  ', new DateTimeImmutable()),
            'Lipsește cantitatea'    => static fn () => $scheduled->checkIn('B 1 ABC', new DateTimeImmutable())->dockAt(1, new DateTimeImmutable())->receive(['SKU-1' => ['received' => 1, 'damaged' => 0]], new DateTimeImmutable()),
            'cel mult cele primite'  => static fn () => $scheduled->checkIn('B 1 ABC', new DateTimeImmutable())->dockAt(1, new DateTimeImmutable())->receive(['SKU-1' => ['received' => 2, 'damaged' => 3], 'SKU-2' => ['received' => 30, 'damaged' => 0]], new DateTimeImmutable()),
            'nu are niciun produs'   => static fn () => Arrival::announce('AVZ-0', 'X', null, new DateTimeImmutable(), 60, 1, null, [], new DateTimeImmutable()),
        ] as $message => $step) {
            try {
                $step();
                $this->fail("Trebuia refuzat: {$message}");
            } catch (InvalidArrivalStep $e) {
                $this->assertStringContainsString($message, $e->getMessage());
            }
        }
        $this->assertSame(ArrivalStatus::Cancelled, $scheduled->cancel()->status);
    }

    public function testLatenessAndWaitingAtTheGate(): void
    {
        $arrival = $this->arrival(); // programat la 10:00
        $this->assertSame(0, $arrival->minutesLate($this->at('09:50')));
        $this->assertSame(27, $arrival->minutesLate($this->at('10:27')));
        $this->assertSame('11:00', $arrival->slotEnd()->format('H:i'));

        $atGate = $arrival->checkIn('B 1 ABC', $this->at('10:30'));
        $this->assertSame(0, $atGate->minutesLate($this->at('11:00')), 'a sosit: nu mai întârzie');
        $this->assertSame(40, $atGate->minutesAtGate($this->at('11:10')));
        $this->assertSame(0, $atGate->dockAt(1, $this->at('11:15'))->minutesAtGate($this->at('11:30')), 'la rampă: nu mai așteaptă');
    }

    public function testDifferencesAreFoundAndResolvedWithANote(): void
    {
        $received = $this->arrival()->checkIn('B 1 ABC', $this->at('10:00'))->dockAt(1, $this->at('10:05'))
            ->receive(['SKU-1' => ['received' => 90, 'damaged' => 2], 'SKU-2' => ['received' => 32, 'damaged' => 0]], $this->at('10:50'));

        [$shirts, $towels] = $received->issues();
        $this->assertSame(['lipsă 6 BUC, deteriorat 2 BUC', 'în plus 2 BUC'], [$shirts->issue(), $towels->issue()]);
        $this->assertTrue($received->hasOpenIssues());

        try {
            $received->resolve(' ', $this->at('12:00'));
            $this->fail('O lămurire fără notă trebuia refuzată.');
        } catch (InvalidArrivalStep $e) {
            $this->assertStringContainsString('Scrie pe scurt', $e->getMessage());
        }
        $resolved = $received->resolve('Furnizorul trimite diferența', $this->at('12:00'));
        $this->assertFalse($resolved->hasOpenIssues());
        $this->assertSame('Furnizorul trimite diferența', $resolved->resolution);
        $this->expectException(InvalidArrivalStep::class);
        $resolved->resolve('din nou', $this->at('12:01'));
    }

    public function testSyntheticCompaniesGetValidTaxIds(): void
    {
        $random = new Randomizer(new Mt19937(42));
        for ($i = 0; $i < 50; $i++) {
            $this->assertTrue(Cui::isValid(Cui::random($random)));
        }
        $this->assertTrue(Cui::isValid('18216962'));  // cifra de control corectă
        $this->assertFalse(Cui::isValid('18216963'));
    }

    private function arrival(): Arrival
    {
        return Arrival::announce('AVZ-7781', 'Textil Prod SRL', '18216962', $this->at('10:00'), 60, 2, null, [
            new ArrivalLine('SKU-1', 'Tricouri din bumbac', 'BUC', 96),
            new ArrivalLine('SKU-2', 'Prosoape din bumbac', 'BUC', 30),
        ], $this->at('08:00')->modify('-1 day'));
    }

    private function at(string $time): DateTimeImmutable
    {
        return new DateTimeImmutable("2026-11-18 {$time}:00");
    }
}
