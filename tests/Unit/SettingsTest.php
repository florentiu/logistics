<?php

use PHPUnit\Framework\TestCase;
use Tests\Support\InMemory\InMemorySettings;
use Tms\Settings\Company;
use Tms\Settings\Depot;
use Tms\Settings\Settings;
use Tms\Settings\SettingsForm;
use Tms\Settings\SettingsStore;
use Tms\Shared\FixedClock;
use Tms\Transport\Method;

/**
 * Setările firmei: valorile implicite, fereastra zilei, formularul și logo-ul.
 *
 * @internal
 */
final class SettingsTest extends TestCase
{
    public function testDefaultsHaveTheShapeOfTheApi(): void
    {
        $settings = Settings::defaults();

        $this->assertSame(Settings::DEFAULTS, $settings->toArray());
        $this->assertSame('București', $settings->depot->name);
        $this->assertSame('curier', $settings->rules->smallCarrierFor('dobrogea')->id);
    }

    public function testKeysFromOlderVersionsAreIgnored(): void
    {
        // dinainte de transportatori: doar tarifele platformei și curierului
        $settings = Settings::fromArray(['bigKg' => 500, 'rates' => ['platforma' => ['perParcel' => 20, 'perKg' => 1]]])->toArray();

        $this->assertArrayNotHasKey('bigKg', $settings);
        $this->assertArrayNotHasKey('rates', $settings);
        $this->assertSame([['platforma', 'Platformă curierat', 20], ['curier', 'Curier', 16]], array_map(static fn ($c) => [$c['id'], $c['name'], $c['perParcel']], $settings['carriers']));
    }

    public function testTheDayRunsFromYesterdaysCutoffToTodaysCutoff(): void
    {
        $window = Settings::fromArray(['cutoff' => '15:30'])->windowFor(new DateTimeImmutable('2026-11-18 17:00:00'));

        $this->assertSame(['2026-11-17 15:30:00', '2026-11-18 15:30:00'], $window);
    }

    public function testFormRejectsBadValuesAndKeepsTheDefaultsForThem(): void
    {
        $input = ['cutoff' => '25:00', 'planningEnd' => '10:00', 'depot' => 'Brașov', 'company' => ['name' => 'Firma', 'cui' => 'RO12a']] + Settings::DEFAULTS;
        $form  = SettingsForm::submit($input, Settings::defaults());

        $this->assertFalse($form->isValid());
        $this->assertSame(['cutoff' => 'Ora nu e validă.', 'company.cui' => 'CUI-ul are doar cifre (fără RO).'], $form->errors());
        $this->assertSame('16:00', $form->settings()->cutoff);      // greșit → implicit
        $this->assertSame('Brașov', $form->settings()->depot->name); // bun → păstrat
    }

    public function testConfirmationMustComeAfterTheCutoff(): void
    {
        $form = SettingsForm::submit(['cutoff' => '16:00', 'planningEnd' => '15:00', 'company' => ['name' => 'Firma']] + Settings::DEFAULTS, Settings::defaults());

        $this->assertSame(['planningEnd' => 'Trebuie să fie după ora limită pentru comenzi.'], $form->errors());
    }

    public function testFormKeepsTheUploadedLogo(): void
    {
        $current = Settings::defaults()->withCompany(new Company(name: 'Firma', logoFile: 'logo-firma.png', logoVersion: 7));
        $company = SettingsForm::submit(['company' => ['name' => 'Firma Nouă', 'cui' => 'RO12345678']] + Settings::DEFAULTS, $current)->settings()->company;

        $this->assertSame(['Firma Nouă', '12345678', 'logo-firma.png', 7], [$company->name, $company->cui, $company->logoFile, $company->logoVersion]);
    }

    public function testLogoChangesOnlyTheLogo(): void
    {
        $store = new SettingsStore(new InMemorySettings(), new FixedClock(new DateTimeImmutable('@1763478000')));
        $store->save(Settings::defaults()->withCompany(new Company(name: 'Firma')));

        $store->setLogo('logo-firma.png');
        $company = $store->load()->company;
        $this->assertSame(['Firma', 'logo-firma.png', 1763478000], [$company->name, $company->logoFile, $company->logoVersion]);

        $store->setLogo('');
        $this->assertFalse($store->load()->company->hasLogo());
        $this->assertSame(0, $store->load()->company->logoVersion);
    }

    public function testCuiIsDigitsOnly(): void
    {
        $this->assertSame(
            [true, true, false, false, false],
            array_map(Company::isValidCui(...), ['12345678', '1234567890123', '1', 'RO12345678', '12a']),
        );
    }

    public function testUnknownDepotFallsBackToTheDefault(): void
    {
        $this->assertSame(Depot::DEFAULT, Depot::locate('nu există')->name);
    }
}
