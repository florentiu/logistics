<?php

use CodeIgniter\Test\CIUnitTestCase;
use CodeIgniter\Test\DatabaseTestTrait;
use CodeIgniter\Test\FeatureTestTrait;
use Tests\Support\TmsUsers;
use Tms\Demo\DemoData;

/**
 * Pagina Aspect: dispecerul o vede, administratorul o schimbă; tema salvată
 * ajunge în fiecare pagină (variabilele --tms-* puse de server).
 *
 * @internal
 */
final class AppearanceApiTest extends CIUnitTestCase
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

    public function testDispatcherSeesButCannotChange(): void
    {
        $this->loginAs('dispecer');

        [$status, $data] = $this->request('GET', 'api/aspect');
        $this->assertSame(200, $status);
        $this->assertSame('grafit', $data['appearance']['theme']);
        $this->assertCount(4, $data['themes']);

        $this->assertSame(200, $this->request('POST', 'api/aspect/previzualizare', ['theme' => 'oxid'])[0]);
        $this->assertSame(403, $this->request('PUT', 'api/aspect', ['theme' => 'oxid'])[0]);
        $this->assertSame(403, $this->request('DELETE', 'api/aspect')[0]);

        $page = $this->get('aspect');
        $page->assertStatus(200);
        $this->assertStringContainsString('<fieldset disabled>', $page->getBody());
    }

    public function testAdminSavesAndEveryPageUsesIt(): void
    {
        $this->loginAs('admin');

        [$status, $errors] = $this->request('PUT', 'api/aspect', ['theme' => 'neon']);
        $this->assertSame(422, $status);
        $this->assertArrayHasKey('theme', $errors['errors']);

        [$status, $data] = $this->request('PUT', 'api/aspect', ['theme' => 'carbune', 'accent' => '#e0a548', 'radius' => 'discrete', 'font' => 'plex', 'sidebar' => 'deschisa']);
        $this->assertSame(200, $status);
        $this->assertSame('#e0a548', $data['tokens']['accent']);

        $page = $this->get('planificare')->getBody();
        $this->assertStringContainsString('data-scheme="dark"', $page);
        $this->assertStringContainsString('--tms-accent:#e0a548;', $page);
        $this->assertStringContainsString('--tms-radius:2px;', $page);

        [$status, $data] = $this->request('DELETE', 'api/aspect');
        $this->assertSame([200, 'grafit'], [$status, $data['appearance']['theme']]);
        $this->assertStringContainsString('data-scheme="light"', $this->get('planificare')->getBody());
    }
}
