<?php

namespace App\Synthetic;

/**
 * O sursă a mărfii (sosirile, depozitul) care începe cu SyntheticData::DAYS_BEFORE_SALES
 * zile înaintea comenzilor: ca la o firmă care lucra deja, depozitul are marfă din prima
 * zi de vânzare, nu pornește gol. Cronologia ei („since”) începe atunci.
 */
interface StartsBeforeSales extends SyntheticSource
{
}
