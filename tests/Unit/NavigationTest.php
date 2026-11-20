<?php

use App\Modules\Area;
use App\Modules\MenuItem;
use App\Navigation\Navigation;
use App\Navigation\Section;
use Tests\TestCase;

/**
 * Navigarea, cu modulele reale: secțiunile din bara de sus și din meniul contului,
 * taburile fiecărei secțiuni, pagina și secțiunea de la o adresă.
 *
 * @internal
 */
final class NavigationTest extends TestCase
{
    public function testAPageAndWhatIsUnderItAreActive(): void
    {
        $this->assertTrue(Navigation::isActive('labels', 'labels'));
        $this->assertTrue(Navigation::isActive('labels', '/labels/order/CMD-1'));
        $this->assertFalse(Navigation::isActive('labels', 'labelsx'));
        $this->assertFalse(Navigation::isActive('labels', '/'));
    }

    public function testInboundWarehouseAndTransportAreInTheBarAndAdministrationInTheAccountMenu(): void
    {
        $navigation = app(Navigation::class);

        $this->assertSame([Area::Inbound, Area::Warehouse, Area::Transport], array_map(static fn (Section $s) => $s->area, $navigation->bar())); // în ordinea drumului mărfii
        $this->assertSame([Area::Administration], array_map(static fn (Section $s) => $s->area, $navigation->account()));
        $this->assertSame(['inbound', 'inbound/docks', 'inbound/issues'], self::urls($navigation->bar()[0]));
        $this->assertSame(['warehouse', 'warehouse/putaway', 'warehouse/picking', 'warehouse/loading', 'warehouse/locations', 'warehouse/moves'], self::urls($navigation->bar()[1]));
        $this->assertSame(['orders', 'planning', 'trips', 'shipments', 'labels', 'vehicles', 'history'], self::urls($navigation->bar()[2]));
        $this->assertSame(['settings', 'appearance'], self::urls($navigation->account()[0]));
    }

    public function testEveryAddressBelongsToItsPageAndSection(): void
    {
        $navigation = app(Navigation::class);

        $this->assertSame(Area::Transport, $navigation->sectionOf('planning')?->area);
        $this->assertSame(Area::Transport, $navigation->sectionOf('vehicles')?->area);
        $this->assertSame(Area::Administration, $navigation->sectionOf('settings')?->area);
        $this->assertSame('labels', $navigation->pageAt('labels/order/CMD-1')?->url); // ce e sub pagină ține de pagină
        $this->assertSame('inbound/docks', $navigation->pageAt('inbound/docks')?->url); // nu „inbound”, pagina de deasupra
        $this->assertSame('inbound', $navigation->pageAt('inbound/receive/7')?->url);
        $this->assertNull($navigation->sectionOf('/'));          // panoul principal nu e în nicio secțiune
        $this->assertNull($navigation->sectionOf('nu-exista'));
    }

    public function testTheHomePageExistsAndOtherwiseLeadsToTheFirstPage(): void
    {
        $navigation = app(Navigation::class);

        $this->assertTrue($navigation->hasHome());
        $this->assertSame('inbound', $navigation->firstPage()?->url);
    }

    /**
     * Regula de design: o secțiune are cel mult 7 taburi. Una care crește peste se
     * împarte în două secțiuni (un caz nou în App\Modules\Area).
     */
    public function testNoSectionHasMoreThanSevenTabs(): void
    {
        foreach (app(Navigation::class)->sections() as $section) {
            $this->assertLessThanOrEqual(7, count($section->pages), "Secțiunea {$section->area->title()} are prea multe pagini: împarte-o.");
        }
    }

    public function testShortcutsAreReadableAndTheHomeKeyIsReserved(): void
    {
        $this->assertSame('G C', new MenuItem(Area::Transport, 'orders', 'Comenzi', '', key: 'c')->shortcut());
        $this->assertSame('', new MenuItem(Area::Transport, 'orders', 'Comenzi', '')->shortcut());

        foreach (['A' => 'literă mică', 'cc' => 'literă mică', '1' => 'literă mică', MenuItem::HOME_KEY => 'paginii principale'] as $key => $message) {
            try {
                new MenuItem(Area::Transport, 'orders', 'Comenzi', '', key: $key);
                $this->fail("Scurtătura „{$key}” trebuia refuzată.");
            } catch (LogicException $e) {
                $this->assertStringContainsString($message, $e->getMessage());
            }
        }
        foreach (['/', '', '/orders', 'orders/'] as $url) {
            try {
                new MenuItem(Area::Transport, $url, 'Comenzi', '');
                $this->fail("Adresa „{$url}” trebuia refuzată.");
            } catch (LogicException $e) {
                $this->assertStringContainsString('fără „/” la capete', $e->getMessage());
            }
        }
    }

    /** @return list<string> */
    private static function urls(Section $section): array
    {
        return array_map(static fn (MenuItem $p) => $p->url, $section->pages);
    }
}
