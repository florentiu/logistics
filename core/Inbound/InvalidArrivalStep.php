<?php

namespace Tms\Inbound;

use DomainException;

/** Un pas care nu se poate face acum (sosirea e în altă stare, rampa e ocupată, lipsesc cantități). */
final class InvalidArrivalStep extends DomainException
{
}
