<?php

namespace Tms\Shipping\Gateway;

use DomainException;

/** Transportatorul a refuzat cererea sau nu răspunde; mesajul e pentru oameni (cu motivul lui, dacă l-a dat). */
final class GatewayException extends DomainException
{
}
