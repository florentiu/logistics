<?php

namespace App\Models;

use Stancl\Tenancy\Contracts\TenantWithDatabase;
use Stancl\Tenancy\Database\Concerns\HasDatabase;
use Stancl\Tenancy\Database\Concerns\HasDomains;
use Stancl\Tenancy\Database\Models\Tenant as BaseTenant;

/**
 * O firmă client a platformei. Are baza ei de date (tms_firma_<id>) și unul sau
 * mai multe domenii (<id>.domeniul-platformei). Totul despre firmă (utilizatori,
 * comenzi, flotă, setări) stă în baza ei; aici, în baza centrală, doar cine e.
 */
class Tenant extends BaseTenant implements TenantWithDatabase
{
    use HasDatabase;
    use HasDomains;

    /** @return list<string> */
    public static function getCustomColumns(): array
    {
        return ['id', 'name'];
    }
}
