<?php

namespace Tms\Shared;

use DateTimeImmutable;

/** „Acum”: din sistem în aplicație, fix în teste. */
interface Clock
{
    public function now(): DateTimeImmutable;
}
