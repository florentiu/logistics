<?php

use App\Appearance\Appearance;
use App\Infrastructure\DbSettingsRepository;
use Illuminate\Database\Migrations\Migration;
use Illuminate\Support\Facades\DB;
use Tests\TenantTestCase;

/**
 * Trecerea de la bara laterală la bara de sus: alegerea salvată în Aspect („închisă”)
 * rămâne, sub cheia nouă; o firmă care n-a salvat niciun aspect rămâne neatinsă.
 *
 * @internal
 */
final class AppearanceShellMigrationTest extends TenantTestCase
{
    public function testTheSavedSidebarChoiceBecomesTheShellChoice(): void
    {
        $this->saved(['theme' => 'contrast', 'accent' => null, 'radius' => 'drepte', 'font' => 'plex', 'sidebar' => 'inchisa']);

        $this->migration()->up();
        $this->assertSame(['theme' => 'contrast', 'accent' => null, 'radius' => 'drepte', 'font' => 'plex', 'shell' => 'inchisa'], $this->read());
        $this->assertSame('inchisa', new Appearance(new DbSettingsRepository(DB::connection(), 'appearance'))->settings()['shell']);

        $this->migration()->down();
        $this->assertSame('inchisa', $this->read()['sidebar']);
        $this->assertArrayNotHasKey('shell', $this->read());
    }

    public function testNothingSavedNothingChanged(): void
    {
        $this->migration()->up();
        $this->assertSame(0, DB::table('settings')->where('name', 'appearance')->count());

        $this->saved(['theme' => 'seara', 'shell' => 'deschisa']); // salvat deja cu bara de sus
        $this->migration()->up();
        $this->assertSame(['theme' => 'seara', 'shell' => 'deschisa'], $this->read());
    }

    private function migration(): Migration
    {
        return require database_path('migrations/tenant/2026_11_20_120000_move_sidebar_choice_to_shell.php');
    }

    /** @param array<string, mixed> $value */
    private function saved(array $value): void
    {
        DB::table('settings')->updateOrInsert(['name' => 'appearance'], ['value' => json_encode($value)]);
    }

    /** @return array<string, mixed> */
    private function read(): array
    {
        return json_decode((string) DB::table('settings')->where('name', 'appearance')->value('value'), true);
    }
}
