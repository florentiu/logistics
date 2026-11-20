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
        $this->assertSame('standard', $data['appearance']['theme']);
        $this->assertCount(4, $data['themes']);
        $this->api('POST', 'api/appearance/preview', ['theme' => 'contrast'])->assertOk();
        $this->api('PUT', 'api/appearance', ['theme' => 'contrast'])->assertForbidden();
        $this->api('DELETE', 'api/appearance')->assertForbidden();

        $this->assertStringContainsString('<fieldset disabled>', $this->get($this->url('appearance'))->assertOk()->getContent());
    }

    public function testAdminSavesAndEveryPageUsesIt(): void
    {
        $this->loginAs('admin');

        $this->assertArrayHasKey('theme', $this->api('PUT', 'api/appearance', ['theme' => 'neon'])->assertStatus(422)->json('errors'));

        $saved = $this->api('PUT', 'api/appearance', ['theme' => 'carbune', 'accent' => '#e0a548', 'radius' => 'discrete', 'font' => 'plex', 'shell' => 'deschisa'])
            ->assertOk()->json();
        $this->assertSame('#e0a548', $saved['tokens']['accent']);
        $this->assertSame('deschisa', $saved['appearance']['shell']);
        $this->assertSame(['deschisa' => 'Deschisă', 'inchisa' => 'Închisă'], $saved['shells']);

        $page = $this->get($this->url('planning'))->getContent();
        $this->assertStringContainsString('data-scheme="dark"', $page);
        $this->assertStringContainsString('--tms-accent:#e0a548;', $page);
        $this->assertStringContainsString('--tms-radius:2px;', $page);
        $this->assertStringContainsString('--tms-shell-bg:#262626;', $page); // bara de sus, din tema închisă

        $this->assertSame('standard', $this->api('DELETE', 'api/appearance')->assertOk()->json('appearance.theme'));
        $this->assertStringContainsString('data-scheme="light"', $this->get($this->url('planning'))->getContent());
    }
}
