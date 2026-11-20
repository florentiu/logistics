<?php

namespace Tms\Loading;

use DomainException;

/** O încărcare care nu se poate face (nu există, e făcută deja, sunt comenzi neculese). Mesajul e pentru oameni. */
final class InvalidLoad extends DomainException
{
}
