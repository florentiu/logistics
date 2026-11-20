<?php

use App\Models\Tenant;
use Tests\Support\TestData;
use Tests\TenantFeatureTestCase;

/**
 * Modulele unei firme, prin HTTP: un modul oprit nu există pentru firmă (404, lipsește
 * din meniu), oprirea unui modul îi oprește și pe cei care au nevoie de el, iar
 * platforma nu se poate opri.
 *
 * @internal
 */
final class CompanyModulesTest extends TenantFeatureTestCase
{
    protected function setUp(): void
    {
        parent::setUp();
        $this->loginAs('admin');
    }

    public function testAStoppedModuleIsGoneForTheCompany(): void
    {
        $this->modules(['--opreste' => ['labels']]);

        $this->get($this->url('labels'))->assertNotFound();
        $this->get($this->url('labels/order/CMD-1'))->assertNotFound();
        $this->api('GET', 'api/parcels')->assertNotFound()->assertJson(['error' => 'Pagina nu există.']);

        $page = $this->get($this->url('planning'))->assertOk()->getContent();
        $this->assertStringNotContainsString('href="' . $this->url('labels') . '"', $page); // nici în meniu, nici în cale
        $this->assertStringContainsString('href="' . $this->url('history') . '"', $page);
        $this->assertStringContainsString('<meta name="modules" content="platform inbound warehouse orders planning fleet etransport shipping loading history">', $page); // pentru linkurile din JS

        $orders = $this->get($this->url('orders'))->assertOk()->getContent();
        $this->assertStringNotContainsString('labels?parcel=', $orders); // nici linkurile din alte module
    }

    public function testStoppingAModuleStopsWhatNeedsIt(): void
    {
        $this->modules(['--opreste' => ['planning']]);

        foreach (['planning', 'trips', 'vehicles', 'labels', 'shipments', 'etransport/v1/summary', 'api/plan'] as $page) {
            $this->get($this->url($page))->assertNotFound();
        }
        $orders = $this->get($this->url('orders'))->assertOk()->getContent();
        $this->assertStringContainsString('data-providers=""', $orders); // fără planificare, nimic în bara de status
        $this->get($this->url('/'))->assertRedirect($this->url('inbound')); // fără panou: prima pagină din navigare (Sosiri)
        $this->assertStringNotContainsString('data-page="Panou principal"', $orders); // nici în panoul cu toate paginile

        // căutarea caută doar în modulele pornite: vehiculele (flota are nevoie de planificare) lipsesc, comenzile rămân
        $plate  = TestData::fleet()[0]['plate'];
        $groups = array_column($this->api('GET', 'api/search?q=' . urlencode($plate))->assertOk()->json('groups'), 'title');
        $this->assertNotContains('Vehicule', $groups);
        $this->assertSame('Comenzi', $this->api('GET', 'api/search?q=cmd-3000')->json('groups.0.title'));

        // nici ce e de rezolvat de la planificare, expedieri și e-Transport, care sunt oprite
        $keys = array_column($this->api('GET', 'api/attention')->assertOk()->json('items'), 'key');
        $this->assertSame([], array_values(array_filter($keys, static fn (string $k) => ! str_starts_with($k, 'inbound.') && ! str_starts_with($k, 'warehouse.'))));

        // pornind foile, pornește și ce le trebuie; cu toate pornite, firma revine la „toate”
        $this->modules(['--porneste' => ['labels']]);
        $this->get($this->url('labels'))->assertOk();
        $this->get($this->url('planning'))->assertOk();
        $this->assertNull(Tenant::find('test')?->getAttribute('modules'));
    }

    public function testThePlatformCannotBeStoppedAndUnknownModulesAreRefused(): void
    {
        $this->artisan('tms:module', ['firma' => 'test', '--opreste' => ['platform']])->assertFailed();
        $this->artisan('tms:module', ['firma' => 'test', '--porneste' => ['nimic']])->assertFailed();
        $this->artisan('tms:module', ['firma' => 'nu-exista'])->assertFailed();
        $this->get($this->url('settings'))->assertOk();
    }

    /**
     * Schimbă modulele firmei de test. Într-un test aplicația rămâne aceeași între cereri,
     * iar tenancy ține minte firma de la cererea dinainte: o închidem, ca următoarea
     * cerere să citească firma din nou (în producție, fiecare cerere o citește oricum).
     *
     * @param array<string, mixed> $options
     */
    private function modules(array $options): void
    {
        $this->artisan('tms:module', ['firma' => 'test', ...$options])->assertSuccessful();
        tenancy()->end();
    }
}
