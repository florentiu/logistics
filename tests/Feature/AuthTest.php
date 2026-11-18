<?php

use Tests\TenantFeatureTestCase;
use Tms\Planning\Settings;

/**
 * Cine are acces: vizitatorul doar la login, dispecerul la tot în afară de
 * schimbarea setărilor, administratorul la tot.
 *
 * @internal
 */
final class AuthTest extends TenantFeatureTestCase
{
    private static function validSettings(): array
    {
        $settings                    = Settings::DEFAULTS;
        $settings['company']['name'] = 'Firma Test SRL';

        return $settings;
    }

    public function testGuestSeesOnlyTheLoginPage(): void
    {
        foreach (['/', 'planificare', 'curse', 'setari', 'etichete/cursa/v1', 'logo-firma'] as $page) {
            $this->get($this->url($page))->assertRedirect($this->url('login'));
        }
        $this->get($this->url('login'))->assertOk()->assertSee('Autentificare')->assertSee('Intră în cont');
    }

    public function testGuestGetsJson401FromTheApi(): void
    {
        foreach (['api/plan', 'api/setari', 'api/colete'] as $path) {
            $this->api('GET', $path)->assertUnauthorized()->assertExactJson(['error' => 'Sesiunea a expirat. Autentifică-te din nou.']);
        }
    }

    public function testDispatcherCanPlanButNotChangeSettings(): void
    {
        $this->loginAs('dispecer');

        $this->api('GET', 'api/plan')->assertOk();
        $this->api('GET', 'api/setari')->assertOk();
        $this->api('DELETE', 'api/plan/mutari')->assertOk();
        foreach ([['PUT', 'api/setari'], ['DELETE', 'api/setari'], ['DELETE', 'api/setari/logo'], ['POST', 'api/demo/reset'], ['PUT', 'api/aspect']] as [$method, $path]) {
            $this->api($method, $path, self::validSettings())->assertForbidden()->assertExactJson(['error' => 'Doar un administrator poate face asta.']);
        }

        $page = $this->get($this->url('setari'))->assertOk()->assertSee('doar un administrator');
        $this->assertStringContainsString('<fieldset disabled>', $page->getContent());
    }

    public function testAdminCanChangeSettings(): void
    {
        $this->loginAs('admin');

        $this->assertSame('Firma Test SRL', $this->api('PUT', 'api/setari', self::validSettings())->assertOk()->json('settings.company.name'));
        $this->assertStringNotContainsString('<fieldset disabled>', $this->get($this->url('setari'))->assertOk()->getContent());
    }

    public function testLoginWithEmailAndPassword(): void
    {
        foreach ([['admin@example.com', 'gresita-gresita'], ['nimeni@example.com', self::PASSWORD]] as [$email, $password]) {
            $this->from($this->url('login'))->post($this->url('login'), ['email' => $email, 'password' => $password])
                ->assertRedirect($this->url('login'))
                ->assertSessionHasErrors(['email' => 'Nu te-am putut autentifica. Verifică emailul și parola.']);
            $this->assertGuest();
        }

        $this->post($this->url('login'), ['email' => 'admin@example.com', 'password' => self::PASSWORD])->assertRedirect('/');
        $this->assertAuthenticated();

        $this->post($this->url('logout'))->assertRedirect('/');
        $this->assertGuest();
    }

    public function testUnknownCompanyIs404(): void
    {
        $this->get($this->url('login', 'nu-exista'))->assertNotFound();
    }
}
