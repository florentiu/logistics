<?php

use Tests\TenantFeatureTestCase;

/**
 * Pagina Aspect: dispecerul o vede, administratorul o schimbă; tema salvată ajunge
 * în fiecare pagină a firmei (variabilele --tms-* puse de server).
 *
 * @internal
 */
final class AppearanceApiTest extends TenantFeatureTestCase
{
    public function testDispatcherSeesButCannotChange(): void
    {
        $this->loginAs('dispecer');

        $data = $this->api('GET', 'api/appearance')->assertOk()->json();
        $this->assertSame('grafit', $data['appearance']['theme']);
        $this->assertCount(4, $data['themes']);
        $this->api('POST', 'api/appearance/preview', ['theme' => 'oxid'])->assertOk();
        $this->api('PUT', 'api/appearance', ['theme' => 'oxid'])->assertForbidden();
        $this->api('DELETE', 'api/appearance')->assertForbidden();

        $this->assertStringContainsString('<fieldset disabled>', $this->get($this->url('appearance'))->assertOk()->getContent());
    }

    public function testAdminSavesAndEveryPageUsesIt(): void
    {
        $this->loginAs('admin');

        $this->assertArrayHasKey('theme', $this->api('PUT', 'api/appearance', ['theme' => 'neon'])->assertStatus(422)->json('errors'));

        $tokens = $this->api('PUT', 'api/appearance', ['theme' => 'carbune', 'accent' => '#e0a548', 'radius' => 'discrete', 'font' => 'plex', 'sidebar' => 'deschisa'])
            ->assertOk()->json('tokens');
        $this->assertSame('#e0a548', $tokens['accent']);

        $page = $this->get($this->url('planning'))->getContent();
        $this->assertStringContainsString('data-scheme="dark"', $page);
        $this->assertStringContainsString('--tms-accent:#e0a548;', $page);
        $this->assertStringContainsString('--tms-radius:2px;', $page);

        $this->assertSame('grafit', $this->api('DELETE', 'api/appearance')->assertOk()->json('appearance.theme'));
        $this->assertStringContainsString('data-scheme="light"', $this->get($this->url('planning'))->getContent());
    }
}
