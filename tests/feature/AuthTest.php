<?php

use CodeIgniter\Security\Exceptions\SecurityException;
use CodeIgniter\Test\CIUnitTestCase;
use CodeIgniter\Test\DatabaseTestTrait;
use CodeIgniter\Test\FeatureTestTrait;
use Tests\Support\TmsUsers;
use Tms\Demo\DemoData;
use Tms\Planning\Settings;

/**
 * Cine are acces: vizitatorul doar la login, dispecerul la tot în afară de
 * schimbarea setărilor, administratorul la tot. Plus CSRF pe cererile care modifică.
 *
 * @internal
 */
final class AuthTest extends CIUnitTestCase
{
    use DatabaseTestTrait;
    use FeatureTestTrait;
    use TmsUsers;

    protected function setUp(): void
    {
        $this->freshAuth();
        parent::setUp();
        $this->db->table('vehicles')->insertBatch(DemoData::FLEET);
        foreach (array_chunk(DemoData::orders(7), 100) as $chunk) {
            $this->db->table('orders')->insertBatch($chunk);
        }
    }

    private function request(string $method, string $path, array $body = []): array
    {
        $response = $this->withBodyFormat('json')->call($method, $path, $body);

        return [$response->response()->getStatusCode(), json_decode($response->getJSON() ?: 'null', true)];
    }

    private static function validSettings(): array
    {
        $settings                    = Settings::DEFAULTS;
        $settings['company']['name'] = 'Firma Test SRL';

        return $settings;
    }

    public function testGuestSeesOnlyTheLoginPage(): void
    {
        foreach (['/', 'planificare', 'curse', 'setari', 'etichete/cursa/v1', 'logo-firma'] as $page) {
            $result = $this->get($page);
            $result->assertRedirect();
            $this->assertStringEndsWith('/login', $result->getRedirectUrl(), $page);
        }

        $login = $this->get('login');
        $login->assertStatus(200);
        $login->assertSee('Autentificare');
        $login->assertSee('Intră în cont');
    }

    public function testGuestGetsJson401FromTheApi(): void
    {
        foreach (['api/plan', 'api/setari', 'api/colete'] as $path) {
            [$status, $data] = $this->request('GET', $path);
            $this->assertSame(401, $status, $path);
            $this->assertSame('Sesiunea a expirat. Autentifică-te din nou.', $data['error']);
        }
    }

    public function testDispatcherCanPlanButNotChangeSettings(): void
    {
        $this->loginAs('dispecer');

        $this->assertSame(200, $this->request('GET', 'api/plan')[0]);
        $this->assertSame(200, $this->request('GET', 'api/setari')[0]);
        $this->assertSame(200, $this->request('DELETE', 'api/plan/mutari')[0]);

        foreach ([['PUT', 'api/setari'], ['DELETE', 'api/setari'], ['DELETE', 'api/setari/logo'], ['POST', 'api/demo/reset']] as [$method, $path]) {
            [$status, $data] = $this->request($method, $path, self::validSettings());
            $this->assertSame([403, 'Doar un administrator poate face asta.'], [$status, $data['error']], "{$method} {$path}");
        }

        $page = $this->get('setari');
        $page->assertStatus(200);
        $this->assertStringContainsString('<fieldset disabled>', $page->getBody());
        $page->assertSee('doar un administrator');
    }

    public function testAdminCanChangeSettings(): void
    {
        $this->loginAs('admin');

        [$status, $data] = $this->request('PUT', 'api/setari', self::validSettings());
        $this->assertSame(200, $status);
        $this->assertSame('Firma Test SRL', $data['settings']['company']['name']);
        $page = $this->get('setari');
        $page->assertStatus(200);
        $this->assertStringNotContainsString('<fieldset disabled>', $page->getBody());
    }

    public function testChangesNeedTheCsrfToken(): void
    {
        $this->actingAs($this->createUser('admin'));

        $this->expectException(SecurityException::class);
        $this->request('DELETE', 'api/plan/mutari');
    }

    public function testLoginWithEmailAndPassword(): void
    {
        $this->createUser('dispecer', 'ana@example.com');
        $this->withHeaders(['X-CSRF-TOKEN' => csrf_hash()]);

        $wrong = $this->post('login', ['email' => 'ana@example.com', 'password' => 'gresita-gresita']);
        $wrong->assertRedirect();
        $this->assertSame('Nu te-am putut autentifica. Verifică emailul și parola.', session('error'));
        $this->assertFalse(auth()->loggedIn());

        $right = $this->post('login', ['email' => 'ana@example.com', 'password' => 'o-parola-de-test-lunga']);
        $right->assertRedirect();
        $this->assertTrue(auth()->loggedIn());
        $this->assertSame('ana@example.com', auth()->user()->email);
    }
}
