<?php

use Tests\Support\InMemory\InMemoryTms;
use Tests\TestCase;
use Tms\Planning\MoveTarget;
use Tms\Settings\Settings;
use Tms\Settings\SettingsForm;
use Tms\Transport\Carrier;
use Tms\Transport\Method;
use Tms\Transport\OrderTransport;

/**
 * Transportatorii configurabili: fiecare are coloana lui în plan, prețul lui și
 * zonele lui; cheile rămân aceleași când se schimbă numele, iar un transportator
 * șters nu strică nimic.
 *
 * @internal
 */
final class CarriersTest extends TestCase
{
    use InMemoryTms;

    public function testANewCarrierGetsItsOwnColumnPriceAndZones(): void
    {
        $service = $this->memService();
        $service->saveSettings(self::withCarriers(
            [...Settings::DEFAULTS['carriers'], ['id' => 'rapid', 'name' => 'Curier Rapid', 'perParcel' => 11, 'integration' => 'manual', 'color' => 3]],
            ['dobrogea' => 'rapid'],
        ));
        $plan = $service->plan()->plan;

        $this->assertSame(['neplanificat', 'flota', 'platforma', 'curier', 'rapid'], array_keys($plan->toArray()['totals']));
        $dobrogea = array_values(array_filter($plan->orders, static fn ($o) => $o->order->zone === 'dobrogea' && $o->is(Method::Curierat)));
        $this->assertNotEmpty($dobrogea);
        foreach ($dobrogea as $order) {
            $this->assertSame('rapid', $order->lane());
            $this->assertSame(11 * $order->order->parcels, $order->cost);
            $this->assertStringEndsWith('→ Curier Rapid', $order->reason);
        }
        $this->assertSame(count($dobrogea), $plan->toArray()['totals']['rapid']['count']);
        $this->assertSame('Curier Rapid', OrderTransport::filters($service->settings()->rules->carriers)['rapid']);
    }

    public function testMovingToACarrierAndWhenTheCarrierIsGone(): void
    {
        $service = $this->memService();
        $number  = $service->plan()->plan->orders[0]->order->number;

        $this->assertTrue($service->isTarget('curier'));
        $this->assertFalse($service->isTarget('nu-exista'));
        $service->move([$number], MoveTarget::carrier('curier'));
        $this->assertSame(['curier', 'Mutată manual'], [$service->plan()->plan->order($number)->lane(), $service->plan()->plan->order($number)->reason]);

        // curierul e scos din Setări: comanda mutată la el ajunge în Neplanificate, cu motivul spus
        $service->saveSettings(self::withCarriers([Settings::DEFAULTS['carriers'][0]], array_fill_keys(array_keys(Settings::DEFAULTS['smallByZone']), 'platforma')));
        $moved = $service->plan()->plan->order($number);
        $this->assertSame([Method::Neplanificat, 'Transportatorul ales nu mai e în Setări'], [$moved->method, $moved->reason]);
        $this->assertSame(['neplanificat', 'flota', 'platforma'], array_keys($service->plan()->plan->toArray()['totals']));
    }

    public function testTheFormKeepsKeysAndNamesNewOnesAfterTheirName(): void
    {
        $current = Settings::defaults();
        $input   = $current->toArray();
        $input['company']['name'] = 'Firma';
        $input['carriers'][]      = ['id' => 'nou:1', 'name' => 'Curier Rapid', 'perParcel' => '9,5', 'integration' => 'manual', 'color' => 3];
        $input['carriers'][]      = ['id' => 'nou:2', 'name' => 'Curier Rapid', 'perParcel' => '9', 'integration' => 'manual'];
        $input['carriers'][]      = ['id' => '', 'name' => 'Flota', 'perParcel' => '1', 'integration' => 'manual'];
        $input['carriers'][0]['name'] = 'Platforma noastră';     // redenumit: cheia rămâne
        $input['smallByZone']['banat'] = 'nou:1';                 // zona trimite deja la cel nou

        $form = SettingsForm::submit($input, $current);
        $this->assertSame(['carriers.2.perParcel' => 'Trebuie să fie un număr pozitiv.'], $form->errors()); // „9,5”: cu virgulă nu e număr

        $input['carriers'][2]['perParcel'] = '9.5';
        $form     = SettingsForm::submit($input, $current);
        $settings = $form->settings()->toArray();
        $this->assertSame([], $form->errors());
        $this->assertSame(['platforma', 'curier', 'curier-rapid', 'curier-rapid-2', 't-flota'], array_column($settings['carriers'], 'id'));
        $this->assertSame('Platforma noastră', $settings['carriers'][0]['name']);
        $this->assertSame('curier-rapid', $settings['smallByZone']['banat']);
        $this->assertSame([3, 4, 5], array_column(array_slice($settings['carriers'], 2), 'color')); // culoarea aleasă sau una după poziție

        $none = SettingsForm::submit(['carriers' => []] + $input, $current);
        $this->assertSame('Adaugă cel puțin un transportator.', $none->errors()['carriers']);
    }

    public function testCarrierKeysCannotLookLikeAMethodOrAVan(): void
    {
        foreach (['platforma', 'curier-rapid', 'dhl2'] as $id) {
            $this->assertTrue(Carrier::isValidId($id), $id);
        }
        foreach (['', 'flota', 'neplanificat', 'curierat', 'vehicle:v1', 'Cu Spațiu', 'nou:1', str_repeat('a', 31)] as $id) {
            $this->assertFalse(Carrier::isValidId($id), $id);
        }
    }

    /**
     * @param list<array<string, mixed>> $carriers
     * @param array<string, string>      $zones
     */
    private static function withCarriers(array $carriers, array $zones): Settings
    {
        return Settings::fromArray(['carriers' => $carriers, 'smallByZone' => $zones]);
    }
}
