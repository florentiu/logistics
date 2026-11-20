<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Support\Facades\DB;

/**
 * Bara laterală a fost înlocuită de bara de sus: alegerea din Aspect („deschisă” /
 * „închisă”) se păstrează, sub cheia „shell” în loc de „sidebar”.
 */
return new class extends Migration
{
    public function up(): void
    {
        $this->rename('sidebar', 'shell');
    }

    public function down(): void
    {
        $this->rename('shell', 'sidebar');
    }

    private function rename(string $from, string $to): void
    {
        $value = DB::table('settings')->where('name', 'appearance')->value('value');
        $saved = is_string($value) ? json_decode($value, true) : null;
        if (! is_array($saved) || ! array_key_exists($from, $saved)) {
            return;
        }
        $saved[$to] = $saved[$from];
        unset($saved[$from]);
        DB::table('settings')->where('name', 'appearance')->update(['value' => json_encode($saved)]);
    }
};
