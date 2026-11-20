<?php

namespace Tms\Warehouse;

use DomainException;

/** O mișcare de stoc care nu se poate face (locație blocată sau necunoscută, cantitate prea mare). */
final class InvalidStockMove extends DomainException
{
}
